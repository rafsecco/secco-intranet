using Secco.Intranet.Domain.Votacoes;

namespace Secco.Intranet.Application.Votacoes;

/// <summary>Persistência das votações, das participações e dos votos nominais.</summary>
public interface IVotacaoRepository
{
	/// <summary>
	/// Abre uma transação, trava a linha da votação, roda <paramref name="acao"/> e confirma.
	/// Reverte tudo se a ação lançar. Serializa os votos concorrentes na mesma votação.
	/// </summary>
	Task<T> ComVotacaoTravadaAsync<T>(Guid votacaoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default);

	/// <summary>Adiciona e grava uma votação nova.</summary>
	Task AddAsync(Votacao votacao, CancellationToken ct = default);

	/// <summary>Marca a votação nova para gravar, sem salvar: entra na mesma gravação da publicação.</summary>
	void Adicionar(Votacao votacao);

	/// <summary>Marca a votação (com opções, participações e votos nominais, por cascata) para remover.</summary>
	void Remover(Votacao votacao);

	/// <summary>Votação da publicação, rastreada para edição, com as opções; nulo se não houver.</summary>
	Task<Votacao?> GetPorPublicacaoAsync(Guid publicacaoId, CancellationToken ct = default);

	/// <summary>Votações das publicações informadas, sem rastrear, indexadas pelo id da publicação (para o Mural).</summary>
	Task<IReadOnlyDictionary<Guid, Votacao>> ListarPorPublicacoesAsync(IReadOnlyCollection<Guid> publicacoes, CancellationToken ct = default);

	/// <summary>Participação do usuário na votação, se houver.</summary>
	Task<ParticipacaoNaVotacao?> ParticipacaoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default);

	/// <summary>Das votações informadas, aquelas em que o usuário já votou.</summary>
	Task<IReadOnlySet<Guid>> VotacoesEmQueParticipouAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default);

	/// <summary>Voto nominal do usuário na votação aberta, se houver.</summary>
	Task<VotoAberto?> VotoAbertoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default);

	/// <summary>Votos nominais da votação aberta.</summary>
	Task<IReadOnlyList<VotoAberto>> VotosAbertosAsync(Guid votacaoId, CancellationToken ct = default);

	/// <summary>Votos nominais do usuário nas votações informadas, sem rastrear, indexados pelo id da votação (uma consulta só).</summary>
	Task<IReadOnlyDictionary<Guid, VotoAberto>> VotosAbertosDoUsuarioAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default);

	/// <summary>Marca a participação para gravar.</summary>
	void Adicionar(ParticipacaoNaVotacao participacao);

	/// <summary>Marca o voto nominal para gravar.</summary>
	void Adicionar(VotoAberto voto);

	/// <summary>Marca o voto nominal para remover.</summary>
	void Remover(VotoAberto voto);

	/// <summary>Grava o que está pendente; devolve <c>false</c> se o banco recusou (índice único, concorrência) em vez de lançar.</summary>
	Task<bool> TentarGravarAsync(CancellationToken ct = default);

	/// <summary>Grava o que está pendente.</summary>
	Task SaveChangesAsync(CancellationToken ct = default);
}
