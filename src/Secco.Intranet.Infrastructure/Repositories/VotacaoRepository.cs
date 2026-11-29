using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain.Votacoes;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.Intranet.Infrastructure.Persistencia;

namespace Secco.Intranet.Infrastructure.Repositories;

/// <summary>Persistência das votações, participações e votos nominais no banco do tenant atual.</summary>
internal sealed class VotacaoRepository(IntranetDbContext context) : IVotacaoRepository
{
	public async Task<T> ComVotacaoTravadaAsync<T>(Guid votacaoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default)
	{
		// A estratégia de execução repete o bloco inteiro quando o provedor reconhece uma falha
		// passageira; a transação precisa estar dentro dela, não em volta.
		var estrategia = context.Database.CreateExecutionStrategy();

		return await estrategia.ExecuteAsync(async token =>
		{
			await using var transacao = await context.Database.BeginTransactionAsync(token).ConfigureAwait(false);

			await TravaDeLinha.AdquirirAsync<Votacao>(context, votacaoId, token).ConfigureAwait(false);

			var resultado = await acao(token).ConfigureAwait(false);

			await transacao.CommitAsync(token).ConfigureAwait(false);

			return resultado;
		}, ct).ConfigureAwait(false);
	}

	public async Task AddAsync(Votacao votacao, CancellationToken ct = default)
	{
		context.Votacoes.Add(votacao);
		await context.SaveChangesAsync(ct).ConfigureAwait(false);
	}

	public async Task<Votacao?> GetPorPublicacaoAsync(Guid publicacaoId, CancellationToken ct = default) =>
		await context.Votacoes
			.Include(votacao => votacao.Opcoes.OrderBy(opcao => opcao.Ordem))
			.FirstOrDefaultAsync(votacao => votacao.PublicacaoId == publicacaoId, ct)
			.ConfigureAwait(false);

	public async Task<IReadOnlyDictionary<Guid, Votacao>> ListarPorPublicacoesAsync(IReadOnlyCollection<Guid> publicacoes, CancellationToken ct = default)
	{
		if (publicacoes.Count == 0)
		{
			return new Dictionary<Guid, Votacao>();
		}

		var ids = publicacoes.ToArray();

		var votacoes = await context.Votacoes
			.AsNoTracking()
			.Include(votacao => votacao.Opcoes.OrderBy(opcao => opcao.Ordem))
			.Where(votacao => ids.Contains(votacao.PublicacaoId))
			.ToListAsync(ct)
			.ConfigureAwait(false);

		return votacoes.ToDictionary(votacao => votacao.PublicacaoId);
	}

	public async Task<ParticipacaoNaVotacao?> ParticipacaoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
		await context.ParticipacoesNasVotacoes
			.FirstOrDefaultAsync(p => p.VotacaoId == votacaoId && p.UsuarioId == usuarioId, ct)
			.ConfigureAwait(false);

	public async Task<IReadOnlySet<Guid>> VotacoesEmQueParticipouAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default)
	{
		if (votacoes.Count == 0)
		{
			return new HashSet<Guid>();
		}

		var ids = votacoes.ToArray();

		var participou = await context.ParticipacoesNasVotacoes
			.AsNoTracking()
			.Where(p => p.UsuarioId == usuarioId && ids.Contains(p.VotacaoId))
			.Select(p => p.VotacaoId)
			.ToListAsync(ct)
			.ConfigureAwait(false);

		return participou.ToHashSet();
	}

	public async Task<VotoAberto?> VotoAbertoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
		await context.VotosAbertos
			.FirstOrDefaultAsync(v => v.VotacaoId == votacaoId && v.UsuarioId == usuarioId, ct)
			.ConfigureAwait(false);

	public async Task<IReadOnlyList<VotoAberto>> VotosAbertosAsync(Guid votacaoId, CancellationToken ct = default) =>
		await context.VotosAbertos
			.AsNoTracking()
			.Where(v => v.VotacaoId == votacaoId)
			.OrderBy(v => v.Em)
			.ToListAsync(ct)
			.ConfigureAwait(false);

	public async Task<IReadOnlyDictionary<Guid, VotoAberto>> VotosAbertosDoUsuarioAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default)
	{
		if (votacoes.Count == 0)
		{
			return new Dictionary<Guid, VotoAberto>();
		}

		var ids = votacoes.ToArray();

		var votos = await context.VotosAbertos
			.AsNoTracking()
			.Where(v => v.UsuarioId == usuarioId && ids.Contains(v.VotacaoId))
			.ToListAsync(ct)
			.ConfigureAwait(false);

		return votos.ToDictionary(v => v.VotacaoId);
	}

	public void Adicionar(Votacao votacao) => context.Votacoes.Add(votacao);

	public void Remover(Votacao votacao) => context.Votacoes.Remove(votacao);

	public void Adicionar(ParticipacaoNaVotacao participacao) => context.ParticipacoesNasVotacoes.Add(participacao);

	public void Adicionar(VotoAberto voto) => context.VotosAbertos.Add(voto);

	public void Remover(VotoAberto voto) => context.VotosAbertos.Remove(voto);

	public async Task<bool> TentarGravarAsync(CancellationToken ct = default)
	{
		try
		{
			await context.SaveChangesAsync(ct).ConfigureAwait(false);

			return true;
		}
		catch (DbUpdateException)
		{
			// Índice único da participação (corrida que escapou da trava) ou token de versão.
			return false;
		}
	}

	public async Task SaveChangesAsync(CancellationToken ct = default) =>
		await context.SaveChangesAsync(ct).ConfigureAwait(false);
}
