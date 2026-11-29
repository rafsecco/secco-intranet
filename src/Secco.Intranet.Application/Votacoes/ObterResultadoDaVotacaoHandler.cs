using Secco.Intranet.Application.Publicacoes;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Votacoes;

/// <summary>
/// Resultado completo para quem organiza: contagem por opção e, na votação aberta, quem votou em quê.
/// Continua disponível com a publicação arquivada ou fora do ar. Na secreta nunca traz nomes.
/// </summary>
/// <param name="publicacoes">Persistência de publicações.</param>
/// <param name="votacoes">Persistência de votações.</param>
/// <param name="tempo">Relógio.</param>
public sealed class ObterResultadoDaVotacaoHandler(
	IPublicacaoRepository publicacoes,
	IVotacaoRepository votacoes,
	TimeProvider tempo)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="publicacaoId">Publicação da votação.</param>
	/// <param name="organizador">Quem pede.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<ResultadoDaVotacaoDto>> HandleAsync(
		Guid publicacaoId,
		Organizador organizador,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(organizador);

		var encontrada = await publicacoes.GetByIdAsync(publicacaoId, cancellationToken).ConfigureAwait(false);

		if (encontrada?.VotacaoId is null || !OrganizacaoDeVotacao.Pode(organizador, encontrada.SetorSlug))
		{
			return IntranetErrors.Votacoes.NotFound;
		}

		var votacao = await votacoes.GetPorPublicacaoAsync(publicacaoId, cancellationToken).ConfigureAwait(false);

		if (votacao is null)
		{
			return IntranetErrors.Votacoes.NotFound;
		}

		ILookup<Guid, string>? quemVotou = null;

		if (!votacao.Secreta)
		{
			var votos = await votacoes.VotosAbertosAsync(votacao.Id, cancellationToken).ConfigureAwait(false);

			quemVotou = votos
				.SelectMany(voto => voto.Opcoes.Select(opcao => (opcao, voto.Nome)))
				.ToLookup(par => par.opcao, par => par.Nome);
		}

		var opcoes = votacao.Opcoes
			.Select(opcao => new OpcaoDoResultadoDto(
				opcao.Id,
				opcao.Texto,
				opcao.Votos,
				quemVotou is null ? null : quemVotou[opcao.Id].ToList()))
			.ToList();

		return new ResultadoDaVotacaoDto(
			publicacaoId,
			encontrada.Publicacao.Titulo,
			encontrada.SetorSlug,
			votacao.Secreta,
			votacao.MultiplaEscolha,
			votacao.EncerraEm,
			votacao.Encerrada(tempo.GetUtcNow()),
			votacao.Participantes,
			opcoes);
	}
}
