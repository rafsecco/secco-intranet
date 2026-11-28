using Secco.Intranet.Application.Auditoria;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Exclui um modelo de processo que ainda não originou casos.</summary>
public sealed class ExcluirModeloHandler(IModeloDeProcessoRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="modeloId">Modelo a excluir.</param>
	/// <param name="quem">Quem está agindo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(Guid setorId, Guid modeloId, QuemAge quem, CancellationToken cancellationToken = default)
	{
		var modelo = await ApoioDeModelos.LocalizarParaEscritaAsync(repository, setorId, modeloId, quem, cancellationToken).ConfigureAwait(false);

		if (modelo is null)
		{
			return Result.Failure(IntranetErrors.Processos.ModeloNotFound);
		}

		if (await repository.TemCasoAsync(modelo.Id, cancellationToken).ConfigureAwait(false))
		{
			return Result.Failure(IntranetErrors.Processos.ModeloTemCasos);
		}

		var metadata = ApoioDeModelos.Metadata(modelo);

		repository.Remover(modelo);
		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloExcluir, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), metadata),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}
}
