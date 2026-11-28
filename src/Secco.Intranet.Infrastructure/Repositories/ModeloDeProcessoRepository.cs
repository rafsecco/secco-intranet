using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Infrastructure.Contexts;

namespace Secco.Intranet.Infrastructure.Repositories;

/// <summary>Persistência dos modelos de processo no banco do tenant atual.</summary>
internal sealed class ModeloDeProcessoRepository(IntranetDbContext context) : IModeloDeProcessoRepository
{
	public async Task AddAsync(ModeloDeProcesso modelo, CancellationToken ct = default)
	{
		context.ModelosDeProcesso.Add(modelo);
		await context.SaveChangesAsync(ct).ConfigureAwait(false);
	}

	public async Task<ModeloDeProcesso?> GetAsync(Guid id, CancellationToken ct = default)
	{
		// A ordem das etapas importa para o domínio (a anterior é a de índice menor): vem do banco.
		return await context.ModelosDeProcesso
			.Include(m => m.Etapas.OrderBy(e => e.Ordem))
			.FirstOrDefaultAsync(m => m.Id == id, ct)
			.ConfigureAwait(false);
	}

	public async Task<IReadOnlyList<ModeloDeProcesso>> ListarDoSetorAsync(Guid setorId, CancellationToken ct = default) =>
		await ListarAsync(context.ModelosDeProcesso.Where(m => m.SetorId == setorId), ct).ConfigureAwait(false);

	public async Task<IReadOnlyList<ModeloDeProcesso>> ListarAtivosAsync(CancellationToken ct = default) =>
		await ListarAsync(context.ModelosDeProcesso.Where(m => m.Ativo), ct).ConfigureAwait(false);

	public async Task<bool> NomeEmUsoAsync(Guid setorId, string nome, Guid? ignorarId, CancellationToken ct = default)
	{
		var procurado = nome.Trim().ToLower();

		return await context.ModelosDeProcesso
			.AnyAsync(m => m.SetorId == setorId
				&& m.Nome.ToLower() == procurado
				&& (ignorarId == null || m.Id != ignorarId), ct)
			.ConfigureAwait(false);
	}

	public async Task<bool> TemCasoAsync(Guid modeloId, CancellationToken ct = default) =>
		await context.CasosDeProcesso.AnyAsync(c => c.ModeloId == modeloId, ct).ConfigureAwait(false);

	public void Remover(ModeloDeProcesso modelo) => context.ModelosDeProcesso.Remove(modelo);

	public async Task SaveChangesAsync(CancellationToken ct = default) =>
		await context.SaveChangesAsync(ct).ConfigureAwait(false);

	private static async Task<IReadOnlyList<ModeloDeProcesso>> ListarAsync(IQueryable<ModeloDeProcesso> consulta, CancellationToken ct)
	{
		return await consulta
			.AsNoTracking()
			.Include(m => m.Etapas.OrderBy(e => e.Ordem))
			.OrderBy(m => m.Nome)
			.ToListAsync(ct)
			.ConfigureAwait(false);
	}
}
