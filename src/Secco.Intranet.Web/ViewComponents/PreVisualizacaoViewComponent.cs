using Microsoft.AspNetCore.Mvc;
using Secco.Intranet.Web.Hosting;
using Secco.Intranet.Web.PreVisualizacao;
using Secco.Intranet.Web.Theming.Contracts;

namespace Secco.Intranet.Web.ViewComponents;

/// <summary>
/// Faixa do modo "acessar como". O layout invoca este componente uma vez, logo abaixo do
/// cabeçalho: ele não renderiza nada fora do modo, e nenhuma view de página escreve o aviso.
/// </summary>
public sealed class PreVisualizacaoViewComponent(FormatoDeDatas formato) : ViewComponent
{
	/// <summary>Renderiza a faixa, ou nada quando a pré-visualização não está em vigor.</summary>
	public IViewComponentResult Invoke()
	{
		var ativa = HttpContext.Features.Get<PreVisualizacaoAtiva>();

		if (ativa is null)
		{
			return Content(string.Empty);
		}

		var expiraAs = ativa.ExpiraEm.ToLocalTime().ToString(formato.PadraoDeHora, formato.Cultura);

		return View(new PreVisualizacaoModel(
			ativa.RotuloDoAlvo, ativa.Perfis, ativa.AvisoDaConta, expiraAs, PreVisualizacaoMiddleware.RotaDeSaida));
	}
}
