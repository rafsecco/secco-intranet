using Secco.Intranet.Application.Auditoria;

namespace Secco.Intranet.Application.Acesso;

/// <summary>Por que a pré-visualização acabou.</summary>
public enum MotivoDoFimDaPreVisualizacao
{
	/// <summary>A pessoa saiu.</summary>
	Saiu = 1,

	/// <summary>Passou do tempo de vida.</summary>
	Expirou = 2,
}

/// <summary>Encerra a pré-visualização do ator atual e registra o fim — só se havia uma em andamento.</summary>
public sealed class EncerrarPreVisualizacaoHandler(
	IPreVisualizacaoRepository repositorio,
	ITrilhaDeAuditoria trilha,
	IAtorAtual ator)
{
	/// <summary>Remove a pré-visualização do ator, se houver, e registra o <paramref name="motivo"/>.</summary>
	/// <param name="motivo">Por que acabou.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task HandleAsync(MotivoDoFimDaPreVisualizacao motivo, CancellationToken cancellationToken = default)
	{
		if (ator.Atual() is not { } atual)
		{
			return;
		}

		var removida = await repositorio.RemoverDeAsync(atual.Id, cancellationToken).ConfigureAwait(false);
		if (removida is null)
		{
			return;
		}

		await AuditoriaDeAcesso.PreVisualizacaoEncerradaAsync(trilha, removida.AlvoId, motivo, cancellationToken).ConfigureAwait(false);
	}
}
