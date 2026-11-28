using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>Persistência dos modelos de processo (com etapas, itens e dependências).</summary>
public interface IModeloDeProcessoRepository
{
	/// <summary>Adiciona e grava um modelo novo.</summary>
	Task AddAsync(ModeloDeProcesso modelo, CancellationToken ct = default);

	/// <summary>Obtém o modelo com as etapas, rastreado para edição.</summary>
	Task<ModeloDeProcesso?> GetAsync(Guid id, CancellationToken ct = default);

	/// <summary>Modelos do setor (ativos ou não), com etapas, em ordem de nome.</summary>
	Task<IReadOnlyList<ModeloDeProcesso>> ListarDoSetorAsync(Guid setorId, CancellationToken ct = default);

	/// <summary>Modelos ativos de todos os setores, com etapas, para a tela "Abrir um caso".</summary>
	Task<IReadOnlyList<ModeloDeProcesso>> ListarAtivosAsync(CancellationToken ct = default);

	/// <summary>Indica se o setor já tem um modelo com o nome (sem diferenciar maiúsculas), ignorando <paramref name="ignorarId"/>.</summary>
	Task<bool> NomeEmUsoAsync(Guid setorId, string nome, Guid? ignorarId, CancellationToken ct = default);

	/// <summary>Indica se existe algum caso aberto a partir do modelo.</summary>
	Task<bool> TemCasoAsync(Guid modeloId, CancellationToken ct = default);

	/// <summary>Marca o modelo para remoção; grava no próximo <see cref="SaveChangesAsync"/>.</summary>
	void Remover(ModeloDeProcesso modelo);

	/// <summary>Grava as alterações pendentes.</summary>
	Task SaveChangesAsync(CancellationToken ct = default);
}
