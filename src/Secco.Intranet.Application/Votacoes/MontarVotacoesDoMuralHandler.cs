namespace Secco.Intranet.Application.Votacoes;

/// <summary>
/// Monta, para o leitor, a votação de cada publicação da página do Mural. Faz sempre três consultas, seja
/// qual for o número de publicações: as votações, as participações do leitor e os votos nominais dele.
/// Quem chama passa as publicações que o leitor já vê (o Mural filtra por público e por "no ar").
/// </summary>
/// <param name="votacoes">Persistência de votações.</param>
/// <param name="tempo">Relógio.</param>
public sealed class MontarVotacoesDoMuralHandler(IVotacaoRepository votacoes, TimeProvider tempo)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="publicacoes">Publicações da página.</param>
	/// <param name="eleitor">Leitor.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>Votação por publicação; publicações sem votação ficam de fora.</returns>
	public async Task<IReadOnlyDictionary<Guid, VotacaoNoMuralDto>> HandleAsync(
		IReadOnlyCollection<Guid> publicacoes,
		Eleitor eleitor,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(publicacoes);
		ArgumentNullException.ThrowIfNull(eleitor);

		var resultado = new Dictionary<Guid, VotacaoNoMuralDto>();

		if (publicacoes.Count == 0)
		{
			return resultado;
		}

		var encontradas = await votacoes.ListarPorPublicacoesAsync(publicacoes, cancellationToken).ConfigureAwait(false);

		if (encontradas.Count == 0)
		{
			return resultado;
		}

		var ids = encontradas.Values.Select(v => v.Id).ToList();

		var participou = await votacoes
			.VotacoesEmQueParticipouAsync(eleitor.UsuarioId, ids, cancellationToken)
			.ConfigureAwait(false);

		// Só a votação aberta guarda a escolha; a consulta cobre as abertas em que o leitor votou.
		var abertasEmQueVotou = encontradas.Values.Where(v => !v.Secreta && participou.Contains(v.Id)).Select(v => v.Id).ToList();

		var votosDoLeitor = await votacoes
			.VotosAbertosDoUsuarioAsync(eleitor.UsuarioId, abertasEmQueVotou, cancellationToken)
			.ConfigureAwait(false);

		var agora = tempo.GetUtcNow();

		foreach (var (publicacaoId, votacao) in encontradas)
		{
			var encerrada = votacao.Encerrada(agora);
			var jaVotou = participou.Contains(votacao.Id);
			var minhas = votosDoLeitor.TryGetValue(votacao.Id, out var voto)
				? voto.Opcoes.ToHashSet()
				: [];

			// Secreta: nunca há contagem. Aberta: só depois de votar ou de encerrar.
			var mostraContagem = !votacao.Secreta && (jaVotou || encerrada);

			resultado[publicacaoId] = new VotacaoNoMuralDto(
				publicacaoId,
				votacao.Secreta,
				votacao.MultiplaEscolha,
				votacao.EncerraEm,
				encerrada,
				PodeVotar: !encerrada && (!jaVotou || !votacao.Secreta),
				jaVotou,
				minhas,
				votacao.Participantes,
				[.. votacao.Opcoes.Select(o => new OpcaoNoMuralDto(o.Id, o.Texto, mostraContagem ? o.Votos : null))]);
		}

		return resultado;
	}
}
