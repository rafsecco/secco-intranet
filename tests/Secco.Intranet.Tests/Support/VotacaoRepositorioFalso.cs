using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Domain.Votacoes;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Tests.Support;

/// <summary>Repositório de votações em memória para os testes de unidade dos handlers de publicação.</summary>
internal sealed class VotacaoRepositorioFalso : IVotacaoRepository
{
	/// <summary>Votações marcadas para gravar.</summary>
	public List<Votacao> Adicionadas { get; } = [];

	/// <summary>Votações marcadas para remover.</summary>
	public List<Votacao> Removidas { get; } = [];

	/// <summary>Votação devolvida por <see cref="GetPorPublicacaoAsync"/>.</summary>
	public Votacao? Existente { get; init; }

	public void Adicionar(Votacao votacao) => Adicionadas.Add(votacao);

	public void Remover(Votacao votacao) => Removidas.Add(votacao);

	public Task<Votacao?> GetPorPublicacaoAsync(Guid publicacaoId, CancellationToken ct = default) =>
		Task.FromResult(Existente);

	public Task<T> ComVotacaoTravadaAsync<T>(Guid votacaoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task AddAsync(Votacao votacao, CancellationToken ct = default) => throw new NotSupportedException();

	public Task<IReadOnlyDictionary<Guid, Votacao>> ListarPorPublicacoesAsync(IReadOnlyCollection<Guid> publicacoes, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task<ParticipacaoNaVotacao?> ParticipacaoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task<IReadOnlySet<Guid>> VotacoesEmQueParticipouAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task<VotoAberto?> VotoAbertoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task<IReadOnlyList<VotoAberto>> VotosAbertosAsync(Guid votacaoId, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public void Adicionar(ParticipacaoNaVotacao participacao) => throw new NotSupportedException();

	public void Adicionar(VotoAberto voto) => throw new NotSupportedException();

	public void Remover(VotoAberto voto) => throw new NotSupportedException();

	public Task<IReadOnlyDictionary<Guid, VotoAberto>> VotosAbertosDoUsuarioAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default) =>
		throw new NotSupportedException();

	public Task<bool> TentarGravarAsync(CancellationToken ct = default) => Task.FromResult(true);

	public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Repositório de setores que não conhece nenhum: basta para handlers que não consultam setores.</summary>
internal sealed class SetorRepositorioVazioFalso : ISetorRepository
{
	public Task AddAsync(Setor setor, CancellationToken cancellationToken = default) => Task.CompletedTask;

	public Task<Setor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
		Task.FromResult<Setor?>(null);

	public Task<Setor?> GetParaEdicaoAsync(Guid id, CancellationToken cancellationToken = default) =>
		Task.FromResult<Setor?>(null);

	public Task<Setor?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
		Task.FromResult<Setor?>(null);

	public Task<bool> ExistsBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
		Task.FromResult(false);

	public Task<PagedResult<Setor>> SearchAsync(SetorSearchCriteria criteria, CancellationToken cancellationToken = default) =>
		Task.FromResult(PagedResult.Empty<Setor>(new PageRequest(1)));

	public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
