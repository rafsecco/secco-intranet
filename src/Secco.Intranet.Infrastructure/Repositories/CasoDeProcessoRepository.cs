using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.Intranet.Infrastructure.Persistencia;

namespace Secco.Intranet.Infrastructure.Repositories;

/// <summary>Persistência dos casos de processo e das consultas de pendência no banco do tenant atual.</summary>
internal sealed class CasoDeProcessoRepository(IntranetDbContext context) : ICasoDeProcessoRepository
{
	public async Task<T> ComCasoTravadoAsync<T>(Guid casoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default)
	{
		// A estratégia de execução repete o bloco inteiro quando o provedor reconhece uma falha
		// passageira; a transação precisa estar dentro dela, não em volta.
		var estrategia = context.Database.CreateExecutionStrategy();

		return await estrategia.ExecuteAsync(async token =>
		{
			await using var transacao = await context.Database.BeginTransactionAsync(token).ConfigureAwait(false);

			await TravaDeLinha.AdquirirAsync<CasoDeProcesso>(context, casoId, token).ConfigureAwait(false);

			var resultado = await acao(token).ConfigureAwait(false);

			await transacao.CommitAsync(token).ConfigureAwait(false);

			return resultado;
		}, ct).ConfigureAwait(false);
	}

	public async Task AddAsync(CasoDeProcesso caso, CancellationToken ct = default)
	{
		context.CasosDeProcesso.Add(caso);
		await context.SaveChangesAsync(ct).ConfigureAwait(false);
	}

	public async Task<CasoDeProcesso?> GetAsync(Guid id, CancellationToken ct = default) =>
		await ComTudo(context.CasosDeProcesso)
			.FirstOrDefaultAsync(caso => caso.Id == id, ct)
			.ConfigureAwait(false);

	public async Task<IReadOnlyList<EtapaPendente>> ListarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default)
	{
		if (setores.Count == 0)
		{
			return [];
		}

		var ids = setores.ToArray();

		var linhas = await EtapasAbertasDosSetores(ids)
			.OrderBy(par => par.Etapa.VenceEm)
			.ThenBy(par => par.Caso.AbertoEm)
			.Select(par => new
			{
				CasoId = par.Caso.Id,
				TituloDoCaso = par.Caso.Titulo,
				EtapaId = par.Etapa.Id,
				NomeDaEtapa = par.Etapa.Nome,
				SetorId = par.Etapa.SetorResponsavelId,
				par.Etapa.NomeDoSetor,
				par.Etapa.VenceEm,
			})
			.ToListAsync(ct)
			.ConfigureAwait(false);

		return linhas
			.Select(l => new EtapaPendente(l.CasoId, l.TituloDoCaso, l.EtapaId, l.NomeDaEtapa, l.SetorId, l.NomeDoSetor, l.VenceEm!.Value))
			.ToList();
	}

	public async Task<int> ContarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default)
	{
		if (setores.Count == 0)
		{
			return 0;
		}

		return await EtapasAbertasDosSetores(setores.ToArray()).CountAsync(ct).ConfigureAwait(false);
	}

	public async Task<IReadOnlyList<CasoDeProcesso>> ListarAbertosPorAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct = default)
	{
		var corte = agora.AddDays(-30);

		return await context.CasosDeProcesso
			.AsNoTracking()
			.Include(caso => caso.Etapas.OrderBy(etapa => etapa.Ordem))
			.Where(caso => caso.AbertoPor.UsuarioId == usuarioId
				&& (caso.Estado == EstadoDoCaso.EmAndamento || caso.TerminadoEm >= corte))
			.OrderByDescending(caso => caso.AbertoEm)
			.ToListAsync(ct)
			.ConfigureAwait(false);
	}

	public async Task<IReadOnlyList<CasoDeProcesso>> ListarComEtapaVencidaSemAvisoAsync(DateOnly hoje, int limite, CancellationToken ct = default) =>
		await context.CasosDeProcesso
			.Include(caso => caso.Etapas.OrderBy(etapa => etapa.Ordem))
			.Where(caso => caso.Estado == EstadoDoCaso.EmAndamento
				&& caso.Etapas.Any(etapa => etapa.Estado == EstadoDaEtapa.Aberta
					&& etapa.VenceEm < hoje
					&& !etapa.AvisoDeAtrasoEnviado))
			.OrderBy(caso => caso.AbertoEm)
			.Take(limite)
			.ToListAsync(ct)
			.ConfigureAwait(false);

	public async Task<bool> TentarGravarAsync(CasoDeProcesso caso, CancellationToken ct = default)
	{
		try
		{
			await context.SaveChangesAsync(ct).ConfigureAwait(false);

			return true;
		}
		catch (DbUpdateConcurrencyException)
		{
			// O caso rastreado ficou velho: solta o grafo para quem quiser tentar de novo ler do banco.
			Destacar(caso);

			return false;
		}
	}

	public async Task<CasoDeProcesso?> RecarregarAsync(Guid id, CancellationToken ct = default)
	{
		var rastreado = context.ChangeTracker.Entries<CasoDeProcesso>().FirstOrDefault(entrada => entrada.Entity.Id == id);
		if (rastreado is not null)
		{
			Destacar(rastreado.Entity);
		}

		return await GetAsync(id, ct).ConfigureAwait(false);
	}

	public async Task SaveChangesAsync(CancellationToken ct = default) =>
		await context.SaveChangesAsync(ct).ConfigureAwait(false);

	/// <summary>Etapas abertas, com data de vencimento, de casos em andamento nos setores informados.</summary>
	private IQueryable<EtapaComCaso> EtapasAbertasDosSetores(Guid[] setores) =>
		from etapa in context.EtapasDoCaso.AsNoTracking()
		join caso in context.CasosDeProcesso.AsNoTracking() on etapa.CasoId equals caso.Id
		where etapa.Estado == EstadoDaEtapa.Aberta
			&& etapa.VenceEm != null
			&& caso.Estado == EstadoDoCaso.EmAndamento
			&& setores.Contains(etapa.SetorResponsavelId)
		select new EtapaComCaso { Etapa = etapa, Caso = caso };

	/// <summary>
	/// O agregado completo, com as coleções na ordem que o domínio espera (itens pelo índice, etapas pela ordem).
	/// Consulta dividida: evita o produto cartesiano entre etapas, itens, comentários e anexos.
	/// </summary>
	private static IQueryable<CasoDeProcesso> ComTudo(IQueryable<CasoDeProcesso> consulta) =>
		consulta
			.Include(caso => caso.Etapas.OrderBy(etapa => etapa.Ordem))
				.ThenInclude(etapa => etapa.Itens.OrderBy(item => item.Indice))
			.Include(caso => caso.Comentarios.OrderBy(comentario => comentario.Em))
			.Include(caso => caso.Anexos.OrderBy(anexo => anexo.EnviadoEm))
			.AsSplitQuery();

	/// <summary>Par de etapa e caso da junção das pendências.</summary>
	private sealed class EtapaComCaso
	{
		public required EtapaDoCaso Etapa { get; init; }

		public required CasoDeProcesso Caso { get; init; }
	}

	private void Destacar(CasoDeProcesso caso)
	{
		// Copia antes de soltar: soltar uma entidade mexe nas coleções de navegação que estão sendo percorridas.
		List<object> grafo =
		[
			caso,
			.. caso.Etapas,
			.. caso.Etapas.SelectMany(etapa => etapa.Itens),
			.. caso.Comentarios,
			.. caso.Anexos,
		];

		foreach (var entidade in grafo)
		{
			context.Entry(entidade).State = EntityState.Detached;
		}
	}
}
