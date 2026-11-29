using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>Formulário, cartão no Mural e tela de resultado da votação, com o host completo.</summary>
public partial class VotacaoTelasTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private static readonly Guid Ana = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

	private static readonly Guid Bruno = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

	private static readonly Guid Carla = Guid.Parse("00000000-0000-0000-0000-0000000000c3");

	public async Task InitializeAsync()
	{
		await factory.EnsureDatabaseMigratedAsync();

		factory.UsuariosDoDiretorio = new UsuariosParaDiretorioFalso()
			.Com(Ana, "ana.teste@example.com", "Ana Teste")
			.Com(Bruno, "bruno.teste@example.com", "Bruno Teste")
			.Com(Carla, "carla.teste@example.com", "Carla Teste");
	}

	public Task DisposeAsync()
	{
		factory.ResolvedorDePermissoes = null;
		factory.UsuariosDoDiretorio = null;

		return Task.CompletedTask;
	}

	[GeneratedRegex("\\sstyle\\s*=", RegexOptions.IgnoreCase)]
	private static partial Regex AtributoStyle();

	[GeneratedRegex("<script(?![^>]*\\bsrc=)[^>]*>", RegexOptions.IgnoreCase)]
	private static partial Regex ScriptInline();

	[GeneratedRegex("\\son[a-z]+\\s*=", RegexOptions.IgnoreCase)]
	private static partial Regex ManipuladorInline();

	private HttpClient CriarCliente(Guid? usuario = null, bool admin = false, bool seguirRedirecionamento = true, string tema = "Vertical", params string[] roles)
	{
		var client = factory
			.WithWebHostBuilder(builder => builder.UseSetting("Intranet:Theme:Nome", tema))
			.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = seguirRedirecionamento });

		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(
			RolesDeTesteMiddleware.Header, string.Join(",", admin ? ["intranet-admin", .. roles] : ["diretorio-user", .. roles]));

		if (usuario is not null)
		{
			client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.HeaderUsuario, usuario.Value.ToString());
		}

		return client;
	}

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private static Organizador Administrador => new(new HashSet<string>(), true);

	private async Task<(Guid SetorId, string Slug)> NovoSetorAsync()
	{
		var slug = $"vtl-{Guid.NewGuid():N}"[..20];

		await using var escopo = NovoEscopo();
		var setor = await escopo.ServiceProvider
			.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug));
		setor.IsSuccess.Should().BeTrue();

		return (setor.Value.Id, slug);
	}

	private async Task<(Guid Id, string Slug, IReadOnlyList<Guid> Opcoes)> SemearAsync(
		bool secreta,
		Visibilidade visibilidade = Visibilidade.Empresa,
		bool multipla = false,
		IReadOnlyList<Guid>? setoresEscolhidos = null)
	{
		var (_, slug) = await NovoSetorAsync();

		await using var escopo = NovoEscopo();
		var publicada = await escopo.ServiceProvider
			.GetRequiredService<PublicarPublicacaoHandler>()
			.HandleAsync(new PublicarPublicacaoCommand(
				slug, "Qual o melhor dia?", "Texto da **votação**.", TipoPublicacao.Votacao, visibilidade,
				PrioridadePublicacao.Normal, DateTimeOffset.UtcNow.AddMinutes(-2), null, "teste",
				SetoresDoPublico: setoresEscolhidos,
				Votacao: new DadosDaVotacao(["Segunda", "Terça", "Quarta"], secreta, multipla, DateTimeOffset.UtcNow.AddDays(3))));

		publicada.IsSuccess.Should().BeTrue(publicada.IsFailure ? publicada.Error.Description : string.Empty);

		var id = publicada.Value.Publicacao.Id;
		var resultado = await escopo.ServiceProvider.GetRequiredService<ObterResultadoDaVotacaoHandler>().HandleAsync(id, Administrador);

		return (id, slug, resultado.Value.Opcoes.Select(opcao => opcao.Id).ToList());
	}

	private async Task<ResultadoDaVotacaoDto> ResultadoAsync(Guid id)
	{
		await using var escopo = NovoEscopo();
		var resultado = await escopo.ServiceProvider.GetRequiredService<ObterResultadoDaVotacaoHandler>().HandleAsync(id, Administrador);

		return resultado.Value;
	}

	private async Task VotarDiretoAsync(Guid id, Guid usuario, string nome, params Guid[] opcoes)
	{
		await using var escopo = NovoEscopo();
		var resultado = await escopo.ServiceProvider.GetRequiredService<VotarHandler>().HandleAsync(
			new VotarCommand(id, opcoes.ToHashSet(), new Eleitor(usuario, nome, [], ModoAberto: true)));
		resultado.IsSuccess.Should().BeTrue(resultado.IsFailure ? resultado.Error.Description : string.Empty);
	}

	private static async Task<string> TextoAsync(HttpResponseMessage resposta) =>
		AuxiliaresDeHttp.Decodificar(await resposta.Content.ReadAsStringAsync());

	private static string Cartao(string html, Guid id)
	{
		var inicio = html.IndexOf($"id=\"publicacao-{id}\"", StringComparison.Ordinal);
		inicio.Should().BeGreaterThanOrEqualTo(0, "o Mural precisa marcar o cartão com a âncora da publicação");

		var proximo = html.IndexOf("id=\"publicacao-", inicio + 10, StringComparison.Ordinal);

		return proximo < 0 ? html[inicio..] : html[inicio..proximo];
	}

	private static async Task<HttpResponseMessage> VotarAsync(HttpClient client, Guid id, string paginaDoToken, string retorno, params Guid[] opcoes)
	{
		var token = await AuxiliaresDeHttp.TokenAsync(client, paginaDoToken);
		var campos = new List<(string, string)> { ("__RequestVerificationToken", token), ("retorno", retorno) };
		campos.AddRange(opcoes.Select(opcao => ("opcoes", opcao.ToString())));

		return await client.PostAsync($"/publicacoes/{id}/votar", AuxiliaresDeHttp.Form([.. campos]));
	}

	private const string MuralDeVotacoes = "/?tipo=Votacao";

	[Fact]
	public async Task Publicar_VotacaoParaSetoresEscolhidos_PelaTela()
	{
		var (_, dono) = await NovoSetorAsync();
		var (idB, _) = await NovoSetorAsync();
		var (idC, _) = await NovoSetorAsync();
		var admin = CriarCliente(Ana, admin: true);

		var token = await AuxiliaresDeHttp.TokenAsync(admin, $"/{dono}/avisos");
		var conteudo = new MultipartFormDataContent
		{
			{ new StringContent(token), "__RequestVerificationToken" },
			{ new StringContent("Melhor dia da reunião?"), "Form.Titulo" },
			{ new StringContent("Escolham."), "Form.Corpo" },
			{ new StringContent(((int)TipoPublicacao.Votacao).ToString()), "Form.Tipo" },
			{ new StringContent(((int)Visibilidade.SetoresEscolhidos).ToString()), "Form.Visibilidade" },
			{ new StringContent(idB.ToString()), "Form.SetoresDoPublico" },
			{ new StringContent(idC.ToString()), "Form.SetoresDoPublico" },
			{ new StringContent("0"), "Form.Prioridade" },
			{ new StringContent(DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")), "Form.PublicadoEm" },
			{ new StringContent("Segunda\r\nQuarta\r\n\r\nSexta\r\n"), "Form.OpcoesDaVotacao" },
			{ new StringContent("true"), "Form.VotacaoSecreta" },
			{ new StringContent(DateTime.Now.AddDays(3).ToString("yyyy-MM-ddTHH:mm")), "Form.EncerraEm" },
		};

		var resposta = await admin.PostAsync($"/{dono}/avisos", conteudo);
		resposta.StatusCode.Should().Be(HttpStatusCode.OK);

		var aba = await admin.GetStringAsync($"/{dono}/avisos");
		var id = Guid.Parse(Regex.Match(aba, @"avisos\?editar=([0-9a-fA-F-]{36})").Groups[1].Value);

		await using var escopo = NovoEscopo();
		var publicacao = await escopo.ServiceProvider.GetRequiredService<IPublicacaoRepository>().GetByIdAsync(id);
		publicacao.Should().NotBeNull();
		publicacao!.Publicacao.Tipo.Should().Be(TipoPublicacao.Votacao);
		publicacao.Publicacao.Visibilidade.Should().Be(Visibilidade.SetoresEscolhidos);
		publicacao.SetoresDoPublico!.Select(setor => setor.Id).Should().BeEquivalentTo([idB, idC]);

		var resultado = await ResultadoAsync(id);
		resultado.Secreta.Should().BeTrue();
		resultado.MultiplaEscolha.Should().BeFalse();
		resultado.EncerraEm.Should().NotBeNull();
		resultado.Opcoes.Select(opcao => opcao.Texto).Should().Equal("Segunda", "Quarta", "Sexta");

		AuxiliaresDeHttp.Decodificar(aba).Should().Contain($"/publicacoes/{id}/resultado", "a lista do setor linka o resultado");
	}

	[Fact]
	public async Task Mural_MostraEtiquetaAbertaOuSecreta()
	{
		var aberta = await SemearAsync(secreta: false);
		var secreta = await SemearAsync(secreta: true);

		var html = await TextoAsync(await CriarCliente(Ana).GetAsync(MuralDeVotacoes));

		Cartao(html, aberta.Id).Should().Contain("Votação · Aberta").And.Contain("Quem organiza vê o seu voto, e você pode trocá-lo até o encerramento.");
		Cartao(html, secreta.Id).Should().Contain("Votação · Secreta").And.Contain("Ninguém vai saber em quem você votou, e o voto não pode ser trocado.");
		Cartao(html, aberta.Id).Should().Contain("<strong>votação</strong>", "o texto da publicação fica dentro do bloco");
		Cartao(html, aberta.Id).Should().Contain("0 votos").And.Contain("Segunda").And.Contain("Votar");
		html.Should().Contain("Votações", "o filtro do Mural ganha a aba");
	}

	[Fact]
	public async Task Mural_ForaDoPublico_NaoMostra_VotarDireto404()
	{
		var (setorFechado, slugFechado) = await NovoSetorAsync();
		var escondida = await SemearAsync(secreta: false, Visibilidade.SetoresEscolhidos, setoresEscolhidos: [setorFechado]);
		var visivel = await SemearAsync(secreta: false);

		var leitorRole = $"{slugFechado}-user";
		factory.ResolvedorDePermissoes = new PermissionResolverDeTeste()
			.ComPermissao(leitorRole, IntranetPermissoes.Setor.Read(slugFechado));

		var fora = CriarCliente(Bruno);
		var htmlDeFora = await TextoAsync(await fora.GetAsync(MuralDeVotacoes));

		htmlDeFora.Should().Contain($"id=\"publicacao-{visivel.Id}\"");
		htmlDeFora.Should().NotContain(escondida.Id.ToString());

		(await VotarAsync(fora, escondida.Id, MuralDeVotacoes, "/", escondida.Opcoes[0])).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await fora.GetAsync($"/publicacoes/{escondida.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await ResultadoAsync(escondida.Id)).Participantes.Should().Be(0);

		var dentro = CriarCliente(Carla, roles: leitorRole);
		(await TextoAsync(await dentro.GetAsync(MuralDeVotacoes))).Should().Contain($"id=\"publicacao-{escondida.Id}\"");
		(await VotarAsync(dentro, escondida.Id, MuralDeVotacoes, "/", escondida.Opcoes[0])).StatusCode.Should().Be(HttpStatusCode.OK);
		(await ResultadoAsync(escondida.Id)).Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Votar_Aberta_VoltaComContagem_ETrocar()
	{
		var votacao = await SemearAsync(secreta: false);
		var sem = CriarCliente(Ana, seguirRedirecionamento: false);

		var redirecionada = await VotarAsync(sem, votacao.Id, MuralDeVotacoes, MuralDeVotacoes, votacao.Opcoes[0]);

		redirecionada.StatusCode.Should().Be(HttpStatusCode.Redirect);
		redirecionada.Headers.Location!.OriginalString.Should().Be($"{MuralDeVotacoes}#publicacao-{votacao.Id}");

		var ana = CriarCliente(Ana);
		var depois = await TextoAsync(await VotarAsync(ana, votacao.Id, MuralDeVotacoes, MuralDeVotacoes, votacao.Opcoes[0]));

		depois.Should().Contain("Voto registrado.");
		var cartao = Cartao(depois, votacao.Id);
		cartao.Should().Contain("Trocar voto");
		Regex.Matches(cartao, "sc-votacao__contagem\">1<").Should().HaveCount(1);
		cartao.Should().Contain("1 voto");
		cartao.Should().MatchRegex("value=\"" + votacao.Opcoes[0] + "\"[^>]*checked", "a escolha atual vem marcada");

		await VotarAsync(ana, votacao.Id, MuralDeVotacoes, MuralDeVotacoes, votacao.Opcoes[1]);

		var resultado = await ResultadoAsync(votacao.Id);
		resultado.Participantes.Should().Be(1);
		resultado.Opcoes.Single(opcao => opcao.Id == votacao.Opcoes[0]).Votos.Should().Be(0);
		resultado.Opcoes.Single(opcao => opcao.Id == votacao.Opcoes[1]).Votos.Should().Be(1);
	}

	private static async Task<HttpResponseMessage> VotarEmSegundoPlanoAsync(HttpClient client, Guid id, params Guid[] opcoes)
	{
		var token = await AuxiliaresDeHttp.TokenAsync(client, MuralDeVotacoes);
		var campos = new List<(string, string)> { ("__RequestVerificationToken", token), ("retorno", MuralDeVotacoes) };
		campos.AddRange(opcoes.Select(opcao => ("opcoes", opcao.ToString())));
		using var pedido = new HttpRequestMessage(HttpMethod.Post, $"/publicacoes/{id}/votar") { Content = AuxiliaresDeHttp.Form([.. campos]) };
		pedido.Headers.Add("X-Requested-With", "fetch");

		return await client.SendAsync(pedido);
	}

	[Fact]
	public async Task Votar_EmSegundoPlano_Aberta_DevolveOEstadoNovo_SemRedirecionar()
	{
		var votacao = await SemearAsync(secreta: false);
		var ana = CriarCliente(Ana, seguirRedirecionamento: false);

		var resposta = await VotarEmSegundoPlanoAsync(ana, votacao.Id, votacao.Opcoes[1]);

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		resposta.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
		var pedaco = await TextoAsync(resposta);
		pedaco.Should().Contain("Voto registrado.").And.Contain("Trocar voto").And.Contain("1 voto");
		pedaco.Should().NotContain("<html", "devolve só a parte do cartão que muda");
		pedaco.Should().MatchRegex("value=\"" + votacao.Opcoes[1] + "\"[^>]*checked");
	}

	[Fact]
	public async Task Votar_EmSegundoPlano_Secreta_DevolveRegistrado_ERecusaOSegundo()
	{
		var votacao = await SemearAsync(secreta: true);
		var ana = CriarCliente(Ana, seguirRedirecionamento: false);

		var primeiro = await TextoAsync(await VotarEmSegundoPlanoAsync(ana, votacao.Id, votacao.Opcoes[0]));
		var segundo = await VotarEmSegundoPlanoAsync(ana, votacao.Id, votacao.Opcoes[1]);

		primeiro.Should().Contain("Seu voto foi registrado").And.NotContain("sc-votacao__contagem");
		segundo.StatusCode.Should().Be(HttpStatusCode.Conflict);
		(await segundo.Content.ReadAsStringAsync()).Should().Contain("Você já votou.");
	}

	[Fact]
	public async Task Resultado_VindoDosAvisos_VoltaParaOsAvisos_EnderecoDeForaVoltaAoMural()
	{
		var votacao = await SemearAsync(secreta: false);
		var admin = CriarCliente(Ana, admin: true);

		var avisos = await TextoAsync(await admin.GetAsync($"/{votacao.Slug}/avisos"));
		avisos.Should().Contain($"/publicacoes/{votacao.Id}/resultado?voltar=%2F{votacao.Slug}%2Favisos");

		var deAvisos = await TextoAsync(await admin.GetAsync($"/publicacoes/{votacao.Id}/resultado?voltar=/{votacao.Slug}/avisos"));
		deAvisos.Should().Contain("Voltar para Avisos").And.Contain($"href=\"/{votacao.Slug}/avisos\"");

		var deFora = await TextoAsync(await admin.GetAsync($"/publicacoes/{votacao.Id}/resultado?voltar=https://exemplo.test/"));
		deFora.Should().Contain("Voltar ao mural").And.NotContain("exemplo.test");
	}

	[Fact]
	public async Task Avisos_FormularioNumaSanfonaFechada_AbreAoEditar()
	{
		var votacao = await SemearAsync(secreta: false);
		var admin = CriarCliente(Ana, admin: true);

		var lista = await TextoAsync(await admin.GetAsync($"/{votacao.Slug}/avisos"));
		lista.Should().MatchRegex("<details class=\"sc-panel sc-sanfona mb-3\">", "fechada por padrão");

		var editar = Regex.Match(lista, $"href=\"([^\"]*editar[^\"]*{votacao.Id}[^\"]*|[^\"]*{votacao.Id}[^\"]*editar[^\"]*)\"");
		editar.Success.Should().BeTrue("a lista oferece editar a publicação");
		var edicao = await TextoAsync(await admin.GetAsync(System.Net.WebUtility.HtmlDecode(editar.Groups[1].Value)));
		edicao.Should().MatchRegex("<details class=\"sc-panel sc-sanfona mb-3\" open=\"open\">", "editando, a sanfona já vem aberta");
	}

	[Fact]
	public async Task Mural_ComVotacao_CarregaOScriptDaVotacao()
	{
		await SemearAsync(secreta: false);

		var html = await TextoAsync(await CriarCliente(Ana).GetAsync(MuralDeVotacoes));

		html.Should().Contain("js/votacao.js").And.Contain("data-votacao-form").And.Contain("data-votacao-estado");
	}

	[Fact]
	public async Task Votar_Secreta_MostraRegistrado_SemNumeros()
	{
		var votacao = await SemearAsync(secreta: true);
		var ana = CriarCliente(Ana);

		var html = await TextoAsync(await VotarAsync(ana, votacao.Id, MuralDeVotacoes, MuralDeVotacoes, votacao.Opcoes[2]));
		var cartao = Cartao(html, votacao.Id);

		cartao.Should().Contain("Seu voto foi registrado");
		cartao.Should().NotContain("sc-votacao__contagem");
		cartao.Should().NotContain("Trocar voto").And.NotContain("type=\"radio\"");

		await VotarAsync(ana, votacao.Id, MuralDeVotacoes, MuralDeVotacoes, votacao.Opcoes[0]);

		var resultado = await ResultadoAsync(votacao.Id);
		resultado.Participantes.Should().Be(1);
		resultado.Opcoes.Single(opcao => opcao.Id == votacao.Opcoes[2]).Votos.Should().Be(1);
		resultado.Opcoes.Single(opcao => opcao.Id == votacao.Opcoes[0]).Votos.Should().Be(0);
	}

	[Fact]
	public async Task Votar_Encerrada_MostraMensagem()
	{
		var secreta = await SemearAsync(secreta: true);
		var aberta = await SemearAsync(secreta: false);
		await VotarDiretoAsync(aberta.Id, Bruno, "Bruno Teste", aberta.Opcoes[1]);

		await using (var escopo = NovoEscopo())
		{
			var handler = escopo.ServiceProvider.GetRequiredService<EncerrarVotacaoHandler>();
			(await handler.HandleAsync(secreta.Id, Administrador)).IsSuccess.Should().BeTrue();
			(await handler.HandleAsync(aberta.Id, Administrador)).IsSuccess.Should().BeTrue();
		}

		var ana = CriarCliente(Ana);
		var html = await TextoAsync(await ana.GetAsync(MuralDeVotacoes));

		Cartao(html, secreta.Id).Should().Contain("Votação encerrada").And.NotContain("sc-votacao__contagem").And.NotContain("type=\"radio\"");
		Cartao(html, aberta.Id).Should().Contain("Votação encerrada").And.Contain("sc-votacao__contagem").And.NotContain("type=\"radio\"");

		var recusado = await TextoAsync(await VotarAsync(ana, secreta.Id, MuralDeVotacoes, MuralDeVotacoes, secreta.Opcoes[0]));

		recusado.Should().Contain("sc-toast--erro");
		(await ResultadoAsync(secreta.Id)).Participantes.Should().Be(0);
	}

	[Fact]
	public async Task Resultado_SoOrganizador_Aberta_ComNomes_Secreta_SoNumeros()
	{
		var aberta = await SemearAsync(secreta: false);
		var secreta = await SemearAsync(secreta: true);
		await VotarDiretoAsync(aberta.Id, Ana, "Ana Teste", aberta.Opcoes[0]);
		await VotarDiretoAsync(aberta.Id, Bruno, "Bruno Teste", aberta.Opcoes[0]);
		await VotarDiretoAsync(secreta.Id, Ana, "Ana Teste", secreta.Opcoes[1]);

		var admin = CriarCliente(Carla, admin: true);

		var htmlAberta = await TextoAsync(await admin.GetAsync($"/publicacoes/{aberta.Id}/resultado"));
		htmlAberta.Should().Contain("Ana Teste").And.Contain("Bruno Teste");
		htmlAberta.Should().Contain("2 participantes").And.Contain("sc-votacao__barra--100");

		var htmlSecreta = await TextoAsync(await admin.GetAsync($"/publicacoes/{secreta.Id}/resultado"));
		htmlSecreta.Should().NotContain("Ana Teste");
		htmlSecreta.Should().Contain("1 participante").And.Contain("sc-votacao__contagem");

		var mural = await TextoAsync(await admin.GetAsync(MuralDeVotacoes));
		Cartao(mural, aberta.Id).Should().Contain($"/publicacoes/{aberta.Id}/resultado");

		var comum = CriarCliente(Ana);
		(await comum.GetAsync($"/publicacoes/{aberta.Id}/resultado")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await TextoAsync(await comum.GetAsync(MuralDeVotacoes))).Should().NotContain("/resultado");
		(await CriarCliente(Ana, admin: true).GetAsync($"/publicacoes/{Guid.NewGuid()}/resultado")).StatusCode.Should().Be(HttpStatusCode.NotFound);

		var token = await AuxiliaresDeHttp.TokenAsync(admin, MuralDeVotacoes);
		(await comum.PostAsync($"/publicacoes/{aberta.Id}/encerrar", AuxiliaresDeHttp.Form(("__RequestVerificationToken", token))))
			.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.BadRequest);
		(await ResultadoAsync(aberta.Id)).Encerrada.Should().BeFalse();
	}

	[Fact]
	public async Task Encerrar_PeloResultado()
	{
		var votacao = await SemearAsync(secreta: false);
		var admin = CriarCliente(Ana, admin: true);
		var pagina = $"/publicacoes/{votacao.Id}/resultado";

		var antes = await TextoAsync(await admin.GetAsync(pagina));
		antes.Should().Contain("Encerrar a votação agora? Ninguém mais poderá votar.");

		var token = await AuxiliaresDeHttp.TokenAsync(admin, pagina);
		var depois = await TextoAsync(await admin.PostAsync($"/publicacoes/{votacao.Id}/encerrar", AuxiliaresDeHttp.Form(("__RequestVerificationToken", token))));

		depois.Should().Contain("Votação encerrada");
		(await ResultadoAsync(votacao.Id)).Encerrada.Should().BeTrue();

		Cartao(await TextoAsync(await CriarCliente(Bruno).GetAsync(MuralDeVotacoes)), votacao.Id).Should().NotContain("type=\"radio\"");
	}

	[Fact]
	public async Task MudarPrazo_PeloResultado()
	{
		var votacao = await SemearAsync(secreta: false);
		var admin = CriarCliente(Ana, admin: true);
		var pagina = $"/publicacoes/{votacao.Id}/resultado";
		var novoPrazo = DateTime.Now.AddDays(10);

		var token = await AuxiliaresDeHttp.TokenAsync(admin, pagina);
		var resposta = await admin.PostAsync($"/publicacoes/{votacao.Id}/prazo", AuxiliaresDeHttp.Form(
			("__RequestVerificationToken", token), ("encerraEm", novoPrazo.ToString("yyyy-MM-ddTHH:mm"))));
		resposta.StatusCode.Should().Be(HttpStatusCode.OK);

		var prazo = (await ResultadoAsync(votacao.Id)).EncerraEm!.Value.ToLocalTime().DateTime;
		prazo.Should().BeCloseTo(new DateTime(novoPrazo.Year, novoPrazo.Month, novoPrazo.Day, novoPrazo.Hour, novoPrazo.Minute, 0), TimeSpan.FromMinutes(1));

		token = await AuxiliaresDeHttp.TokenAsync(admin, pagina);
		await admin.PostAsync($"/publicacoes/{votacao.Id}/prazo", AuxiliaresDeHttp.Form(("__RequestVerificationToken", token), ("encerraEm", string.Empty)));

		(await ResultadoAsync(votacao.Id)).EncerraEm.Should().BeNull("vazio é sem prazo");
	}

	[Fact]
	public async Task Editar_VotacaoComVotos_PeloFormulario_MantemOsVotos()
	{
		var votacao = await SemearAsync(secreta: false);
		await VotarDiretoAsync(votacao.Id, Bruno, "Bruno Teste", votacao.Opcoes[0]);
		var admin = CriarCliente(Ana, admin: true);
		var pagina = $"/{votacao.Slug}/avisos?editar={votacao.Id}";

		var html = await TextoAsync(await admin.GetAsync(pagina));
		html.Should().Contain("Segunda").And.Contain("Quarta");
		var token = await AuxiliaresDeHttp.TokenAsync(admin, pagina);

		var conteudo = new MultipartFormDataContent
		{
			{ new StringContent(token), "__RequestVerificationToken" },
			{ new StringContent(votacao.Id.ToString()), "Form.Id" },
			{ new StringContent("Título novo da votação"), "Form.Titulo" },
			{ new StringContent(((int)TipoPublicacao.Votacao).ToString()), "Form.Tipo" },
			{ new StringContent(((int)Visibilidade.Empresa).ToString()), "Form.Visibilidade" },
			{ new StringContent("0"), "Form.Prioridade" },
			{ new StringContent(DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")), "Form.PublicadoEm" },
			{ new StringContent("Segunda" + Environment.NewLine + "Terça" + Environment.NewLine + "Quarta"), "Form.OpcoesDaVotacao" },
			{ new StringContent("false"), "Form.VotacaoSecreta" },
			{ new StringContent(DateTime.Now.AddDays(6).ToString("yyyy-MM-ddTHH:mm")), "Form.EncerraEm" },
		};

		var resposta = await TextoAsync(await admin.PostAsync($"/{votacao.Slug}/avisos", conteudo));

		resposta.Should().Contain("Título novo da votação");
		(await ResultadoAsync(votacao.Id)).Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Formulario_SemJavaScript_TemTodosOsCampos()
	{
		var (setorId, slug) = await NovoSetorAsync();
		var (_, outro) = await NovoSetorAsync();
		var admin = CriarCliente(Ana, admin: true);

		var html = await TextoAsync(await admin.GetAsync($"/{slug}/avisos"));

		html.Should().Contain("name=\"Form.OpcoesDaVotacao\"");
		html.Should().Contain("name=\"Form.VotacaoSecreta\"").And.Contain("Votação secreta");
		html.Should().Contain("name=\"Form.VotacaoMultiplaEscolha\"").And.Contain("Permitir mais de uma escolha");
		html.Should().Contain("name=\"Form.EncerraEm\"").And.Contain("Encerra em");
		html.Should().Contain(">Votação</option>").And.Contain(">Setores escolhidos</option>");
		html.Should().Contain($"name=\"Form.SetoresDoPublico\" type=\"checkbox\" value=\"{setorId}\"");
		html.Should().Contain("js/votacao.js");
		html.Should().NotMatchRegex("data-votacao-[a-z-]+[^>]*\\shidden", "sem JavaScript tudo precisa estar visível");
		outro.Should().NotBeEmpty();
	}

	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Telas_SemEstiloNemScriptEmbutido(string tema)
	{
		var aberta = await SemearAsync(secreta: false);
		var secreta = await SemearAsync(secreta: true);
		await VotarDiretoAsync(aberta.Id, Bruno, "Bruno Teste", aberta.Opcoes[0]);
		var admin = CriarCliente(Ana, admin: true, tema: tema);

		var paginas = new List<string>
		{
			await TextoAsync(await admin.GetAsync(MuralDeVotacoes)),
			await TextoAsync(await admin.GetAsync($"/publicacoes/{aberta.Id}")),
			await TextoAsync(await admin.GetAsync($"/publicacoes/{secreta.Id}")),
			await TextoAsync(await admin.GetAsync($"/publicacoes/{aberta.Id}/resultado")),
			await TextoAsync(await admin.GetAsync($"/publicacoes/{secreta.Id}/resultado")),
			await TextoAsync(await admin.GetAsync($"/{aberta.Slug}/avisos?editar={aberta.Id}")),
		};

		foreach (var pagina in paginas)
		{
			pagina.Should().Contain("Qual o melhor dia?");
			AtributoStyle().IsMatch(pagina).Should().BeFalse("a CSP em Enforce recusa style=\"\"");
			ScriptInline().IsMatch(pagina).Should().BeFalse("a CSP em Enforce recusa script embutido");
			ManipuladorInline().IsMatch(pagina).Should().BeFalse("a CSP em Enforce recusa onclick e afins");
		}

		paginas[1].Should().Contain("Votação · Aberta").And.Contain(">Votar<");
		paginas[5].Should().Contain("Segunda").And.Contain("Terça", "a edição traz as opções atuais");
	}
}
