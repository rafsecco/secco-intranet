using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Secco.Intranet.Web.Extensibility;
using Secco.Intranet.Web.PreVisualizacao;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

public class SomenteLeituraNaPreVisualizacaoFilterTests
{
	private static AuthorizationFilterContext Contexto(string metodo, bool modoLigado, params object[] metadados)
	{
		var http = new DefaultHttpContext();
		http.Request.Method = metodo;
		if (modoLigado)
		{
			http.Features.Set(new PreVisualizacaoAtiva(Guid.NewGuid(), "Alvo", ["tenant-member"], null, DateTimeOffset.UtcNow.AddMinutes(30)));
		}

		var acao = new ActionDescriptor { EndpointMetadata = [.. metadados] };

		return new AuthorizationFilterContext(new ActionContext(http, new RouteData(), acao), []);
	}

	private static async Task<IActionResult?> ExecutarAsync(AuthorizationFilterContext contexto)
	{
		await new SomenteLeituraNaPreVisualizacaoFilter().OnAuthorizationAsync(contexto);

		return contexto.Result;
	}

	[Fact]
	public async Task GetComPoliticaDeExportacao_NoModo_Recusa403()
	{
		var resultado = await ExecutarAsync(Contexto("GET", true, new EnableRateLimitingAttribute(PoliticaDeExportacao.Nome)));

		resultado.Should().BeOfType<ViewResult>().Which.StatusCode.Should().Be(403);
	}

	[Fact]
	public async Task GetSemPoliticaDeExportacao_NoModo_Passa() =>
		(await ExecutarAsync(Contexto("GET", true, new EnableRateLimitingAttribute("outra")))).Should().BeNull();

	[Fact]
	public async Task GetBloqueado_NoModo_Recusa403() =>
		(await ExecutarAsync(Contexto("GET", true, new BloqueadoNaPreVisualizacaoAttribute()))).Should().BeOfType<ViewResult>();

	[Fact]
	public async Task Post_NoModo_Recusa403() =>
		(await ExecutarAsync(Contexto("POST", true))).Should().BeOfType<ViewResult>();

	[Fact]
	public async Task PostComPoliticaDeExportacao_SemModo_Passa() =>
		(await ExecutarAsync(Contexto("POST", false, new EnableRateLimitingAttribute(PoliticaDeExportacao.Nome)))).Should().BeNull();
}
