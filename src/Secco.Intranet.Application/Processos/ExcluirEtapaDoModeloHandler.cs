using Secco.Intranet.Application.Auditoria;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Exclui uma etapa do modelo.</summary>
public sealed class ExcluirEtapaDoModeloHandler(IModeloDeProcessoRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="modeloId">Modelo da etapa.</param>
	/// <param name="etapaId">Etapa a excluir.</param>
	/// <param name="quem">Quem está agindo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>Nomes das etapas que perderam dependência.</returns>
	public async Task<Result<IReadOnlyList<string>>> HandleAsync(
		Guid setorId, Guid modeloId, Guid etapaId, QuemAge quem, CancellationToken cancellationToken = default)
	{
		var modelo = await ApoioDeModelos.LocalizarParaEscritaAsync(repository, setorId, modeloId, quem, cancellationToken).ConfigureAwait(false);

		if (modelo is null)
		{
			return Result.Failure<IReadOnlyList<string>>(IntranetErrors.Processos.ModeloNotFound);
		}

		if (modelo.Etapas.All(e => e.Id != etapaId))
		{
			return Result.Failure<IReadOnlyList<string>>(IntranetErrors.Processos.EtapaNotFound);
		}

		IReadOnlyList<string> afetadas;

		try
		{
			afetadas = modelo.ExcluirEtapa(etapaId);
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
