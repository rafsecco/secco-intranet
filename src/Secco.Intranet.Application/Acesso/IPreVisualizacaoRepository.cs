using Secco.Intranet.Domain.Acesso;

namespace Secco.Intranet.Application.Acesso;

/// <summary>Porta de persistência da pré-visualização por perfis — sempre no banco do tenant atual (ADR-0005).</summary>
public interface IPreVisualizacaoRepository
{
	/// <summary>Pré-visualização de quem vê, desrastreada; <c>null</c> se não houver.</summary>
	/// <param name="quemVe">Identificador de quem vê.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default);

	/// <summary>Apaga a pré-visualização de <c>nova.QuemVe</c> e grava a nova, num só <c>SaveChanges</c>.</summary>
	/// <param name="nova">Pré-visualização a gravar.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default);

	/// <summary>Remove a pré-visualização de quem vê e devolve a removida, ou <c>null</c> se não havia.</summary>
	/// <param name="quemVe">Identificador de quem vê.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	Task<PreVisualizacao?> RemoverDeAsync(string quemVe, CancellationToken cancellationToken = default);
}
