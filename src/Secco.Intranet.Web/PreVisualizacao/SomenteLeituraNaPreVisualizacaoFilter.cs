using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Secco.Intranet.Web.Extensibility;

namespace Secco.Intranet.Web.PreVisualizacao;

/// <summary>
/// Deixa a pré-visualização só de leitura: com o modo ligado, recusa qualquer requisição que não seja
/// <c>GET</c>/<c>HEAD</c> (exceto a saída), as actions marcadas com <see cref="BloqueadoNaPreVisualizacaoAttribute"/>
/// e as exportações. Roda antes de qualquer outro filtro de autorização, inclusive o antifalsificação,
/// para a recusa ser sempre a mesma página, com ou sem token.
/// </summary>
public sealed class SomenteLeituraNaPreVisualizacaoFilter : IAsyncAuthorizationFilter, IOrderedFilter
{
	/// <summary>Primeiro da fila.</summary>
	public int Order => int.MinValue;

	/// <inheritdoc />
	public Task OnAuthorizationAsync(AuthorizationFilterContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (context.HttpContext.Features.Get<PreVisualizacaoAtiva>() is null || !DeveRecusar(context))
		{
			return Task.CompletedTask;
		}

		context.Result = new ViewResult
		{
			ViewName = "~/Views/PreVisualizacao/SomenteLeitura.cshtml",
			StatusCode = StatusCodes.Status403Forbidden,
			ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
		};

		return Task.CompletedTask;
	}

	private static bool DeveRecusar(AuthorizationFilterContext context)
	{
		var metodo = context.HttpContext.Request.Method;
		var leitura = HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo);
		var ehSaida = context.ActionDescriptor is ControllerActionDescriptor acao
			&& acao.ControllerTypeInfo.AsType() == typeof(Controllers.PreVisualizacaoController)
			&& acao.ActionName == nameof(Controllers.PreVisualizacaoController.Sair);

		if (!leitura && !ehSaida)
		{
			return true;
		}

		var metadados = context.ActionDescriptor.EndpointMetadata;

		return metadados.OfType<BloqueadoNaPreVisualizacaoAttribute>().Any()
			|| metadados.OfType<EnableRateLimitingAttribute>().Any(limite => limite.PolicyName == PoliticaDeExportacao.Nome);
	}
}
