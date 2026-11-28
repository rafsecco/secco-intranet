using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Cria uma etapa no fim do modelo ou edita uma existente.</summary>
public sealed class SalvarEtapaDoModeloHandler(IModeloDeProcessoRepository repository, ISetorRepository setores, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido; com <c>EtapaId</c> edita, sem ele cria.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>O id da etapa criada ou editada.</returns>
	public async Task<Result<Guid>> HandleAsync(SalvarEtapaCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		var modelo = await ApoioDeModelos
			.LocalizarParaEscritaAsync(repository, command.SetorId, command.ModeloId, command.Quem, cancellationToken)
			.ConfigureAwait(false);

		if (modelo is null)
		{
			return IntranetErrors.Processos.ModeloNotFound;
		}

		if (command.EtapaId is { } etapaId && modelo.Etapas.All(e => e.Id != etapaId))
		{
			return IntranetErrors.Processos.EtapaNotFound;
		}

		var responsavel = await setores.GetByIdAsync(command.SetorResponsavelId, cancellationToken).ConfigureAwait(false);

		if (responsavel is null || !responsavel.Ativo)
		{
			return IntranetErrors.Processos.SetorInvalido;
		}

		var dados = new DadosDaEtapa(
			command.Nome ?? string.Empty,
			command.SetorResponsavelId,
			command.PrazoEmDias,
			string.IsNullOrWhiteSpace(command.Instrucoes) ? null : command.Instrucoes.Trim(),
			command.Itens ?? [],
			command.Dependencias);

		Guid id;

		try
		{
			if (command.EtapaId is { } editada)
			{
				modelo.EditarEtapa(editada, dados);
				id = editada;
			}
			else
			{
				id = modelo.AdicionarEtapa(dados).Id;
			}
		}
		catch (DomainInvariantException ex)
		{
			return IntranetErrors.Processos.EtapaInvalida(ex.Message);
		}

		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloEditar, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), ApoioDeModelos.Metadata(modelo)),
				cancellationToken)
			.ConfigureAwait(false);

		return id;
	}
}
