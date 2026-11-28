using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Abre um caso a partir de um modelo ativo, com os anexos enviados, e avisa quem recebe as primeiras etapas.</summary>
public sealed class AbrirCasoHandler(
	IModeloDeProcessoRepository modelos,
	ICasoDeProcessoRepository casos,
	ISetorRepository setores,
	IArquivoStore arquivos,
	DocumentoOptions opcoesDeArquivo,
	RelogioDeProcessos relogio,
	IAvisosDeProcesso avisos,
	ITrilhaDeAuditoria trilha,
	ILogger<AbrirCasoHandler> logger)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de abertura.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>O id do caso aberto.</returns>
	public async Task<Result<Guid>> HandleAsync(AbrirCasoCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Quem);

		var modelo = await modelos.GetAsync(command.ModeloId, cancellationToken).ConfigureAwait(false);

		// Modelo inativo, de outro setor sem abertura livre ou inexistente: a mesma resposta.
		if (modelo is null || !modelo.Ativo
			|| (modelo.QuemPodeAbrir == QuemPodeAbrir.SetorDono && !command.Quem.Escreve(modelo.SetorId)))
		{
			return IntranetErrors.Processos.ModeloNotFound;
		}

		if (modelo.Etapas.Count == 0)
		{
			return IntranetErrors.Processos.ModeloSemEtapas;
		}

		if (string.IsNullOrWhiteSpace(command.Titulo))
		{
			return IntranetErrors.Processos.TituloRequired;
		}

		var preparados = await ApoioDeCasos.PrepararAnexosAsync(command.Anexos, opcoesDeArquivo, cancellationToken).ConfigureAwait(false);

		if (preparados.IsFailure)
		{
			return preparados.Error;
		}

		var nomes = new Dictionary<Guid, string>();

		foreach (var id in modelo.Etapas.Select(e => e.SetorResponsavelId).Distinct())
		{
			var setor = await setores.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
			nomes[id] = setor?.Nome ?? ApoioDeCasos.SetorRemovido;
		}

		var autor = ApoioDeCasos.AutorDe(command.Quem);
		var agora = relogio.Agora();
		CasoDeProcesso caso;

		try
		{
			caso = CasoDeProcesso.Abrir(modelo, nomes, command.Titulo, command.Descricao, autor, agora, relogio.CalcularVencimento);
		}
		catch (DomainInvariantException ex)
		{
			return IntranetErrors.Processos.CasoInvalido(ex.Message);
		}

		var gravados = await ApoioDeCasos.GravarAsync(preparados.Value, arquivos, logger, cancellationToken).ConfigureAwait(false);

		try
		{
			ApoioDeCasos.Anexar(caso, gravados, null, autor, agora);
			await casos.AddAsync(caso, cancellationToken).ConfigureAwait(false);
		}
		catch
		{
			await ApoioDeCasos.RemoverAsync(gravados, arquivos, logger).ConfigureAwait(false);

			throw;
		}

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoCasoAbrir,
					RecursosDeAuditoria.ProcessoCaso,
					caso.Id.ToString(),
					ApoioDeCasos.Metadata(caso, ("etapas", caso.Etapas.Count), ("anexos", gravados.Count))),
				cancellationToken)
			.ConfigureAwait(false);

		var abertas = caso.Etapas.Where(e => e.Estado == EstadoDaEtapa.Aberta).ToList();

		await ApoioDeCasos
			.AvisarAsync(() => avisos.EtapasAbertasAsync(caso, abertas, cancellationToken), logger, "etapas abertas")
			.ConfigureAwait(false);

		return caso.Id;
	}
}
