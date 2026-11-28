using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Tests.Support;

/// <summary>Repositório de <see cref="ModeloDeProcesso"/> em memória, para os testes de handler.</summary>
public sealed class ModeloDeProcessoRepositorioFalso : IModeloDeProcessoRepository
{
	/// <summary>Modelos existentes — os testes montam o cenário mexendo aqui direto.</summary>
	public List<ModeloDeProcesso> Modelos { get; } = [];

	/// <summary>Modelos que já têm caso.</summary>
	public HashSet<Guid> ComCaso { get; } = [];

	/// <summary>Quantas vezes <see cref="SaveChangesAsync"/> foi chamado.</summary>
	public int Gravacoes { get; private set; }

	public Task AddAsync(ModeloDeProcesso modelo, CancellationToken ct = default)
	{
		Modelos.Add(modelo);

		return Task.CompletedTask;
	}

	public Task<ModeloDeProcesso?> GetAsync(Guid id, CancellationToken ct = default) =>
		Task.FromResult(Modelos.FirstOrDefault(modelo => modelo.Id == id));

	public Task<IReadOnlyList<ModeloDeProcesso>> ListarDoSetorAsync(Guid setorId, CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyList<ModeloDeProcesso>>([.. Modelos.Where(modelo => modelo.SetorId == setorId).OrderBy(modelo => modelo.Nome)]);

	public Task<IReadOnlyList<ModeloDeProcesso>> ListarAtivosAsync(CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyList<ModeloDeProcesso>>([.. Modelos.Where(modelo => modelo.Ativo)]);

	public Task<bool> NomeEmUsoAsync(Guid setorId, string nome, Guid? ignorarId, CancellationToken ct = default) =>
		Task.FromResult(Modelos.Any(modelo => modelo.SetorId == setorId && modelo.Id != ignorarId
			&& string.Equals(modelo.Nome, nome, StringComparison.OrdinalIgnoreCase)));

	public Task<bool> TemCasoAsync(Guid modeloId, CancellationToken ct = default) => Task.FromResult(ComCaso.Contains(modeloId));

	public void Remover(ModeloDeProcesso modelo) => Modelos.Remove(modelo);

	public Task SaveChangesAsync(CancellationToken ct = default)
	{
		Gravacoes++;

		return Task.CompletedTask;
	}
}
