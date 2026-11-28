using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Web.Navigation;
using Secco.Intranet.Web.Processos;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Web.ViewComponents;

/// <summary>
/// Monta o menu e entrega ao markup do tema (ADR-0004): a lógica fica no core, a aparência
/// no tema. O componente não acessa repositório — usa o handler da Application (ADR-0002).
/// </summary>
/// <remarks>
/// O handler é resolvido dentro do método, e não pelo construtor, de propósito. Resolvê-lo
/// por injeção construiria o <c>DbContext</c> do tenant, e o menu está no layout de
/// <b>todas</b> as páginas: numa requisição sem tenant resolvido — a página de erro, uma
/// rota anônima — isso derrubaria a página inteira em vez de apenas deixar o menu sem
/// setores.
/// </remarks>
/// <param name="serviceProvider">Escopo da requisição, para resolver o handler sob demanda.</param>
/// <param name="tenantContext">Tenant da requisição atual.</param>
/// <param name="configuration">Configuração do host, para saber se a autenticação está ativa.</param>
/// <param name="environment">Ambiente de hospedagem, para o modo aberto de DEV.</param>
/// <param name="permissoesDeSetor">Em quais setores o usuário tem leitura e escrita (ADR-0021).</param>
/// <param name="permissoesDeBiblioteca">Em quais bibliotecas o usuário tem leitura (ADR-0021).</param>
/// <param name="catalogo">Catálogo dos itens extras de projetos externos.</param>
/// <param name="authorizationService">Serviço de autorização do framework, para o nível do Diretório.</param>
/// <param name="slugsReservados">Slugs que as rotas fixas ocupam; setor com um deles sai do menu.</param>
/// <param name="logger">Log de diagnóstico.</param>
public sealed class NavigationViewComponent(
	IServiceProvider serviceProvider,
	ITenantContext tenantContext,
	IConfiguration configuration,
	IWebHostEnvironment environment,
	IPermissoesDeSetor permissoesDeSetor,
	IPermissoesDeBiblioteca permissoesDeBiblioteca,
	CatalogoDeItensDoMenuPrincipal catalogo,
	IAuthorizationService authorizationService,
	ISlugsReservados slugsReservados,
	ILogger<NavigationViewComponent> logger) : ViewComponent
{
	/// <summary>Quantos setores o menu mostra; a tela de ordenação usa o mesmo limite para listar o que o menu pode exibir.</summary>
	internal const int LimiteSetoresNoMenu = 50;

	/// <summary>Renderiza o menu.</summary>
	public async Task<IViewComponentResult> InvokeAsync()
	{
		// Modo aberto de DEV = Development sem SecureGate. No Testing (que também não configura
		// SecureGate) e em qualquer outro ambiente o menu respeita a role de verdade, senão
		// nenhum teste distingue quem vê o quê e Production correria o mesmo risco do
		// ValidacaoSecureGateHostedService (ADR-0020).
		var modoAberto = AcessoAdministrativo.ModoAbertoDeDev(environment, configuration);

		// As árvores vêm de todo setor ativo porque quem só escreve num setor vê os itens restritos
		// dele; a regra de visibilidade decide o que vira menu, e o resto fica em memória até aqui.
		var ativos = await CarregarSetoresAtivosAsync().ConfigureAwait(false);
		var arvores = await CarregarArvoresAsync(ativos).ConfigureAwait(false);
		var visibilidade = await VisibilidadeDosSetoresNoMenu
			.ResolverAsync(permissoesDeSetor, HttpContext.User, ativos, arvores, modoAberto, logger, HttpContext.RequestAborted)
			.ConfigureAwait(false);
		var setores = visibilidade.Setores;

		foreach (var setor in setores.Where(setor => slugsReservados.Contem(setor.Slug)))
		{
			// A montagem do menu tira o setor (o link daria 404); sem este aviso ele some calado.
			logger.LogWarning(
				"O setor {SetorSlug} usa um slug reservado por uma rota do produto e ficou fora do menu; renomeie-o.",
				setor.Slug);
		}

		var (mostrarProcessos, contagemDeProcessos) = await ResolverProcessosAsync(modoAberto).ConfigureAwait(false);

		var request = new NavigationRequest(
			setores,
			HttpContext.Request.Path.Value ?? "/",
			MostrarAdministracao: modoAberto || AcessoAdministrativo.SomenteIntranetAdmin(HttpContext.User),
			MostrarDiretorio: modoAberto
				|| await AcessoAoDiretorio.NivelAsync(authorizationService, HttpContext.User).ConfigureAwait(false) != NivelDeAcessoAoDiretorio.Nenhum,
			MostrarSalas: modoAberto || HttpContext.User.Identity?.IsAuthenticated == true,
			MostrarInventario: modoAberto
				|| AcessoAdministrativo.TemAcesso(HttpContext.User, AcessoAdministrativo.RoleInventarioAdmin)
				|| (await authorizationService.AuthorizeAsync(HttpContext.User, IntranetPermissoes.Inventario.Read).ConfigureAwait(false)).Succeeded,
			Arvores: arvores,
			ItensExtras: await GatesDoMenuPrincipal
				.FiltrarAsync(catalogo.Criar(serviceProvider), HttpContext.User, modoAberto, logger, HttpContext.RequestAborted)
				.ConfigureAwait(false),
			Posicoes: await CarregarPosicoesAsync().ConfigureAwait(false),
			SlugsReservados: slugsReservados,
			Bibliotecas: await CarregarBibliotecasAsync(HttpContext.User, exigirPermissao: !modoAberto).ConfigureAwait(false),
			SetoresComEscrita: visibilidade.ComEscrita,
			SetoresSemLeitura: visibilidade.SemLeitura,
			LinksDoMenu: await CarregarLinksAsync().ConfigureAwait(false),
			MostrarProcessos: mostrarProcessos,
			ContagemDeProcessos: contagemDeProcessos);

		return View(IntranetNavigation.Build(request));
	}

	/// <summary>
	/// O item Processos aparece para quem está logado (ou no modo aberto) e leva o número de etapas abertas dos
	/// setores da pessoa. Qualquer falha ao contar tira só o número, com um aviso no log: o menu está no layout.
	/// </summary>
	private async Task<(bool Mostrar, int Contagem)> ResolverProcessosAsync(bool modoAberto)
	{
		var mostrar = modoAberto || HttpContext.User.Identity?.IsAuthenticated == true;

		if (!mostrar || !tenantContext.IsResolved)
		{
			return (mostrar, 0);
		}

		try
		{
			var quem = await serviceProvider
				.GetRequiredService<QuemAgeDaRequisicao>()
				.MontarAsync(HttpContext.User, HttpContext.RequestAborted)
				.ConfigureAwait(false);

			if (quem is null)
			{
				return (modoAberto, 0);
			}

			var contagem = await serviceProvider
				.GetRequiredService<ContarPendenciasHandler>()
				.HandleAsync(quem, HttpContext.RequestAborted)
				.ConfigureAwait(false);

			return (true, contagem);
		}
#pragma warning disable CA1031 // O menu está no layout: uma falha aqui derrubaria até a própria página de erro.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível contar as pendências de processos do menu; exibindo o item sem número.");
			return (true, 0);
		}
	}

	private async Task<IReadOnlyList<BibliotecaDto>> CarregarBibliotecasAsync(
		System.Security.Claims.ClaimsPrincipal usuario,
		bool exigirPermissao)
	{
		if (!tenantContext.IsResolved)
		{
			return [];
		}

		try
		{
			var resultado = await serviceProvider
				.GetRequiredService<ListarBibliotecasHandler>()
				.HandleAsync(new ListarBibliotecasQuery(SomenteAtivas: true), HttpContext.RequestAborted)
				.ConfigureAwait(false);

			if (resultado.IsFailure)
			{
				return [];
			}

			var ativas = resultado.Value;

			if (!exigirPermissao)
			{
				return ativas;
			}

			var slugsComLeitura = await permissoesDeBiblioteca
				.SlugsComPermissaoAsync(usuario, "read", [.. ativas.Select(b => b.Slug)], HttpContext.RequestAborted)
				.ConfigureAwait(false);

			return [.. ativas.Where(biblioteca => slugsComLeitura.Contains(biblioteca.Slug))];
		}
#pragma warning disable CA1031 // O menu está no layout: uma falha aqui derrubaria até a própria página de erro.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível carregar as bibliotecas do menu; exibindo o menu sem elas.");
			return [];
		}
	}

	private async Task<IReadOnlyList<LinkDoMenuPrincipalDto>> CarregarLinksAsync()
	{
		if (!tenantContext.IsResolved)
		{
			return [];
		}

		try
		{
			var resultado = await serviceProvider
				.GetRequiredService<ListarLinksDoMenuPrincipalHandler>()
				.HandleAsync(HttpContext.RequestAborted)
				.ConfigureAwait(false);

			return resultado.IsFailure ? [] : resultado.Value;
		}
#pragma warning disable CA1031 // O menu está no layout: uma falha aqui derrubaria até a própria página de erro.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível carregar os links do menu; exibindo o menu sem eles.");
			return [];
		}
	}

	private async Task<PosicoesDoMenuDto> CarregarPosicoesAsync()
	{
		// Sem tenant não há banco a consultar: ordem padrão.
		if (!tenantContext.IsResolved)
		{
			return PosicoesDoMenuDto.Vazias;
		}

		try
		{
			return await serviceProvider
				.GetRequiredService<ObterPosicoesDoMenuHandler>()
				.HandleAsync(HttpContext.RequestAborted)
				.ConfigureAwait(false);
		}
#pragma warning disable CA1031 // Mesmo motivo de CarregarSetoresAsync: o menu está no layout.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível carregar as posições do menu; usando a ordem padrão.");
			return PosicoesDoMenuDto.Vazias;
		}
	}

	private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ItemMenuDto>>?> CarregarArvoresAsync(IReadOnlyList<SetorDto> setores)
	{
		// Sem setores (inclusive sem tenant resolvido) não há árvore a consultar.
		if (setores.Count == 0)
		{
			return null;
		}

		try
		{
			return await serviceProvider
				.GetRequiredService<ListarArvoresDosSetoresHandler>()
				.HandleAsync([.. setores.Select(setor => setor.Id)], HttpContext.RequestAborted)
				.ConfigureAwait(false);
		}
#pragma warning disable CA1031 // Mesmo motivo de CarregarSetoresAsync: o menu está no layout.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível carregar a árvore dos setores do menu; exibindo apenas os itens fixos.");
			return null;
		}
	}

	private async Task<IReadOnlyList<SetorDto>> CarregarSetoresAtivosAsync()
	{
		if (!tenantContext.IsResolved)
		{
			// Sem tenant não há banco a consultar. O menu sai só com os itens fixos.
			return [];
		}

		try
		{
			var criteria = new SetorSearchCriteria(
				ApenasAtivos: true,
				Page: new PageRequest(1, LimiteSetoresNoMenu));

			var resultado = await serviceProvider
				.GetRequiredService<SearchSetoresHandler>()
				.HandleAsync(criteria, HttpContext.RequestAborted)
				.ConfigureAwait(false);

			return resultado.IsFailure ? [] : resultado.Value.Items;
		}
#pragma warning disable CA1031 // O menu está no layout: uma falha aqui derrubaria até a própria página de erro.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Não foi possível carregar os setores do menu; exibindo apenas os itens fixos.");
			return [];
		}
	}
}
