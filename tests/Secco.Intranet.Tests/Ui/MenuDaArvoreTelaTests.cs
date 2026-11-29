using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Salas;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Tests.Integration;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Secco.Intranet.Tests.Ui;

/// <summary>
/// Teste de tela num navegador de verdade. Opt-in: precisa de <c>SECCO_UI_TESTS=1</c> e do Chromium
/// do Playwright instalado (<c>playwright.ps1 install chromium</c>, na pasta de saída dos testes) —
/// sem isso fica ignorado, como a fumaça contra o SecureGate.
/// </summary>
public sealed class UiTheoryAttribute : TheoryAttribute
{
	/// <summary>Variável que liga os testes de tela.</summary>
	public const string Variavel = "SECCO_UI_TESTS";

	/// <summary>Se os testes de tela estão ligados neste processo.</summary>
	public static bool Ligados => Environment.GetEnvironmentVariable(Variavel) == "1";

	/// <summary>Ignora o teste quando a variável não está ligada.</summary>
	public UiTheoryAttribute()
	{
		if (!Ligados)
		{
			Skip = $"Teste de tela: defina {Variavel}=1 e instale o Chromium do Playwright (ver docs/temas.md).";
		}
	}
}

/// <summary>
/// Sobe a aplicação de verdade (Kestrel), uma vez por tema, com um setor que tem um nível a mais
/// (Relatórios → Vendas), duas salas com uma reserva fictícia e um Chromium headless.
/// </summary>
public sealed class TelaFixture : IAsyncLifetime
{
	private readonly IntranetWebFactory _fabrica = new();
	private readonly Dictionary<string, WebApplicationFactory<Program>> _apps = [];
	private IPlaywright? _playwright;

	/// <summary>Navegador compartilhado pelos testes.</summary>
	public IBrowser Navegador { get; private set; } = null!;

	/// <summary>Endereço da aplicação por tema.</summary>
	public Dictionary<string, string> Enderecos { get; } = [];

	/// <summary>Slug do setor do cenário.</summary>
	public string Slug { get; } = $"ui-{Guid.NewGuid():N}"[..12];

	/// <summary>Sufixo dos nomes das pessoas do organograma do cenário.</summary>
	public string SufixoDoOrganograma => Slug[3..];

	/// <summary>Nome do setor do cenário.</summary>
	public string NomeDoSetor => $"Setor {Slug}";

	/// <summary>Id do setor do cenário.</summary>
	public Guid SetorId { get; private set; }

	/// <summary>Nome da primeira sala do cenário.</summary>
	public string NomeDaSalaA => $"Sala A {Slug}";

	/// <summary>Nome da segunda sala do cenário.</summary>
	public string NomeDaSalaB => $"Sala B {Slug}";

	/// <summary>Id da primeira sala do cenário.</summary>
	public Guid SalaAId { get; private set; }

	/// <summary>Id da segunda sala do cenário.</summary>
	public Guid SalaBId { get; private set; }

	/// <summary>Título da reserva fictícia do cenário (na sala A).</summary>
	public string TituloDaReservaFicticia => $"Planejamento {Slug}";

	/// <summary>Dia (futuro) da reserva fictícia, só deste cenário.</summary>
	public DateOnly DiaDaReservaFicticia { get; private set; }

	/// <summary>Usuário de teste que navega pelas telas de salas (o claim de usuário é obrigatório nelas).</summary>
	public Guid UsuarioDeSalas { get; } = Guid.NewGuid();

	/// <summary>
	/// Perfil de teste do visitante. Fora de Development o menu só mostra o setor a quem tem a
	/// permissão de leitura dele (o modo aberto vale só em Development, ADR-0020).
	/// </summary>
	private const string PerfilDoVisitante = "ui-leitor";

	/// <summary>Perfil de teste de quem lê e escreve nos dois setores de processos.</summary>
	private const string PerfilDeProcessos = "ui-processos";

	private readonly System.Collections.Concurrent.ConcurrentDictionary<IPage, List<string>> _errosDeScript = new();
	private readonly System.Collections.Concurrent.ConcurrentDictionary<IPage, List<string>> _violacoesDeCsp = new();

	/// <summary>Mensagens de console sobre a CSP de uma página aberta por <see cref="AbrirSalasAsync"/>.</summary>
	public IReadOnlyList<string> ViolacoesDeCsp(IPage pagina) => _violacoesDeCsp.GetValueOrDefault(pagina) ?? [];

	/// <summary>Erros de JavaScript de uma página aberta por <see cref="AbrirAsync"/>.</summary>
	public IReadOnlyList<string> ErrosDeScript(IPage pagina) => _errosDeScript.GetValueOrDefault(pagina) ?? [];

	/// <summary>Usuário de teste que navega pelas telas de processos.</summary>
	public Guid UsuarioDeProcessos { get; } = Guid.NewGuid();

	/// <summary>Slug do primeiro setor de processos (executa as etapas 1, 2 e 4).</summary>
	public string SlugDoSetorRh => $"rh-{Slug[3..]}";

	/// <summary>Slug do segundo setor de processos (executa a etapa 3).</summary>
	public string SlugDoSetorTi => $"ti-{Slug[3..]}";

	/// <summary>Id do primeiro setor de processos.</summary>
	public Guid SetorRhId { get; private set; }

	/// <summary>Id do segundo setor de processos.</summary>
	public Guid SetorTiId { get; private set; }

	/// <summary>Id do modelo do cenário: 1 → {2, 3}, 4 ← {2, 3}.</summary>
	public Guid ModeloDeProcessoId { get; private set; }

	/// <summary>Nome do modelo do cenário.</summary>
	public string NomeDoModelo => $"Admissão {Slug}";

	/// <summary>Id do caso aberto do cenário (nunca concluído pelos testes).</summary>
	public Guid CasoAbertoId { get; private set; }

	/// <summary>Título do caso aberto do cenário.</summary>
	public string TituloDoCasoAberto => $"Caso {Slug}";

	/// <summary>Id da votação aberta do cenário (pública para a empresa; só os testes que não votam a usam).</summary>
	public Guid VotacaoAbertaId { get; private set; }

	/// <summary>Título da votação aberta do cenário.</summary>
	public string TituloDaVotacaoAberta => $"Votação aberta {Slug}";

	/// <summary>Id da votação secreta do cenário (pública para a empresa).</summary>
	public Guid VotacaoSecretaId { get; private set; }

	/// <summary>Título da votação secreta do cenário.</summary>
	public string TituloDaVotacaoSecreta => $"Votação secreta {Slug}";

	/// <summary>Opções das votações do cenário, na ordem em que aparecem.</summary>
	public static IReadOnlyList<string> OpcoesDeVotacao { get; } = ["Segunda", "Terça", "Quarta"];

	/// <summary>Tenant das requisições do navegador.</summary>
	public Guid Tenant => _fabrica.TenantAlfa;

	/// <inheritdoc />
	public async Task InitializeAsync()
	{
		if (!UiTheoryAttribute.Ligados)
		{
			return;
		}

		// Como fixture de classe, o xUnit chamaria isto sozinho; aqui a fábrica é composta à mão.
		await ((IAsyncLifetime)_fabrica).InitializeAsync();
		await _fabrica.EnsureDatabaseMigratedAsync();
		await CriarCenarioAsync();
		await CriarOrganogramaAsync();
		await CriarSalasAsync();
		await CriarProcessosAsync();
		(VotacaoAbertaId, _) = await NovaVotacaoAsync(secreta: false, TituloDaVotacaoAberta);
		(VotacaoSecretaId, _) = await NovaVotacaoAsync(secreta: true, TituloDaVotacaoSecreta);
		_fabrica.ResolvedorDePermissoes = new PermissionResolverDeTeste()
			.ComPermissao(PerfilDoVisitante, IntranetPermissoes.Setor.Read(Slug))
			.ComPermissao("diretorio-user", IntranetPermissoes.Diretorio.Read)
			.ComPermissao(PerfilDeProcessos, IntranetPermissoes.Setor.Read(SlugDoSetorRh))
			.ComPermissao(PerfilDeProcessos, IntranetPermissoes.Setor.Write(SlugDoSetorRh))
			.ComPermissao(PerfilDeProcessos, IntranetPermissoes.Setor.Read(SlugDoSetorTi))
			.ComPermissao(PerfilDeProcessos, IntranetPermissoes.Setor.Write(SlugDoSetorTi));

		foreach (var tema in new[] { "Vertical", "Horizontal" })
		{
			// Os assets dos temas (CSS e JS das RCLs) só são servidos sozinhos em Development; o
			// ambiente de testes é Testing, então liga-se aqui — sem isso a tela sobe sem estilo nem script.
			var app = _fabrica.WithWebHostBuilder(builder => builder
				.UseSetting("Intranet:Theme:Nome", tema)
				// Chat ligado: o organograma ganha o botão de conversa nos cartões.
				.UseSetting("Intranet:Chat:Provedor", "Teams")
				.UseStaticWebAssets());
			// Porta livre escolhida pelo sistema: as duas aplicações (uma por tema) sobem juntas.
			app.UseKestrel(kestrel => kestrel.Listen(System.Net.IPAddress.Loopback, 0));
			app.StartServer();
			_apps[tema] = app;
			Enderecos[tema] = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
		}

		_playwright = await Playwright.CreateAsync();
		Navegador = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
	}

	/// <summary>Abre uma página com o tenant no cabeçalho.</summary>
	public async Task<IPage> AbrirAsync(string tema, int largura = 1280, int altura = 800, bool javaScript = true, bool diretorio = false)
	{
		var contexto = await Navegador.NewContextAsync(new BrowserNewContextOptions
		{
			BaseURL = Enderecos[tema],
			ViewportSize = new ViewportSize { Width = largura, Height = altura },
			JavaScriptEnabled = javaScript,
			ExtraHTTPHeaders = new Dictionary<string, string>
			{
				[SeccoHeaders.TenantId] = Tenant.ToString(),
				[RolesDeTesteMiddleware.Header] = diretorio ? $"{PerfilDoVisitante},diretorio-user" : PerfilDoVisitante,
			},
		});

		var pagina = await contexto.NewPageAsync();
		var erros = _errosDeScript.GetOrAdd(pagina, _ => []);
		pagina.PageError += (_, erro) => erros.Add(erro);
		await pagina.GotoAsync("/");

		return pagina;
	}

	/// <summary>Abre um caminho das telas de salas como alguém logado (com o claim de usuário), medindo a CSP.</summary>
	public Task<IPage> AbrirSalasAsync(string tema, string caminho, int largura = 1280, int altura = 800, bool javaScript = true) =>
		AbrirComoAsync(tema, caminho, largura, altura, javaScript, PerfilDoVisitante, UsuarioDeSalas);

	/// <summary>Abre um caminho das telas de processos como alguém que lê e escreve nos dois setores do cenário, medindo a CSP.</summary>
	public Task<IPage> AbrirProcessosAsync(string tema, string caminho, int largura = 1280, int altura = 800, bool javaScript = true) =>
		AbrirComoAsync(tema, caminho, largura, altura, javaScript, PerfilDeProcessos, UsuarioDeProcessos);

	/// <summary>
	/// Abre um caminho do Mural e das votações como uma pessoa nova (um id por página, para que o voto de um
	/// teste não atrapalhe o de outro), que lê e escreve no setor dono das votações, medindo a CSP.
	/// </summary>
	public Task<IPage> AbrirMuralAsync(string tema, string caminho, int largura = 1280, int altura = 800, bool javaScript = true) =>
		AbrirComoAsync(tema, caminho, largura, altura, javaScript, PerfilDeProcessos, Guid.NewGuid());

	/// <summary>Publica uma votação nova para a empresa, no setor de RH, e devolve o id e o título.</summary>
	public async Task<(Guid Id, string Titulo)> NovaVotacaoAsync(bool secreta, string? titulo = null)
	{
		titulo ??= $"Votação {Guid.NewGuid():N}"[..20];

		using var escopo = _fabrica.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(_fabrica.TenantAlfa);

		var publicada = await escopo.ServiceProvider.GetRequiredService<PublicarPublicacaoHandler>().HandleAsync(
			new PublicarPublicacaoCommand(
				SlugDoSetorRh, titulo, "Qual o melhor dia para a reunião?", TipoPublicacao.Votacao, Visibilidade.Empresa,
				PrioridadePublicacao.Normal, DateTimeOffset.UtcNow.AddMinutes(-2), null, "teste",
				Votacao: new DadosDaVotacao(OpcoesDeVotacao, secreta, false, DateTimeOffset.UtcNow.AddDays(3))));
		publicada.IsSuccess.Should().BeTrue();

		return (publicada.Value.Publicacao.Id, titulo);
	}

	private async Task<IPage> AbrirComoAsync(string tema, string caminho, int largura, int altura, bool javaScript, string perfil, Guid usuario)
	{
		var contexto = await Navegador.NewContextAsync(new BrowserNewContextOptions
		{
			BaseURL = Enderecos[tema],
			ViewportSize = new ViewportSize { Width = largura, Height = altura },
			JavaScriptEnabled = javaScript,
			ExtraHTTPHeaders = new Dictionary<string, string>
			{
				[SeccoHeaders.TenantId] = Tenant.ToString(),
				[RolesDeTesteMiddleware.Header] = perfil,
				[RolesDeTesteMiddleware.HeaderUsuario] = usuario.ToString(),
			},
		});

		var pagina = await contexto.NewPageAsync();
		var erros = _errosDeScript.GetOrAdd(pagina, _ => []);
		var violacoes = _violacoesDeCsp.GetOrAdd(pagina, _ => []);
		pagina.PageError += (_, erro) => erros.Add(erro);
		pagina.Console += (_, mensagem) =>
		{
			if (mensagem.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase))
			{
				lock (violacoes)
				{
					violacoes.Add(mensagem.Text);
				}
			}
		};
		await pagina.GotoAsync(caminho);

		return pagina;
	}

	/// <summary>
	/// Dois setores, um modelo (1 Receber [RH] → 2 Revisar [RH] e 3 Configurar [TI] → 4 Encerrar [RH]) e um caso aberto.
	/// </summary>
	private async Task CriarProcessosAsync()
	{
		using var escopo = _fabrica.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(_fabrica.TenantAlfa);
		var sp = escopo.ServiceProvider;

		var criarSetor = sp.GetRequiredService<CreateSetorHandler>();
		var rh = await criarSetor.HandleAsync(new CreateSetorCommand($"Setor {SlugDoSetorRh}", SlugDoSetorRh, HabilitarProcessos: true));
		var ti = await criarSetor.HandleAsync(new CreateSetorCommand($"Setor {SlugDoSetorTi}", SlugDoSetorTi, HabilitarProcessos: true));
		rh.IsSuccess.Should().BeTrue();
		ti.IsSuccess.Should().BeTrue();
		SetorRhId = rh.Value.Id;
		SetorTiId = ti.Value.Id;

		var admin = new QuemAge(Guid.NewGuid(), "Admin Teste", new HashSet<Guid>(), new HashSet<Guid>(), true);
		var modelo = await sp.GetRequiredService<CriarModeloHandler>().HandleAsync(
			new SalvarModeloCommand(null, SetorRhId, NomeDoModelo, "Entrada de pessoas", QuemPodeAbrir.QualquerPessoa, admin));
		modelo.IsSuccess.Should().BeTrue();
		ModeloDeProcessoId = modelo.Value;

		var etapas = sp.GetRequiredService<SalvarEtapaDoModeloHandler>();

		async Task<Guid> EtapaAsync(string nome, Guid setor, string[] itens, Guid[] dependencias)
		{
			var salva = await etapas.HandleAsync(new SalvarEtapaCommand(
				SetorRhId, ModeloDeProcessoId, null, nome, setor, 3, null, itens, dependencias, admin));
			salva.IsSuccess.Should().BeTrue();

			return salva.Value;
		}

		var receber = await EtapaAsync("Receber", SetorRhId, ["Conferir documentos"], []);
		var revisar = await EtapaAsync("Revisar", SetorRhId, ["Revisar cadastro"], [receber]);
		var configurar = await EtapaAsync("Configurar", SetorTiId, ["Criar usuário"], [receber]);
		await EtapaAsync("Encerrar", SetorRhId, ["Arquivar pasta"], [revisar, configurar]);

		var caso = await sp.GetRequiredService<AbrirCasoHandler>().HandleAsync(
			new AbrirCasoCommand(ModeloDeProcessoId, TituloDoCasoAberto, null, [], admin));
		caso.IsSuccess.Should().BeTrue();
		CasoAbertoId = caso.Value;
	}

	/// <summary>Duas salas e uma reserva fictícia (na A, num dia só deste cenário), com nomes únicos.</summary>
	private async Task CriarSalasAsync()
	{
		using var escopo = _fabrica.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(_fabrica.TenantAlfa);

		var criar = escopo.ServiceProvider.GetRequiredService<CriarSalaHandler>();
		var salaA = await criar.HandleAsync(new SalvarSalaCommand(null, NomeDaSalaA, "1º andar", 8, null, null, 1, true));
		var salaB = await criar.HandleAsync(new SalvarSalaCommand(null, NomeDaSalaB, "2º andar", 4, null, null, 2, true));
		salaA.IsSuccess.Should().BeTrue();
		salaB.IsSuccess.Should().BeTrue();
		SalaAId = salaA.Value;
		SalaBId = salaB.Value;

		DiaDaReservaFicticia = escopo.ServiceProvider.GetRequiredService<RelogioDeSalas>().Hoje().AddDays(10);
		var reserva = await escopo.ServiceProvider.GetRequiredService<ReservarSalaHandler>().HandleAsync(new ReservarSalaCommand(
			SalaAId, DiaDaReservaFicticia, new TimeOnly(10, 0), new TimeOnly(11, 0), TituloDaReservaFicticia, null, [],
			new QuemPede(Guid.NewGuid(), false)));
		reserva.IsSuccess.Should().BeTrue();
	}

	private async Task CriarCenarioAsync()
	{
		using var escopo = _fabrica.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(_fabrica.TenantAlfa);

		var setor = await escopo.ServiceProvider.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand(NomeDoSetor, Slug));
		setor.IsSuccess.Should().BeTrue();
		SetorId = setor.Value.Id;

		var arvore = await escopo.ServiceProvider.GetRequiredService<IItemMenuRepository>().ListarPorSetorAsync(setor.Value.Id);
		var criar = escopo.ServiceProvider.GetRequiredService<CriarItemMenuHandler>();

		var relatorios = await criar.HandleAsync(new CriarItemMenuCommand(
			setor.Value.Id, arvore.Single(i => i.Tipo == TipoDeItemMenu.Setor).Id, "Relatórios", "relatorios",
			TipoDeItemMenu.Personalizado, null, null));
		(await criar.HandleAsync(new CriarItemMenuCommand(
			setor.Value.Id, relatorios.Value.Id, "Vendas", "vendas", TipoDeItemMenu.Personalizado, "/diretorio", null)))
			.IsSuccess.Should().BeTrue();
	}

	/// <summary>
	/// Um organograma de três níveis: Chefe → (Ana → Caio, Bruno). Os usuários vêm de um falso do
	/// SecureGate que fica na fábrica pelo tempo da fixture; os gestores são gravados de verdade.
	/// </summary>
	private async Task CriarOrganogramaAsync()
	{
		var chefe = Guid.NewGuid();
		var ana = Guid.NewGuid();
		var bruno = Guid.NewGuid();
		var caio = Guid.NewGuid();
		var sufixo = SufixoDoOrganograma;
		_fabrica.UsuariosDoDiretorio = new UsuariosParaDiretorioFalso()
			.Com(chefe, $"chefe-{sufixo}@x.com", $"Chefe {sufixo}")
			.Com(ana, $"ana-{sufixo}@x.com", $"Ana {sufixo}")
			.Com(bruno, $"bruno-{sufixo}@x.com", $"Bruno {sufixo}")
			.Com(caio, $"caio-{sufixo}@x.com", $"Caio {sufixo}");

		using var escopo = _fabrica.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(_fabrica.TenantAlfa);
		var editar = escopo.ServiceProvider.GetRequiredService<EditarDadosFuncionaisHandler>();

		foreach (var (pessoa, gestor) in new[] { (ana, chefe), (bruno, chefe), (caio, ana) })
		{
			(await editar.HandleAsync(new EditarDadosFuncionaisCommand(pessoa, null, null, gestor))).IsSuccess.Should().BeTrue();
		}
	}

	/// <inheritdoc />
	public async Task DisposeAsync()
	{
		if (_playwright is not null)
		{
			await Navegador.DisposeAsync();
			_playwright.Dispose();
		}

		foreach (var app in _apps.Values)
		{
			await app.DisposeAsync();
		}

		await _fabrica.DisposeAsync();
	}
}

/// <summary>
/// Os submenus da árvore dos setores nos dois temas. Cada caso é um defeito que só apareceu no
/// navegador: painel atrás dos cards, clique fechando o que o hover abriu, gaveta do celular
/// quebrada por nome repetido no script, fundo escurecido engolindo cliques, rolagem fechando o
/// submenu no celular.
/// </summary>
public class MenuDaArvoreTelaTests(TelaFixture f) : IClassFixture<TelaFixture>
{
	private const string Grupo = ".sc-nav > li > button[data-sc-submenu]";

	[UiTheory]
	[InlineData("Vertical", 1280)]
	[InlineData("Vertical", 375)]
	[InlineData("Horizontal", 1280)]
	[InlineData("Horizontal", 375)]
	public async Task TelaDoMenuDoSetor_SalvaONivel_SemTransbordar(string tema, int largura)
	{
		var pagina = await f.AbrirAsync(tema, largura);
		await pagina.Context.SetExtraHTTPHeadersAsync(new Dictionary<string, string>
		{
			[SeccoHeaders.TenantId] = f.Tenant.ToString(),
			[RolesDeTesteMiddleware.Header] = "intranet-admin",
		});
		await pagina.GotoAsync($"/Setores/Menu/{f.SetorId}");

		var transborda = await pagina.EvaluateAsync<bool>(
			"document.documentElement.scrollWidth > document.documentElement.clientWidth");
		transborda.Should().BeFalse("a tela não pode rolar na horizontal");

		var seletor = pagina.Locator(".sc-list__item:has-text('Avisos') select[name='nivelDeAcesso']");

		foreach (var nivel in new[] { "Escrita", "Leitura" })
		{
			await seletor.SelectOptionAsync(nivel);
			await pagina.Locator(".sc-list__item:has-text('Avisos') form[action$='DefinirNivelDeItemDeMenu'] button").ClickAsync();
			await Expect(seletor).ToHaveValueAsync(nivel);
		}

		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	private ILocator BotaoDoSetor(IPage pagina) =>
		pagina.Locator($"button[data-sc-submenu]:has-text('{f.NomeDoSetor}')");

	private static async Task<ILocator> PainelDeAsync(IPage pagina, ILocator gatilho) =>
		pagina.Locator($"#{await gatilho.GetAttributeAsync("aria-controls")}");

	/// <summary>No Horizontal o setor mora dentro do grupo "Setores": abre o grupo primeiro.</summary>
	private static async Task AbrirGrupoSeHorizontalAsync(IPage pagina, string tema, bool porToque = false)
	{
		if (tema != "Horizontal")
		{
			return;
		}

		var grupo = pagina.Locator($"{Grupo}:has-text('Setores')");

		if (porToque)
		{
			await grupo.ClickAsync();
		}
		else
		{
			await grupo.HoverAsync();
		}
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Hover_AbreOPainelPorCimaDoConteudo_EONivelSeguinte(string tema)
	{
		var pagina = await f.AbrirAsync(tema);
		// O banco de teste não tem publicações, então o Mural sai sem cards. Este bloco posicionado
		// faz o papel deles: conteúdo posicionado é o que cobria o painel quando a camada estava errada.
		await pagina.EvaluateAsync(
			"() => document.querySelector('#conteudo').insertAdjacentHTML('afterbegin', '<div style=\"position:relative;height:2000px;background:#fff\"></div>')");
		await AbrirGrupoSeHorizontalAsync(pagina, tema);
		var setor = BotaoDoSetor(pagina);

		await setor.HoverAsync();

		var painel = await PainelDeAsync(pagina, setor);
		await Expect(painel).ToBeVisibleAsync();
		var noTopo = await painel.EvaluateAsync<bool>(
			"p => { const r = p.getBoundingClientRect(); return document.elementFromPoint(r.x + r.width / 2, r.y + 12)?.closest('.sc-nav__sub') === p; }");
		noTopo.Should().BeTrue("o painel precisa ficar por cima do conteúdo da página, não atrás dos cards");

		if (tema == "Horizontal")
		{
			// data-sc-abre-abaixo: na barra do topo o nível 1 (o grupo Setores) sai debaixo do botão.
			var grupo = pagina.Locator($"{Grupo}:has-text('Setores')");
			var abaixo = await grupo.EvaluateAsync<bool>(
				"g => document.getElementById(g.getAttribute('aria-controls')).getBoundingClientRect().top >= g.getBoundingClientRect().bottom - 1");
			abaixo.Should().BeTrue("o nível 1 do Horizontal abre abaixo da barra");
		}

		var relatorios = painel.Locator("button[data-sc-submenu]:has-text('Relatórios')");
		await relatorios.HoverAsync();
		await Expect(painel.Locator("a:has-text('Vendas')")).ToBeVisibleAsync();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task HoverSeguidoDeClique_MantemAberto(string tema)
	{
		var pagina = await f.AbrirAsync(tema);
		await AbrirGrupoSeHorizontalAsync(pagina, tema);
		var setor = BotaoDoSetor(pagina);

		await setor.ClickAsync();

		await Expect(setor).ToHaveAttributeAsync("aria-expanded", "true");
		await Expect(await PainelDeAsync(pagina, setor)).ToBeVisibleAsync();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Teclado_EnterAbreEFoca_EscFechaEDevolveOFoco(string tema)
	{
		var pagina = await f.AbrirAsync(tema);

		if (tema == "Horizontal")
		{
			await pagina.Locator($"{Grupo}:has-text('Setores')").FocusAsync();
			await pagina.Keyboard.PressAsync("Enter");
		}

		var setor = BotaoDoSetor(pagina);
		await setor.FocusAsync();
		await pagina.Keyboard.PressAsync("Enter");

		var painel = await PainelDeAsync(pagina, setor);
		await Expect(painel).ToBeVisibleAsync();
		(await painel.EvaluateAsync<bool>("p => p.contains(document.activeElement)")).Should().BeTrue("Enter foca o primeiro item");

		await pagina.Keyboard.PressAsync("Escape");

		await Expect(painel).ToBeHiddenAsync();
		(await setor.EvaluateAsync<bool>("b => b === document.activeElement")).Should().BeTrue("Esc devolve o foco a quem abriu");
	}

	[UiTheory]
	[InlineData("Vertical", "[data-sc-sidebar-open]", "#sc-sidebar")]
	[InlineData("Horizontal", "[data-sc-nav-open]", "#sc-topnav")]
	public async Task Celular_AbreOMenu_OSubmenuRecuado_ResisteARolagem_EOLinkFunciona(string tema, string abrir, string conteiner)
	{
		var pagina = await f.AbrirAsync(tema, largura: 375, altura: 640);

		await pagina.Locator(abrir).ClickAsync();
		await Expect(pagina.Locator(abrir)).ToHaveAttributeAsync("aria-expanded", "true");
		await AbrirGrupoSeHorizontalAsync(pagina, tema, porToque: true);
		var setor = BotaoDoSetor(pagina);
		await setor.ClickAsync();

		var painel = await PainelDeAsync(pagina, setor);
		await Expect(painel).ToBeVisibleAsync();
		(await painel.EvaluateAsync<string>("p => getComputedStyle(p).position")).Should().Be("static", "no celular abre recuado, não flutua");

		await pagina.Locator(conteiner).EvaluateAsync("c => { c.scrollTop = 40; c.dispatchEvent(new Event('scroll')); }");
		await Expect(painel).ToBeVisibleAsync();

		await painel.Locator("a:has-text('Avisos')").ClickAsync();
		await pagina.WaitForURLAsync($"**/{f.Slug}/avisos");
		f.ErrosDeScript(pagina).Should().BeEmpty("nenhum erro de JavaScript — um nome repetido no script já quebrou a gaveta assim");
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task SemJavaScript_AArvoreApareceAbertaComOsLinks(string tema)
	{
		var pagina = await f.AbrirAsync(tema, javaScript: false);

		await Expect(pagina.Locator($"a[href='/{f.Slug}/avisos']")).ToBeVisibleAsync();
		await Expect(pagina.Locator("a[href='/diretorio']:has-text('Vendas')")).ToBeVisibleAsync();
	}
}
