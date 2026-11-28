using Secco.Intranet.Application.Auditoria;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Ativa ou desativa um modelo de processo (desativado não aceita casos novos).</summary>
public sealed class AtivarModeloHandler(IModeloDeProcessoRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="modeloId">Modelo a alterar.</param>
	/// <param name="ativar"><c>true</c> para ativar, <c>false</c> para desativar.</param>
	/// <param name="quem">Quem está agindo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(Guid setorId, Guid modeloId, bool ativar, QuemAge quem, CancellationToken cancellationToken = default)
	{
		var modelo = await ApoioDeModelos.LocalizarParaEscritaAsync(repository, setorId, modeloId, quem, cancellationToken).ConfigureAwait(false);

		if (modelo is null)
		{
			return Result.Failure(IntranetErrors.Processos.ModeloNotFound);
		}

		if (ativar)
		{
			modelo.Ativar();
		}
		else
		{
			modelo.Desativar();
		}

		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloEditar, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), ApoioDeModelos.Metadata(modelo)),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}
}
