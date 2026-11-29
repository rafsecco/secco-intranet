using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Infrastructure.Repositories;

/// <summary>Persistência de publicações no banco do tenant atual.</summary>
internal sealed class PublicacaoRepository(IntranetDbContext context) : IPublicacaoRepository
{
	public async Task AddAsync(Publicacao publicacao, CancellationToken cancellationToken = default)
	{
		context.Publicacoes.Add(publicacao);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
	}

	public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

	public async Task<bool> TentarGravarAsync(CancellationToken cancellationToken = default)
	{
		try
		{
			await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

			return true;
		}
		catch (DbUpdateConcurrencyException)
		{
			return false;
		}
	}

	public async Task<PublicacaoComSetor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
	{
		// Rastreada e com os setores do público: a edição os substitui.
		var publicacao = await context.Publicacoes
			.Include(p => p.SetoresDoPublico)
			.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
			.ConfigureAwait(false);

		if (publicacao is null)
		{
			return null;
		}

		var setor = await context.Setores
			.AsNoTracking()
			.Where(s => s.Id == publicacao.SetorId)
			.Select(s => new { s.Nome, s.Slug })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);

		if (setor is null)
		{
			return null;
		}

		var idsDoPublico = publicacao.SetoresDoPublico.Select(s => s.SetorId).ToList();

		var publico = idsDoPublico.Count == 0
			? []
			: await context.Setores
				.AsNoTracking()
				.Where(s => idsDoPublico.Contains(s.Id))
				.OrderBy(s => s.Nome)
				.Select(s => new SetorDoPublicoDto(s.Id, s.Nome, s.Slug))
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

		var votacaoId = publicacao.Tipo == TipoPublicacao.Votacao
			? await context.Votacoes
				.AsNoTracking()
				.Where(v => v.PublicacaoId == publicacao.Id)
				.Select(v => (Guid?)v.Id)
				.FirstOrDefaultAsync(cancellationToken)
				.ConfigureAwait(false)
			: null;

		return new PublicacaoComSetor(publicacao, setor.Nome, setor.Slug, publico, votacaoId);
	}

	public async Task<PagedResult<PublicacaoDto>> ListarNoMuralAsync(
		MuralCriteria criteria,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(criteria);

		var consulta = context.Publicacoes
			.AsNoTracking()
			.Where(publicacao => publicacao.Ativo)
			.Where(publicacao => publicacao.PublicadoEm <= criteria.Agora)
			.Where(publicacao => publicacao.ExpiraEm == null || publicacao.ExpiraEm > criteria.Agora)
			.Join(
				context.Setores,
				publicacao => publicacao.SetorId,
				setor => setor.Id,
				(publicacao, setor) => new { Publicacao = publicacao, Setor = setor });

		if (criteria.Tipo is not null)
		{
			consulta = consulta.Where(par => par.Publicacao.Tipo == criteria.Tipo);
		}

		if (criteria.ExigirVisibilidade)
		{
			var slugs = criteria.SetoresDoLeitor.ToList();

			// Tradução SQL de PublicoDaPublicacao.Ve: as duas precisam concordar.
			consulta = consulta.Where(par =>
				par.Publicacao.Visibilidade == Visibilidade.Empresa
				|| (par.Publicacao.Visibilidade == Visibilidade.Setor && slugs.Contains(par.Setor.Slug))
				|| (par.Publicacao.Visibilidade == Visibilidade.SetoresEscolhidos
					&& par.Publicacao.SetoresDoPublico.Any(escolhido =>
						context.Setores.Any(setor => setor.Id == escolhido.SetorId && slugs.Contains(setor.Slug)))));
		}

		var total = await consulta.LongCountAsync(cancellationToken).ConfigureAwait(false);

		// A ordenação vem ANTES da projeção: ordenar por campo do DTO faria o provider tentar
		// traduzir o próprio construtor, que ele não sabe traduzir.
		var itens = await consulta
			.OrderByDescending(par => par.Publicacao.PublicadoEm)
			.ThenByDescending(par => par.Publicacao.Id)
			.Skip(criteria.Page.Skip)
			.Take(criteria.Page.Size)
			.Select(par => new PublicacaoDto(
				par.Publicacao.Id,
				par.Publicacao.Titulo,
				par.Publicacao.Corpo,
				par.Publicacao.Tipo,
				par.Publicacao.Visibilidade,
				par.Publicacao.Prioridade,
				par.Publicacao.PublicadoEm,
				par.Publicacao.ExpiraEm,
				par.Publicacao.Ativo,
				par.Setor.Id,
				par.Setor.Nome,
				par.Setor.Slug,
				par.Publicacao.CriadoPor,
				par.Publicacao.ImagemCaminhoRelativo != null,
				par.Publicacao.ImagemDescricao))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var completos = await CompletarAsync(itens, cancellationToken).ConfigureAwait(false);

		return PagedResult.Create(completos, criteria.Page, total);
	}

	public async Task<IReadOnlyList<PublicacaoDto>> ListarDoSetorAsync(
		string setorSlug,
		CancellationToken cancellationToken = default)
	{
		var itens = await context.Publicacoes
			.AsNoTracking()
			.Join(
				context.Setores.Where(setor => setor.Slug == setorSlug),
				publicacao => publicacao.SetorId,
				setor => setor.Id,
				(publicacao, setor) => new { Publicacao = publicacao, Setor = setor })
			.OrderByDescending(par => par.Publicacao.PublicadoEm)
			.Select(par => new PublicacaoDto(
				par.Publicacao.Id,
				par.Publicacao.Titulo,
				par.Publicacao.Corpo,
				par.Publicacao.Tipo,
				par.Publicacao.Visibilidade,
				par.Publicacao.Prioridade,
				par.Publicacao.PublicadoEm,
				par.Publicacao.ExpiraEm,
				par.Publicacao.Ativo,
				par.Setor.Id,
				par.Setor.Nome,
				par.Setor.Slug,
				par.Publicacao.CriadoPor,
				par.Publicacao.ImagemCaminhoRelativo != null,
				par.Publicacao.ImagemDescricao))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		return await CompletarAsync(itens, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Anexa a cada publicação os setores do público e o identificador da votação. Vai numa segunda
	/// consulta por página: coleção dentro da projeção do construtor não é traduzida pelo provider.
	/// </summary>
	private async Task<List<PublicacaoDto>> CompletarAsync(
		List<PublicacaoDto> itens,
		CancellationToken cancellationToken)
	{
		var comPublico = itens
			.Where(i => i.Visibilidade == Visibilidade.SetoresEscolhidos)
			.Select(i => i.Id)
			.ToList();

		var votacoes = itens
			.Where(i => i.Tipo == TipoPublicacao.Votacao)
			.Select(i => i.Id)
			.ToList();

		if (comPublico.Count == 0 && votacoes.Count == 0)
		{
			return itens;
		}

		var publicos = comPublico.Count == 0
			? new Dictionary<Guid, IReadOnlyList<SetorDoPublicoDto>>()
			: (await context.Set<SetorDoPublico>()
				.AsNoTracking()
				.Where(v => comPublico.Contains(v.PublicacaoId))
				.Join(
					context.Setores,
					v => v.SetorId,
					setor => setor.Id,
					(v, setor) => new { v.PublicacaoId, Setor = new SetorDoPublicoDto(setor.Id, setor.Nome, setor.Slug) })
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false))
				.GroupBy(x => x.PublicacaoId)
				.ToDictionary(g => g.Key, g => (IReadOnlyList<SetorDoPublicoDto>)[.. g.Select(x => x.Setor).OrderBy(x => x.Nome)]);

		var idsDeVotacao = votacoes.Count == 0
			? new Dictionary<Guid, Guid>()
			: await context.Votacoes
				.AsNoTracking()
				.Where(v => votacoes.Contains(v.PublicacaoId))
				.ToDictionaryAsync(v => v.PublicacaoId, v => v.Id, cancellationToken)
				.ConfigureAwait(false);

		return itens
			.Select(i => i with
			{
				SetoresDoPublico = publicos.GetValueOrDefault(i.Id) ?? [],
				VotacaoId = idsDeVotacao.TryGetValue(i.Id, out var votacaoId) ? votacaoId : null,
			})
			.ToList();
	}
}
