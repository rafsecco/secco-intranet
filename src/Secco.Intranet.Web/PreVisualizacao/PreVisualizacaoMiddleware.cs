using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Web.Navigation;
using Secco.SharedKernel.Constants;

namespace Secco.Intranet.Web.PreVisualizacao;

/// <summary>
/// Durante a pré-visualização, troca os perfis do <c>intranet-admin</c> pelos do alvo: tudo o que lê
/// <c>HttpContext.User</c> passa a ver o produto como o alvo veria. O <c>sub</c> não muda.
/// </summary>
/// <param name="next">Próximo passo do pipeline.</param>
public sealed class PreVisualizacaoMiddleware(RequestDelegate next)
{
	/// <summary>Rota que encerra a pré-visualização; precisa funcionar com o modo ligado.</summary>
	public const string RotaDeSaida = "/PreVisualizacao/Sair";

	/// <summary>Executa o middleware.</summary>
	/// <param name="context">Contexto da requisição.</param>
	public async Task InvokeAsync(HttpContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var usuario = context.User;
		var sub = usuario.FindFirst(SeccoClaims.Subject)?.Value;
		if (usuario.Identity?.IsAuthenticated != true
			|| string.IsNullOrEmpty(sub)
			|| !AcessoAdministrativo.SomenteIntranetAdmin(usuario))
		{
			await next(context).ConfigureAwait(false);

			return;
		}

		// Os serviços saem do escopo só aqui: o repositório depende do banco do tenant, e requisições
		// sem tenant (favicon, saúde) ou sem intranet-admin não podem pagar por isso nem falhar nele.
		var servicos = context.RequestServices;
		var repositorio = servicos.GetRequiredService<IPreVisualizacaoRepository>();
		var linha = await repositorio.ObterDeAsync(sub, context.RequestAborted).ConfigureAwait(false);
		if (linha is null)
		{
			await next(context).ConfigureAwait(false);

			return;
		}

		if (linha.Vencida(servicos.GetRequiredService<TimeProvider>().GetUtcNow()))
		{
			await servicos.GetRequiredService<EncerrarPreVisualizacaoHandler>().HandleAsync(MotivoDoFimDaPreVisualizacao.Expirou, context.RequestAborted).ConfigureAwait(false);
			await next(context).ConfigureAwait(false);

			return;
		}

		var perfis = linha.ListaDePerfis();
		context.Features.Set(new PreVisualizacaoAtiva(linha.AlvoId, linha.RotuloDoAlvo, perfis, linha.AvisoDaConta, linha.ExpiraEm));

		// A saída lê o alvo da feature, mas roda com os perfis reais.
		if (!string.Equals(context.Request.Path.Value, RotaDeSaida, StringComparison.OrdinalIgnoreCase))
		{
			context.User = Trocar(usuario, perfis);

			// Escrita fora do MVC não passa pelo filtro que bloqueia a escrita na pré-visualização.
			var ehMvc = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null;
			if (!ehMvc && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
			{
				context.Response.StatusCode = StatusCodes.Status403Forbidden;

				return;
			}
		}

		await next(context).ConfigureAwait(false);
	}

	private static ClaimsPrincipal Trocar(ClaimsPrincipal original, IReadOnlyList<string> perfis)
	{
		var identidade = original.Identity as ClaimsIdentity;
		var nova = new ClaimsIdentity(
			original.Claims.Where(claim => claim.Type != SeccoClaims.Role).Concat(perfis.Select(perfil => new Claim(SeccoClaims.Role, perfil))),
			identidade?.AuthenticationType,
			identidade?.NameClaimType ?? ClaimsIdentity.DefaultNameClaimType,
			identidade?.RoleClaimType ?? ClaimsIdentity.DefaultRoleClaimType);

		return new ClaimsPrincipal(nova);
	}
}
