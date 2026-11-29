using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Razor;
using Secco.Intranet;
using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Tests.Support;
using Secco.Intranet.Web.Navigation;
using Secco.Intranet.Web.Theming;
using Secco.Intranet.Web.Theming.Contracts;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>
/// Resolução de views por tema e montagem do menu — as duas peças que o contrato de tema
/// (ADR-0004) apoia.
/// </summary>
public class NavegacaoETemaTests
{
	private static SetorDto Setor(string nome, string slug, bool ativo = true) =>
		new(Guid.NewGuid(), nome, slug, Domain.Setores.Setor.IconePadrao, Fixo: false, Ativo: ativo,
			CreatedAt: DateTimeOffset.UtcNow);

	[Fact]
	public void ExpandViewLocations_ComTemaAtivo_ColocaAsViewsDoTemaAntesDasDoCore()
	{
		var expander = new ThemeViewLocationExpander(new ThemeOptions { Nome = "Vertical" });
		var context = new ViewLocationExpanderContext(
			new Microsoft.AspNetCore.Mvc.ActionContext(), "Index", "Mural", areaName: null, pageName: null, isMainPage: true)
		{
			Values = new Dictionary<string, string?>(StringComparer.Ordinal),
		};

		expander.PopulateValues(context);

		var locais = expander.ExpandViewLocations(context, ["/Views/{1}/{0}.cshtml"]).ToList();

		locais.Should().StartWith("/Themes/Vertical/Views/{1}/{0}.cshtml");
		locais.Should().Contain("/Themes/Vertical/Views/Shared/{0}.cshtml");
		locais.Should().EndWith("/Views/{1}/{0}.cshtml", "o que o tema não define precisa cair nas views do core");
	}

	[Fact]
	public void PopulateValues_SempreGravaOTemaNaChaveDeCache()
	{
		var expander = new ThemeViewLocationExpander(new ThemeOptions { Nome = "Horizontal" });
		var context = new ViewLocationExpanderContext(
			new Microsoft.AspNetCore.Mvc.ActionContext(), "Index", "Mural", areaName: null, pageName: null, isMainPage: true)
		{
			Values = new Dictionary<string, string?>(StringComparer.Ordinal),
		};

		expander.PopulateValues(context);

		context.Values.Values.Should().Contain("Horizontal", "trocar o tema precisa invalidar o cache de views");
	}

	[Fact]
	public void Build_SemAcessoAoDiretorio_SoTemOMural()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: false));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Should().ContainSingle()
			.Which.Texto.Should().Be("Mural", "o Mural é o único item fixo do menu");
	}

	[Fact]
	public void Build_NaRaiz_MarcaOMuralComoAtivo()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: false));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Single(item => item.Ativo).Texto.Should().Be("Mural");
	}

	[Fact]
	public void Build_ComMostrarInventario_IncluiItemDeMenu()
	{
		var request = new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: true);

		var menu = IntranetNavigation.Build(request);

		menu.Grupos.SelectMany(g => g.Itens).Should().Contain(item => item.Texto == "Inventário");
	}

	[Fact]
	public void Build_SemMostrarInventario_NaoIncluiItemDeMenu()
	{
		var request = new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: false);

		var menu = IntranetNavigation.Build(request);

		menu.Grupos.SelectMany(g => g.Itens).Should().NotContain(item => item.Texto == "Inventário");
	}

	[Theory]
	[InlineData("financeiro")]
	[InlineData("recursos-humanos")]
	[InlineData("")]
	public void SetorHue_ParaOMesmoSlug_DevolveSempreOMesmoMatiz(string slug) =>
		SetorHue.From(slug).Should().Be(SetorHue.From(slug), "a cor de um setor não pode mudar a cada reinício");

	[Fact]
	public void SetorHue_Classe_EAClasseDoMatiz() =>
		SetorHue.Classe("financeiro").Should().Be($"sc-hue-{SetorHue.From("financeiro")}");

	// A cor do setor sai por classe porque a CSP não aceita atributo style: um matiz sem a classe no
	// CSS compilado deixaria o setor sem cor, sem nenhum erro visível.
	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public void CssDoTema_DefineUmaClassePorMatizDoSetorHue(string tema)
	{
		var raiz = new DirectoryInfo(AppContext.BaseDirectory);

		while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "Secco.Intranet.slnx")))
		{
			raiz = raiz.Parent;
		}

		raiz.Should().NotBeNull("o teste lê o CSS compilado do tema a partir da raiz do repositório");

		var css = File.ReadAllText(Path.Combine(
			raiz!.FullName, "src", $"Secco.Intranet.Themes.{tema}", "wwwroot", "css", "theme.css"));

		foreach (var matiz in SetorHue.Matizes)
		{
			css.Should().MatchRegex($@"\.sc-hue-{matiz}\{{--sc-setor-hue:\s*{matiz}\}}");
		}
	}

	// A barra do resultado da votação tem a largura por classe (CSP): uma largura inválida no CSS
	// compilado ("40 %") é descartada pelo navegador e a barra ocupa a linha inteira.
	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public void CssDoTema_BarraDaVotacao_TemLarguraValidaEmCadaPasso(string tema)
	{
		var raiz = new DirectoryInfo(AppContext.BaseDirectory);

		while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "Secco.Intranet.slnx")))
		{
			raiz = raiz.Parent;
		}

		raiz.Should().NotBeNull("o teste lê o CSS compilado do tema a partir da raiz do repositório");

		var css = File.ReadAllText(Path.Combine(
			raiz!.FullName, "src", $"Secco.Intranet.Themes.{tema}", "wwwroot", "css", "theme.css"));

		for (var passo = 0; passo <= 100; passo += 10)
		{
			css.Should().MatchRegex($@"\.sc-votacao__barra--{passo}\{{width:\s*{passo}%\}}");
		}
	}

	[Theory]
	[InlineData(0, 0, "sc-votacao__barra--0")]
	[InlineData(0, 5, "sc-votacao__barra--0")]
	[InlineData(2, 5, "sc-votacao__barra--40")]
	[InlineData(5, 5, "sc-votacao__barra--100")]
	public void ResultadoDaVotacao_ClasseDaBarra_ProporcaoDosParticipantes(int votos, int participantes, string classe)
	{
		var resultado = new Secco.Intranet.Application.Votacoes.ResultadoDaVotacaoDto(
			Guid.NewGuid(), "Pergunta", "rh", false, false, null, false, participantes, []);

		new Secco.Intranet.Web.Models.Votacoes.ResultadoDaVotacaoViewModel(resultado).ClasseDaBarra(votos).Should().Be(classe);
	}

	[Fact]
	public void Build_ComAdministracao_OfereceSetoresEAcesso()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/acesso/perfil", MostrarAdministracao: true, MostrarDiretorio: false, MostrarInventario: false));

		var itens = menu.Grupos.SelectMany(grupo => grupo.Itens).ToList();

		itens.Should().Contain(item => item.Texto == "Setores");
		itens.Single(item => item.Texto == "Acesso").Ativo.Should().BeTrue("/acesso/perfil está sob /acesso");
	}

	[Fact]
	public void Build_ComMostrarAdministracao_TemOItemMenuDepoisDeAcesso()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/menu", MostrarAdministracao: true, MostrarDiretorio: false, MostrarInventario: false));

		var administracao = menu.Grupos.Single(grupo => grupo.Titulo == "Administração").Itens;

		administracao.Select(item => item.Texto).Should().Equal("Setores", "Bibliotecas", "Acesso", "Menu");
		administracao[3].Url.Should().Be("/menu");
		administracao[3].Icone.Should().Be("bi-list-ol");
		administracao[3].Ativo.Should().BeTrue();
	}

	[Fact]
	public void Build_ComAcessoAoDiretorio_OfereceODiretorio()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/diretorio/organograma", MostrarAdministracao: false, MostrarDiretorio: true, MostrarInventario: false));

		menu.Grupos.SelectMany(grupo => grupo.Itens)
			.Should().Contain(item => item.Texto == "Diretório" && item.Ativo);
	}

	[Fact]
	public void Salas_ComMostrarSalas_VemDepoisDoDiretorio()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: true, MostrarInventario: false, MostrarSalas: true));

		var principais = menu.Grupos[0].Itens.Select(item => item.Texto).ToList();

		principais.Should().Equal("Mural", "Diretório", "Salas");
		menu.Grupos[0].Itens[2].Icone.Should().Be("bi-door-open");
		menu.Grupos[0].Itens[2].Url.Should().Be("/salas");
	}

	[Fact]
	public void Salas_SemMostrarSalas_NaoAparece()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: true, MostrarInventario: false));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Should().NotContain(item => item.Texto == "Salas");
	}

	[Fact]
	public void Salas_CaminhoDeGestao_ItemAtivo()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/salas/gerenciar/nova", MostrarAdministracao: true, MostrarDiretorio: false, MostrarInventario: false, MostrarSalas: true));

		menu.Grupos.SelectMany(grupo => grupo.Itens)
			.Should().Contain(item => item.Texto == "Salas" && item.Ativo);
	}

	[Fact]
	public void Processos_DepoisDeSalas_ComContagem()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/processos/casos/x", MostrarAdministracao: false, MostrarDiretorio: true, MostrarInventario: false,
				MostrarSalas: true, MostrarProcessos: true, ContagemDeProcessos: 3));

		var principais = menu.Grupos[0].Itens;

		principais.Select(item => item.Texto).Should().Equal("Mural", "Diretório", "Salas", "Processos");
		principais[3].Icone.Should().Be("bi-diagram-2");
		principais[3].Url.Should().Be("/processos");
		principais[3].Contagem.Should().Be(3);
		principais[3].Ativo.Should().BeTrue();
	}

	[Fact]
	public void Processos_ContagemZero_SemNumero()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: false,
				MostrarProcessos: true, ContagemDeProcessos: 0));

		menu.Grupos[0].Itens.Should().ContainSingle(item => item.Texto == "Processos").Which.Contagem.Should().BeNull();
	}

	[Fact]
	public void Processos_SemMostrarProcessos_NaoAparece()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: true, MostrarInventario: false, ContagemDeProcessos: 5));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Should().NotContain(item => item.Texto == "Processos");
	}

	private static ItemMenuDto No(
		Guid? pai, string nome, string slug, TipoDeItemMenu tipo, int ordem = 0, string? rota = null,
		NivelDeAcessoItemMenu nivel = NivelDeAcessoItemMenu.Leitura) =>
		new(Guid.NewGuid(), pai, nome, slug, tipo, rota, null, ordem, Ativo: true, NivelDeAcesso: nivel);

	private const NivelDeAcessoItemMenu Restrito = NivelDeAcessoItemMenu.Escrita;

	private static NavigationModel Menu(
		SetorDto setor, Dictionary<Guid, IReadOnlyList<ItemMenuDto>> arvores,
		IReadOnlySet<Guid>? comEscrita = null, IReadOnlySet<Guid>? semLeitura = null) =>
		IntranetNavigation.Build(new NavigationRequest(
			[setor], "/", false, false, false, arvores, SetoresComEscrita: comEscrita, SetoresSemLeitura: semLeitura));

	[Fact]
	public void Build_ItemRestrito_SemEscrita_FicaDeFora()
	{
		var (setor, arvores) = Financeiro(raiz =>
		[
			No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
			No(raiz.Id, "Painel", "painel", TipoDeItemMenu.Personalizado, rota: "/painel", nivel: Restrito),
		]);

		var item = SetorNoMenu(Menu(setor, arvores, comEscrita: new HashSet<Guid>()));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	[Fact]
	public void Build_SetoresComEscritaNulo_EscondeORestrito()
	{
		var (setor, arvores) = Financeiro(raiz =>
		[
			No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
			No(raiz.Id, "Documentos", "documentos", TipoDeItemMenu.Documentos, nivel: Restrito),
		]);

		var item = SetorNoMenu(Menu(setor, arvores));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	[Fact]
	public void Build_ItemRestrito_ComEscrita_Aparece()
	{
		var (setor, arvores) = Financeiro(raiz =>
			[No(raiz.Id, "Painel", "painel", TipoDeItemMenu.Personalizado, rota: "/painel", nivel: Restrito)]);

		var item = SetorNoMenu(Menu(setor, arvores, comEscrita: new HashSet<Guid> { setor.Id }));

		item.Filhos!.Single().Url.Should().Be("/painel");
	}

	[Fact]
	public void Build_EscritaEmOutroSetor_NaoLiberaORestrito()
	{
		var (setor, arvores) = Financeiro(raiz =>
		[
			No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
			No(raiz.Id, "Painel", "painel", TipoDeItemMenu.Personalizado, rota: "/painel", nivel: Restrito),
		]);

		var item = SetorNoMenu(Menu(setor, arvores, comEscrita: new HashSet<Guid> { Guid.NewGuid() }));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	[Fact]
	public void Build_ItemRestrito_EscondeTambemOsFilhos()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var grupo = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado, nivel: Restrito);
			return
			[
				No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
				grupo,
				No(grupo.Id, "Documentos", "documentos", TipoDeItemMenu.Documentos),
			];
		});

		var item = SetorNoMenu(Menu(setor, arvores));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	[Fact]
	public void Build_GrupoComTodosOsFilhosRestritos_Some()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var grupo = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado);
			return
			[
				No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
				grupo,
				No(grupo.Id, "Inscritos", "inscritos", TipoDeItemMenu.Personalizado, rota: "/inscritos", nivel: Restrito),
			];
		});

		var item = SetorNoMenu(Menu(setor, arvores));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	[Fact]
	public void Build_SetorComTodosOsItensRestritos_SaiDoMenuDeQuemSoLe()
	{
		var (setor, arvores) = Financeiro(raiz =>
			[No(raiz.Id, "Painel", "painel", TipoDeItemMenu.Personalizado, rota: "/painel", nivel: Restrito)]);

		var menu = Menu(setor, arvores);

		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Should().BeEmpty();
	}

	[Fact]
	public void Build_SoComEscrita_MostraORestritoDentroDoGrupo_ESemOsItensDeLeitura()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var grupo = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado);
			return
			[
				No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos),
				grupo,
				No(grupo.Id, "Inscritos", "inscritos", TipoDeItemMenu.Personalizado, rota: "/inscritos", nivel: Restrito),
			];
		});

		var item = SetorNoMenu(Menu(
			setor, arvores, comEscrita: new HashSet<Guid> { setor.Id }, semLeitura: new HashSet<Guid> { setor.Id }));

		var relatorios = item.Filhos!.Should().ContainSingle().Subject;
		relatorios.Texto.Should().Be("Relatórios");
		relatorios.Filhos!.Single().Url.Should().Be("/inscritos");
	}

	[Fact]
	public void Build_SoComEscrita_ItemDeLeituraComRotaViraSoAgrupador()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var grupo = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado, rota: "/relatorios");
			return [grupo, No(grupo.Id, "Inscritos", "inscritos", TipoDeItemMenu.Personalizado, rota: "/inscritos", nivel: Restrito)];
		});

		var item = SetorNoMenu(Menu(
			setor, arvores, comEscrita: new HashSet<Guid> { setor.Id }, semLeitura: new HashSet<Guid> { setor.Id }));

		item.Filhos!.Single().Url.Should().BeNull("quem não lê o setor não recebe o link do item de leitura");
	}

	private static (SetorDto Setor, Dictionary<Guid, IReadOnlyList<ItemMenuDto>> Arvores) Financeiro(params Func<ItemMenuDto, ItemMenuDto[]>[] filhosDaRaiz)
	{
		var setor = Setor("Financeiro", "financeiro");
		var raiz = No(null, "Financeiro", "financeiro", TipoDeItemMenu.Setor);
		var itens = new List<ItemMenuDto> { raiz };

		foreach (var filhos in filhosDaRaiz)
		{
			itens.AddRange(filhos(raiz));
		}

		return (setor, new Dictionary<Guid, IReadOnlyList<ItemMenuDto>> { [setor.Id] = itens });
	}

	private static NavigationItemModel SetorNoMenu(NavigationModel menu) =>
		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Single();

	[Fact]
	public void Build_SetorViraAgrupadorSemUrl_ComOsFilhosEmOrdem()
	{
		var (setor, arvores) = Financeiro(raiz =>
		[
			No(raiz.Id, "Documentos", "documentos", TipoDeItemMenu.Documentos, ordem: 1),
			No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos, ordem: 0),
		]);

		var item = SetorNoMenu(IntranetNavigation.Build(new NavigationRequest([setor], "/", false, false, false, arvores)));

		item.Url.Should().BeNull("o setor só agrupa");
		item.SetorSlug.Should().Be("financeiro");
		item.Filhos!.Select(filho => filho.Url).Should().Equal("/financeiro/avisos", "/financeiro/documentos");
	}

	[Fact]
	public void Build_AtivoMarcaOCaminhoInteiro()
	{
		ItemMenuDto relatorios = null!;
		var (setor, arvores) = Financeiro(raiz =>
		{
			relatorios = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado);
			return [relatorios, No(relatorios.Id, "Documentos", "documentos", TipoDeItemMenu.Documentos)];
		});

		var item = SetorNoMenu(IntranetNavigation.Build(
			new NavigationRequest([setor], "/financeiro/relatorios/documentos", false, false, false, arvores)));

		item.Ativo.Should().BeTrue();
		item.Filhos!.Single().Ativo.Should().BeTrue();
		item.Filhos!.Single().Filhos!.Single().Ativo.Should().BeTrue();
	}

	[Fact]
	public void Build_PersonalizadoComRota_ApontaParaARota()
	{
		var (setor, arvores) = Financeiro(raiz => [No(raiz.Id, "Painel BI", "painel-bi", TipoDeItemMenu.Personalizado, rota: "https://bi.exemplo/x")]);

		var item = SetorNoMenu(IntranetNavigation.Build(new NavigationRequest([setor], "/", false, false, false, arvores)));

		item.Filhos!.Single().Url.Should().Be("https://bi.exemplo/x");
	}

	[Fact]
	public void Build_CadeiaDeAgrupadoresVazios_SomeJuntoComOSetor()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var relatorios = No(raiz.Id, "Relatórios", "relatorios", TipoDeItemMenu.Personalizado);
			return [relatorios, No(relatorios.Id, "Mensais", "mensais", TipoDeItemMenu.Personalizado)];
		});

		var menu = IntranetNavigation.Build(new NavigationRequest([setor], "/", false, false, false, arvores));

		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Should().BeEmpty();
	}

	[Fact]
	public void Build_FilhoCujoPaiNaoVeio_FicaDeFora()
	{
		// O handler já tira inativos; um filho ativo de pai inativo chega órfão e não pode subir de nível.
		var (setor, arvores) = Financeiro(raiz =>
			[No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos), No(Guid.NewGuid(), "Órfão", "orfao", TipoDeItemMenu.Documentos)]);

		var item = SetorNoMenu(IntranetNavigation.Build(new NavigationRequest([setor], "/", false, false, false, arvores)));

		item.Filhos!.Select(filho => filho.Texto).Should().Equal("Avisos");
	}

	private static ItemMenuDto Links(Guid raizId) =>
		No(raizId, "Links", "links", TipoDeItemMenu.Links);

	private static ItemMenuDto Link(Guid paiId, string nome, string rota, bool novaAba = false) =>
		No(paiId, nome, nome.ToLowerInvariant(), TipoDeItemMenu.Personalizado, rota: rota) with { NovaAba = novaAba };

	private static NavigationItemModel NoLinks(NavigationModel menu) =>
		SetorNoMenu(menu).Filhos!.Single(filho => filho.Texto == "Links");

	[Fact]
	public void Processos_ApareceNoMenuDoSetor_ComARotaDosModelos()
	{
		var (setor, arvores) = Financeiro(raiz => [No(raiz.Id, "Processos", "processos", TipoDeItemMenu.Processos)]);

		var processos = SetorNoMenu(Menu(setor, arvores)).Filhos!.Single(filho => filho.Texto == "Processos");

		processos.Url.Should().Be("/financeiro/processos");
	}

	[Fact]
	public void Processos_ComSlugTrocadoPeloAdmin_SegueNaRotaFixa()
	{
		var (setor, arvores) = Financeiro(raiz => [No(raiz.Id, "Fluxos", "fluxos", TipoDeItemMenu.Processos)]);

		var processos = SetorNoMenu(Menu(setor, arvores)).Filhos!.Single(filho => filho.Texto == "Fluxos");

		processos.Url.Should().Be("/financeiro/processos", "as telas dos modelos moram em /{setor}/processos");
	}

	[Fact]
	public void Links_ComLinkEGrupo_LeitorVeGruposELinks_SemGerenciar()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var links = Links(raiz.Id);
			var grupo = No(links.Id, "Sistemas", "sistemas", TipoDeItemMenu.Personalizado);
			return
			[
				links,
				grupo,
				Link(grupo.Id, "ERP", "https://exemplo.test/erp"),
				Link(links.Id, "Portal", "https://exemplo.test/portal"),
			];
		});

		var noLinks = NoLinks(Menu(setor, arvores));

		noLinks.Url.Should().BeNull("o nó Links só abre o submenu");
		noLinks.Filhos!.Select(filho => filho.Texto).Should().Equal("Sistemas", "Portal");
		noLinks.Filhos!.First().Filhos!.Single().Url.Should().Be("https://exemplo.test/erp");
	}

	[Fact]
	public void Links_Escritor_UltimoFilhoEGerenciarLinks()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var links = Links(raiz.Id);
			return [links, Link(links.Id, "Portal", "https://exemplo.test/portal")];
		});

		var noLinks = NoLinks(Menu(setor, arvores, comEscrita: new HashSet<Guid> { setor.Id }));

		var ultimo = noLinks.Filhos!.Last();
		ultimo.Texto.Should().Be("Gerenciar links");
		ultimo.Url.Should().Be("/financeiro/links");
		ultimo.NovaAba.Should().BeFalse();
		noLinks.Filhos!.Select(filho => filho.Texto).Should().Equal("Portal", "Gerenciar links");
	}

	[Fact]
	public void Links_Escritor_NaTelaDeGestao_MarcaGerenciarELinksEOSetorComoAtivos()
	{
		var (setor, arvores) = Financeiro(raiz => [Links(raiz.Id)]);

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[setor], "/financeiro/links", false, false, false, arvores, SetoresComEscrita: new HashSet<Guid> { setor.Id }));

		var item = SetorNoMenu(menu);
		item.Ativo.Should().BeTrue();
		item.Filhos!.Single().Ativo.Should().BeTrue();
		item.Filhos!.Single().Filhos!.Single().Ativo.Should().BeTrue();
	}

	[Fact]
	public void Links_Vazio_LeitorNaoVeONo_EscritorVeSoGerenciar()
	{
		var (setor, arvores) = Financeiro(raiz => [Links(raiz.Id)]);

		Menu(setor, arvores).Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Should().BeEmpty();

		var noLinks = NoLinks(Menu(setor, arvores, comEscrita: new HashSet<Guid> { setor.Id }));
		noLinks.Filhos!.Select(filho => filho.Texto).Should().Equal("Gerenciar links");
	}

	[Fact]
	public void Links_GrupoVazio_NaoApareceParaLeitor()
	{
		var (setor, arvores) = Financeiro(raiz =>
		{
			var links = Links(raiz.Id);
			return
			[
				links,
				No(links.Id, "Sistemas", "sistemas", TipoDeItemMenu.Personalizado),
				Link(links.Id, "Portal", "https://exemplo.test/portal"),
			];
		});

		NoLinks(Menu(setor, arvores)).Filhos!.Select(filho => filho.Texto).Should().Equal("Portal");
	}

	[Fact]
	public void Links_NoDesativado_NinguemVe()
	{
		// O handler já tira inativos: o nó some e os filhos chegam órfãos.
		var links = Links(Guid.NewGuid());
		var (setor, arvores) = Financeiro(raiz =>
			[Link(links.Id, "Portal", "https://exemplo.test/portal"), No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos)]);

		foreach (var comEscrita in new IReadOnlySet<Guid>?[] { null, new HashSet<Guid> { setor.Id } })
		{
			var textos = SetorNoMenu(Menu(setor, arvores, comEscrita)).Filhos!.Select(filho => filho.Texto);

			textos.Should().Equal("Avisos");
		}
	}

	[Fact]
	public void Personalizado_ComNovaAba_ItemTemNovaAba()
	{
		var (setor, arvores) = Financeiro(raiz => [Link(raiz.Id, "Portal", "https://exemplo.test/portal", novaAba: true)]);

		SetorNoMenu(Menu(setor, arvores)).Filhos!.Single().NovaAba.Should().BeTrue();
	}

	[Fact]
	public void Personalizado_SemNovaAba_ItemNaoTemNovaAba()
	{
		var (setor, arvores) = Financeiro(raiz => [Link(raiz.Id, "Portal", "https://exemplo.test/portal")]);

		SetorNoMenu(Menu(setor, arvores)).Filhos!.Single().NovaAba.Should().BeFalse();
	}

	[Fact]
	public void Build_SetorSemArvore_NaoAparece()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([Setor("Financeiro", "financeiro")], "/", false, false, false));

		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Should().BeEmpty();
	}

	[Fact]
	public void Build_Inventario_FicaNoGrupoAdministracao()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/inventario", MostrarAdministracao: true, MostrarDiretorio: false, MostrarInventario: true));

		menu.Grupos.Single(grupo => grupo.Titulo is null).Itens.Should().NotContain(item => item.Texto == "Inventário");
		menu.Grupos.Single(grupo => grupo.Titulo == "Administração").Itens.Select(item => item.Texto)
			.Should().Equal("Setores", "Bibliotecas", "Acesso", "Menu", "Inventário");
	}

	[Fact]
	public void Build_SoComInventario_MostraAdministracaoSoComEle()
	{
		// inventario-admin sem intranet-admin: vê o Inventário, mas não Setores nem Acesso.
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: true));

		menu.Grupos.Single(grupo => grupo.Titulo == "Administração").Itens
			.Should().ContainSingle().Which.Texto.Should().Be("Inventário");
	}

	[Fact]
	public void Build_SemAdministracaoNemInventario_NaoMostraOGrupo()
	{
		var menu = IntranetNavigation.Build(
			new NavigationRequest([], "/", MostrarAdministracao: false, MostrarDiretorio: false, MostrarInventario: false));

		menu.Grupos.Should().NotContain(grupo => grupo.Titulo == "Administração");
	}

	[Fact]
	public void Build_SetorComSlugReservado_NaoApareceNoMenu()
	{
		// Criado antes de a rota existir: a rota fixa vence e o link daria 404.
		var setor = Setor("Documentos", "documentos");
		var raiz = No(null, "Documentos", "documentos", TipoDeItemMenu.Setor);
		var arvores = new Dictionary<Guid, IReadOnlyList<ItemMenuDto>>
		{
			[setor.Id] = [raiz, No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos)],
		};

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[setor], "/", false, false, false, arvores, SlugsReservados: new SlugsReservadosFalsos("documentos")));

		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Should().BeEmpty();
	}

	private static ItemExtraDoMenu Extra(string chave, string rotulo, int ordem = 0, string? url = null) =>
		new(chave, rotulo, "bi-star", url ?? $"/{chave}", ordem);

	private static PosicoesDoMenuDto Posicoes(
		IReadOnlyDictionary<string, int>? principal = null, IReadOnlyDictionary<string, int>? setores = null) =>
		new(principal ?? new Dictionary<string, int>(), setores ?? new Dictionary<string, int>());

	private static IReadOnlyList<string> Principal(NavigationModel menu) =>
		menu.Grupos.Single(grupo => grupo.Titulo is null).Itens.Select(item => item.Texto).ToList();

	private static (SetorDto Setor, Dictionary<Guid, IReadOnlyList<ItemMenuDto>> Arvores) SetorComArvore(string nome, string slug)
	{
		var setor = Setor(nome, slug);
		var raiz = No(null, nome, slug, TipoDeItemMenu.Setor);

		return (setor, new Dictionary<Guid, IReadOnlyList<ItemMenuDto>>
		{
			[setor.Id] = [raiz, No(raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos)],
		});
	}

	[Fact]
	public void Build_ComItemExtra_EntraDepoisDosFixos()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, MostrarDiretorio: true, false, ItensExtras: [Extra("institucional", "Institucional")]));

		Principal(menu).Should().Equal("Mural", "Diretório", "Institucional");
	}

	[Fact]
	public void Build_ExtrasPorOrdem_EDepoisPorRotulo()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, false, false,
			ItensExtras: [Extra("b", "Beta", 1), Extra("a", "Alfa", 1), Extra("z", "Zeta", 0)]));

		Principal(menu).Should().Equal("Mural", "Zeta", "Alfa", "Beta");
	}

	[Fact]
	public void Build_ComPosicoes_ReordenaOPrincipalInclusiveOsFixos()
	{
		var posicoes = Posicoes(new Dictionary<string, int> { ["institucional"] = 0, ["mural"] = 1, ["diretorio"] = 2 });

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, MostrarDiretorio: true, false,
			ItensExtras: [Extra("institucional", "Institucional")], Posicoes: posicoes));

		Principal(menu).Should().Equal("Institucional", "Mural", "Diretório");
	}

	[Fact]
	public void Build_ComPosicoesDeSetores_ReordenaASecaoSetores()
	{
		var (setorA, arvoresA) = SetorComArvore("A", "setor-a");
		var (setorB, arvoresB) = SetorComArvore("B", "setor-b");
		var arvores = arvoresA.Concat(arvoresB).ToDictionary(par => par.Key, par => par.Value);
		var posicoes = Posicoes(setores: new Dictionary<string, int> { [setorB.Id.ToString("D")] = 0 });

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[setorA, setorB], "/", false, false, false, arvores, Posicoes: posicoes));

		menu.Grupos.Single(grupo => grupo.Titulo == "Setores").Itens.Select(item => item.Texto).Should().Equal("B", "A");
	}

	[Fact]
	public void Build_ItemExtraNaRotaDele_FicaAtivo()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/institucional/historia", false, false, false, ItensExtras: [Extra("institucional", "Institucional")]));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Where(item => item.Ativo)
			.Should().ContainSingle().Which.Texto.Should().Be("Institucional");
	}

	[Fact]
	public void Build_ItemExtraComQueryEBarraFinal_FicaAtivoPeloCaminho()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/institucional", false, false, false,
			ItensExtras: [Extra("institucional", "Institucional", url: "/institucional/?aba=1")]));

		menu.Grupos.SelectMany(grupo => grupo.Itens).Single(item => item.Texto == "Institucional").Ativo.Should().BeTrue();
	}

	[Fact]
	public void Build_PosicaoDoDiretorio_SemAcessoAoDiretorio_NaoFazODiretorioAparecer()
	{
		var posicoes = Posicoes(new Dictionary<string, int> { ["diretorio"] = 0 });

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, MostrarDiretorio: false, false, Posicoes: posicoes));

		Principal(menu).Should().Equal("Mural");
	}

	[Fact]
	public void PrincipalNaOrdemPadrao_DevolveMuralDiretorioEExtras()
	{
		var entradas = IntranetNavigation.PrincipalNaOrdemPadrao(true, [Extra("x", "X")]);

		entradas.Select(e => e.Chave).Should().Equal("mural", "diretorio", "x");
	}

	private static BibliotecaDto Biblioteca(string nome, string slug) =>
		new(Guid.NewGuid(), nome, slug, "bi-journal-text", true, DateTimeOffset.UnixEpoch);

	[Fact]
	public void Bibliotecas_entram_depois_do_diretorio_e_antes_dos_extras()
	{
		var entradas = IntranetNavigation.PrincipalNaOrdemPadrao(
			true, [Extra("x", "X")], [Biblioteca("Zeta", "zeta"), Biblioteca("alfa", "alfa")]);

		entradas.Select(e => e.Chave).Should().Equal("mural", "diretorio", "biblioteca-alfa", "biblioteca-zeta", "x");
		entradas.Single(e => e.Chave == "biblioteca-alfa").Url.Should().Be("/bibliotecas/alfa");
	}

	[Fact]
	public void Build_biblioteca_fica_ativa_so_no_proprio_caminho()
	{
		var bibliotecas = new[] { Biblioteca("TI", "ti"), Biblioteca("TIC", "tic") };

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/bibliotecas/tic/documentos", false, false, false, Bibliotecas: bibliotecas));
		var itens = menu.Grupos.SelectMany(grupo => grupo.Itens).ToList();

		itens.Single(item => item.Texto == "TIC").Ativo.Should().BeTrue();
		itens.Single(item => item.Texto == "TI").Ativo.Should().BeFalse();
	}

	private static LinkDoMenuPrincipalDto LinkDoMenu(string rotulo, string url, bool novaAba = true, Guid? id = null)
	{
		var linkId = id ?? Guid.NewGuid();

		return new LinkDoMenuPrincipalDto(linkId, LinkDoMenuPrincipal.PrefixoDaChave + linkId.ToString("D"), rotulo, url, "bi-link-45deg", novaAba);
	}

	private static IReadOnlyList<NavigationItemModel> ItensPrincipais(NavigationModel menu) =>
		menu.Grupos.Single(grupo => grupo.Titulo is null).Itens;

	[Fact]
	public void Build_LinkDoMenu_EntraDepoisDosExtrasComNovaAba()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, false, false,
			ItensExtras: [Extra("institucional", "Institucional")],
			LinksDoMenu: [LinkDoMenu("Abrir um chamado", "https://suporte.exemplo.com.br")]));

		var itens = ItensPrincipais(menu);

		itens.Select(item => item.Texto).Should().Equal("Mural", "Institucional", "Abrir um chamado");
		itens[^1].NovaAba.Should().BeTrue();
		itens[^1].Url.Should().Be("https://suporte.exemplo.com.br");
	}

	[Fact]
	public void Build_LinksDoMenu_OrdenadosPorRotulo()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, false, false,
			LinksDoMenu: [LinkDoMenu("zeta", "/z"), LinkDoMenu("Beta", "/b"), LinkDoMenu("alfa", "/a")]));

		Principal(menu).Should().Equal("Mural", "alfa", "Beta", "zeta");
	}

	[Fact]
	public void Build_PosicaoSalvaDoLink_LevaParaEntreMuralEDiretorio()
	{
		var link = LinkDoMenu("Abrir um chamado", "https://suporte.exemplo.com.br");
		var posicoes = Posicoes(new Dictionary<string, int> { ["mural"] = 0, [link.Chave] = 1, ["diretorio"] = 2 });

		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, MostrarDiretorio: true, false, Posicoes: posicoes, LinksDoMenu: [link]));

		Principal(menu).Should().Equal("Mural", "Abrir um chamado", "Diretório");
	}

	[Fact]
	public void Build_LinkExterno_NuncaAtivo()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, false, false, LinksDoMenu: [LinkDoMenu("Abrir um chamado", "https://suporte.exemplo.com.br")]));

		ItensPrincipais(menu).Single(item => item.Texto == "Abrir um chamado").Ativo.Should().BeFalse();
	}

	[Fact]
	public void Build_LinkLocal_AtivoPeloPrefixo()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/diretorio/organograma", false, false, false,
			LinksDoMenu: [LinkDoMenu("Organograma", "/diretorio/organograma", novaAba: false)]));

		ItensPrincipais(menu).Single(item => item.Texto == "Organograma").Ativo.Should().BeTrue();
	}

	[Fact]
	public void Build_ItensFixos_NovaAbaFalso()
	{
		var menu = IntranetNavigation.Build(new NavigationRequest(
			[], "/", false, MostrarDiretorio: true, false,
			ItensExtras: [Extra("institucional", "Institucional")], Bibliotecas: [Biblioteca("TI", "ti")]));

		ItensPrincipais(menu).Should().OnlyContain(item => !item.NovaAba);
	}
}
