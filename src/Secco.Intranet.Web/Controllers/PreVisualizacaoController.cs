using Microsoft.AspNetCore.Mvc;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Web.PreVisualizacao;

namespace Secco.Intranet.Web.Controllers;

/// <summary>
/// Saída da pré-visualização. Sem gate de papel: ela roda com os perfis reais do <c>intranet-admin</c>
/// (o middleware não os troca nesta rota) e, sem o modo ligado, não faz nada além de voltar ao Mural.
/// </summary>
/// <param name="encerrar">Encerramento da pré-visualização.</param>
public sealed class PreVisualizacaoController(EncerrarPreVisualizacaoHandler encerrar) : Controller
{
	/// <summary>Encerra a pré-visualização e volta ao detalhe da conta que estava sendo vista.</summary>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Sair(CancellationToken cancellationToken = default)
	{
		var ativa = HttpContext.Features.Get<PreVisualizacaoAtiva>();

		await encerrar.HandleAsync(MotivoDoFimDaPreVisualizacao.Saiu, cancellationToken);

		return ativa is null
			? RedirectToAction("Index", "Mural")
			: RedirectToAction("Usuario", "Acesso", new { id = ativa.AlvoId });
	}
}
