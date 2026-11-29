using System.Text.Json;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Publicacoes;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Votacoes;

/// <summary>Muda (ou remove) o prazo de uma votação ainda aberta. Roda com a votação travada.</summary>
/// <param name="publicacoes">Persistência de publicações.</param>
/// <param name="votacoes">Persistência de votações.</param>
/// <param name="trilha">Trilha de auditoria.</param>
/// <param name="tempo">Relógio.</param>
public sealed class MudarPrazoDaVotacaoHandler(
	IPublicacaoRepository publicacoes,
	IVotacaoRepository votacoes,
	ITrilhaDeAuditoria trilha,
	TimeProvider tempo)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="publicacaoId">Publicação da votação.</param>
	/// <param name="encerraEm">Novo prazo, no futuro; nulo remove o prazo.</param>
	/// <param name="organizador">Quem pede.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(
		Guid publicacaoId,
		DateTimeOffset? encerraEm,
		Organizador organizador,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(organizador);

		var encontrada = await publicacoes.GetByIdAsync(publicacaoId, cancellationToken).ConfigureAwait(false);

		if (encontrada?.VotacaoId is not { } votacaoId || !OrganizacaoDeVotacao.Pode(organizador, encontrada.SetorSlug))
		{
			return Result.Failure(IntranetErrors.Votacoes.NotFound);
		}

		var erro = await votacoes
			.ComVotacaoTravadaAsync(votacaoId, token => MudarAsync(publicacaoId, encerraEm, token), cancellationToken)
			.ConfigureAwait(false);

		if (erro is not null)
		{
			return Result.Failure(erro);
		}

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.VotacaoPrazo,
					RecursosDeAuditoria.Votacao,
					votacaoId.ToString(),
					JsonSerializer.Serialize(new { publicacaoId, encerraEm })),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}

	private async Task<Error?> MudarAsync(Guid publicacaoId, DateTimeOffset? encerraEm, CancellationToken ct)
	{
		var votacao = await votacoes.GetPorPublicacaoAsync(publicacaoId, ct).ConfigureAwait(false);

		if (votacao is null)
		{
			return IntranetErrors.Votacoes.NotFound;
		}

		try
		{
			votacao.MudarPrazo(encerraEm, tempo.GetUtcNow());
		}
		catch (DomainInvariantException ex)
		{
			return IntranetErrors.Votacoes.VotoRecusado(ex.Message);
		}

		await votacoes.SaveChangesAsync(ct).ConfigureAwait(false);

		return null;
	}
}
