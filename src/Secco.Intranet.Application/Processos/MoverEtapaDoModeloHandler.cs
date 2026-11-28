using Secco.Intranet.Application.Auditoria;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Move uma etapa uma posição para cima ou para baixo.</summary>
public sealed class MoverEtapaDoModeloHandler(IModeloDeProcessoRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="modeloId">Modelo da etapa.</param>
	/// <param name="etapaId">Etapa a mover.</param>
	/// <param name="direcao">Sentido do movimento.</param>
	/// <param name="quem">Quem está agindo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>Nomes das etapas que perderam dependência; vazio se nada mudou (primeira para cima, última para baixo).</returns>
	public async Task<Result<IReadOnlyList<string>>> HandleAsync(
		Guid setorId, Guid modeloId, Guid etapaId, DirecaoDeMovimento direcao, QuemAge quem, CancellationToken cancellationToken = default)
	{
		var modelo = await ApoioDeModelos.LocalizarParaEscritaAsync(repository, setorId, modeloId, quem, cancellationToken).ConfigureAwait(false);

		if (modelo is null)
		{
			return Result.Failure<IReadOnlyList<string>>(IntranetErrors.Processos.ModeloNotFound);
		}

		var etapa = modelo.Etapas.FirstOrDefault(e => e.Id == etapaId);

		if (etapa is null)
		{
			return Result.Failure<IReadOnlyList<string>>(IntranetErrors.Processos.EtapaNotFound);
		}

		var novaOrdem = direcao == DirecaoDeMovimento.Subir ? etapa.Ordem - 1 : etapa.Ordem + 1;

		if (novaOrdem < 0 || novaOrdem >= modelo.Etapas.Count)
		{
			return Result.Success<IReadOnlyList<string>>([]);
		}

		IReadOnlyList<string> afetadas;

		try
		{
			afetadas = modelo.MoverEtapa(etapaId, novaOrdem);
		}
		catch (DomainInvariantException ex)
		{
			return Result.Failure<IReadOnlyList<string>>(IntranetErrors.Processos.EtapaInvalida(ex.Message));
		}

		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloEditar, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), ApoioDeModelos.Metadata(modelo)),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success(afetadas);
	}
}
