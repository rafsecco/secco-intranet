using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Xunit;
using static Secco.Intranet.Tests.Support.AuxiliaresDeHttp;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// As telas de processos sobre o host completo: painel, abertura, página do caso e as ações dela, com quem
/// vê, quem age e quem recebe 404.
/// </summary>
public partial class ProcessosTelasTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private const string RoleRh = "papel-rh";
	private const string RoleTi = "papel-ti";
	private const string RoleEstranho = "papel-estranho";
	private const string RoleSemSetor = "papel-sem-setor";

	private static readonly QuemAge Administrador =
		new(Guid.NewGuid(), "Admin Teste", new HashSet<Guid>(), new HashSet<Guid>(), true);

	private Guid _rh;
	private Guid _ti;
	private string _slugRh = string.Empty;
	private string _slugTi = string.Empty;
	private string _slugEstranho = string.Empty;
	private Guid _modeloId;

	public async Task InitializeAsync()
	{
		await factory.EnsureDatabaseMigratedAsync();

		(_rh, _slugRh) = await CriarSetorAsync("rh");
		(_ti, _slugTi) = await CriarSetorAsync("ti");
		(_, _slugEstranho) = await CriarSetorAsync("estr");

		factory.ResolvedorDePermissoes = new PermissionResolverDeTeste()
			.ComPermissao(RoleRh, IntranetPermissoes.Setor.Read(_slugRh))
			.ComPermissao(RoleRh, IntranetPermissoes.Setor.Write(_slugRh))
			.ComPermissao(RoleTi, IntranetPermissoes.Setor.Read(_slugTi))
			.ComPermissao(RoleTi, IntranetPermissoes.Setor.Write(_slugTi))
			.ComPermissao(RoleEstranho, IntranetPermissoes.Setor.Read(_slugEstranho))
			.ComPermissao(RoleEstranho, IntranetPermissoes.Setor.Write(_slugEstranho));

		_modeloId = await CriarModeloAsync();
	}

	public Task DisposeAsync()
	{
		factory.ResolvedorDePermissoes = null;

		return Task.CompletedTask;
	}

	[GeneratedRegex("\\sstyle\\s*=", RegexOptions.IgnoreCase)]
	private static partial Regex AtributoStyle();

	[GeneratedRegex("<script(?![^>]*\\bsrc=)[^>]*>", RegexOptions.IgnoreCase)]
	private static partial Regex ScriptInline();

	[GeneratedRegex("\\son[a-z]+\\s*=", RegexOptions.IgnoreCase)]
	private static partial Regex ManipuladorInline();

	[GeneratedRegex("/processos/casos/([0-9a-f-]{36})")]
	private static partial Regex CasoNaUrl();

	[GeneratedRegex("/processos/casos/[0-9a-f-]{36}/anexos/([0-9a-f-]{36})")]
	private static partial Regex AnexoNaPagina();

	private HttpClient CriarCliente(string role, Guid? usuario = null, string tema = "Vertical")
	{
		var client = factory
			.WithWebHostBuilder(builder => builder.UseSetting("Intranet:Theme:Nome", tema))
			.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, role);
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.HeaderUsuario, (usuario ?? Guid.NewGuid()).ToString());

		return client;
	}

	private async Task<(Guid Id, string Slug)> CriarSetorAsync(string prefixo)
	{
		var slug = $"{prefixo}-{Guid.NewGuid():N}"[..18];

		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		var criado = await escopo.ServiceProvider.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug));
		criado.IsSuccess.Should().BeTrue();

		return (criado.Value.Id, slug);
	}

	private async Task<T> NoEscopoAsync<T>(Func<IServiceProvider, Task<T>> acao)
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return await acao(escopo.ServiceProvider);
	}

	/// <summary>Modelo do RH aberto por qualquer pessoa: "Receber" (RH, um item) e "Configurar" (TI, um item, depende da primeira).</summary>
	private Task<Guid> CriarModeloAsync() =>
		NoEscopoAsync(async sp =>
		{
			var modeloId = (await sp.GetRequiredService<CriarModeloHandler>().HandleAsync(
				new SalvarModeloCommand(null, _rh, $"Admissão {Guid.NewGuid():N}"[..20], "Entrada de pessoas", QuemPodeAbrir.QualquerPessoa, Administrador))).Value;

			var primeira = (await sp.GetRequiredService<SalvarEtapaDoModeloHandler>().HandleAsync(
				new SalvarEtapaCommand(_rh, modeloId, null, "Receber documentos", _rh, 3, "Confira **todos** os papéis", ["Conferir documentos"], [], Administrador))).Value;
			(await sp.GetRequiredService<SalvarEtapaDoModeloHandler>().HandleAsync(
				new SalvarEtapaCommand(_rh, modeloId, null, "Configurar acessos", _ti, 3, null, ["Criar usuário"], [primeira], Administrador))).IsSuccess.Should().BeTrue();

			return modeloId;
		});

	/// <summary>Abre um caso direto pelo handler, em nome de um usuário, para os testes que não passam pela tela de abertura.</summary>
	private Task<Guid> AbrirDiretoAsync(string titulo, Guid usuario) =>
		NoEscopoAsync(async sp =>
		{
			var aberto = await sp.GetRequiredService<AbrirCasoHandler>().HandleAsync(
				new AbrirCasoCommand(_modeloId, titulo, null, [], new QuemAge(usuario, "Pessoa Teste", new HashSet<Guid>(), new HashSet<Guid>(), false)));
			aberto.IsSuccess.Should().BeTrue();

			return aberto.Value;
		});

	private static async Task<HttpResponseMessage> PostarAsync(HttpClient client, string paginaDoToken, string url, params (string Chave, string Valor)[] campos)
	{
		var token = await TokenAsync(client, paginaDoToken);

		return await client.PostAsync(url, Form([.. campos, ("__RequestVerificationToken", token)]));
	}

	private static async Task<string> TextoAsync(HttpResponseMessage resposta) => Decodificar(await resposta.Content.ReadAsStringAsync());

	[Fact]
	public async Task Painel_PessoaSemSetor_SoAbriEAbrir_SemErro()
	{
		var client = CriarCliente(RoleSemSetor);

		var resposta = await client.GetAsync("/processos");

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		var html = await TextoAsync(resposta);
		html.Should().Contain("Abrir um caso").And.Contain("Que eu abri").And.Contain("Com os meus setores");
		html.Should().Contain($"/processos/abrir/{_modeloId}");
	}

	[Fact]
	public async Task Painel_AtrasadaPrimeiro()
	{
		var marca = Guid.NewGuid().ToString("N")[..8];
		var emDia = $"Caso em dia {marca}";
		var atrasado = $"Caso atrasado {marca}";

		await AbrirDiretoAsync(emDia, Guid.NewGuid());
		await NoEscopoAsync(async sp =>
		{
			var modelo = (await sp.GetRequiredService<IModeloDeProcessoRepository>().GetAsync(_modeloId))!;
			var relogio = sp.GetRequiredService<RelogioDeProcessos>();
			var nomes = new Dictionary<Guid, string> { [_rh] = "Setor RH", [_ti] = "Setor TI" };
			var caso = CasoDeProcesso.Abrir(
				modelo, nomes, atrasado, null, new Autor(Guid.NewGuid(), "Ana Teste"), relogio.Agora().AddDays(-10), relogio.CalcularVencimento);
			await sp.GetRequiredService<ICasoDeProcessoRepository>().AddAsync(caso);

			return true;
		});

		var html = await TextoAsync(await CriarCliente(RoleRh).GetAsync("/processos"));

		html.Should().Contain(emDia).And.Contain(atrasado);
		html.IndexOf(atrasado, StringComparison.Ordinal).Should().BeLessThan(html.IndexOf(emDia, StringComparison.Ordinal));
		html.Should().Contain("Atrasada");
	}

	[Fact]
	public async Task AbrirConcluirAteOFim_PelaTela()
	{
		var rh = CriarCliente(RoleRh);
		var ti = CriarCliente(RoleTi);
		var titulo = $"Entrada {Guid.NewGuid():N}"[..16];

		var abrirUrl = $"/processos/abrir/{_modeloId}";
		var formulario = await rh.GetStringAsync(abrirUrl);
		Decodificar(formulario).Should().Contain("Entrada de pessoas");

		var conteudo = new MultipartFormDataContent
		{
			{ new StringContent(titulo), "titulo" },
			{ new StringContent("Descrição do caso"), "descricao" },
			{ new StringContent(await TokenAsync(rh, abrirUrl)), "__RequestVerificationToken" },
		};
		var aberto = await rh.PostAsync(abrirUrl, conteudo);

		aberto.StatusCode.Should().Be(HttpStatusCode.OK);
		var casoUrl = aberto.RequestMessage!.RequestUri!.AbsolutePath;
		CasoNaUrl().IsMatch(casoUrl).Should().BeTrue("a abertura leva à página do caso");
		var pagina = await TextoAsync(aberto);
		pagina.Should().Contain(titulo).And.Contain("Receber documentos").And.Contain("Configurar acessos");
		pagina.Should().Contain("<strong>todos</strong>", "as instruções são Markdown");
		pagina.Should().Contain("Depende de");

		// A etapa do RH: marcar o item e concluir.
		var concluir = await ConcluirEtapaAsync(rh, casoUrl, "Receber documentos", comentario: "Tudo certo");
		concluir.Should().Contain("Tudo certo");

		// A etapa da TI abriu; a TI marca e conclui, e o caso termina.
		var daTi = await TextoAsync(await ti.GetAsync(casoUrl));
		daTi.Should().Contain("Concluir etapa");
		var final = await ConcluirEtapaAsync(ti, casoUrl, "Configurar acessos", comentario: null);

		final.Should().Contain("Concluído");
		final.Should().NotContain("Cancelar processo");
	}

	/// <summary>Marca todos os itens da etapa (um POST cada) e a conclui; devolve a página final.</summary>
	private static async Task<string> ConcluirEtapaAsync(HttpClient client, string casoUrl, string nomeDaEtapa, string? comentario)
	{
		var pagina = await TextoAsync(await client.GetAsync(casoUrl));
		var marcar = Regex.Matches(pagina, $"action=\"({Regex.Escape(casoUrl)}/etapas/[0-9a-f-]{{36}}/itens/\\d+)\"");
		marcar.Count.Should().BeGreaterThan(0, $"a etapa \"{nomeDaEtapa}\" deve mostrar os itens para marcar");

		foreach (Match match in marcar)
		{
			(await PostarAsync(client, casoUrl, match.Groups[1].Value, ("marcado", "true"))).StatusCode.Should().Be(HttpStatusCode.OK);
		}

		var etapaId = Regex.Match(marcar[0].Groups[1].Value, "/etapas/([0-9a-f-]{36})/").Groups[1].Value;
		var token = await TokenAsync(client, casoUrl);
		var conteudo = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };

		if (comentario is not null)
		{
			conteudo.Add(new StringContent(comentario), "comentario");
		}

		var concluida = await client.PostAsync($"{casoUrl}/etapas/{etapaId}/concluir", conteudo);
		concluida.StatusCode.Should().Be(HttpStatusCode.OK);

		return await TextoAsync(concluida);
	}

	[Fact]
	public async Task Caso_QuemNaoEnvolvido_404()
	{
		var casoId = await AbrirDiretoAsync("Caso reservado", Guid.NewGuid());

		(await CriarCliente(RoleEstranho).GetAsync($"/processos/casos/{casoId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await CriarCliente(RoleSemSetor).GetAsync($"/processos/casos/{casoId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await CriarCliente(RoleSemSetor).GetAsync($"/processos/casos/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task Caso_EscritorDeOutraEtapa_VeMasNaoAgeNaQueNaoESua()
	{
		var casoId = await AbrirDiretoAsync("Caso da TI olhando", Guid.NewGuid());
		var casoUrl = $"/processos/casos/{casoId}";
		var ti = CriarCliente(RoleTi);

		var resposta = await ti.GetAsync(casoUrl);
		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		var pagina = await TextoAsync(resposta);
		pagina.Should().Contain("Receber documentos").And.NotContain("Concluir etapa");
		pagina.Should().NotContain($"action=\"{casoUrl}/etapas/", "quem não age na etapa não tem formulário para marcar nem concluir");

		// Forçando o POST direto na etapa do RH, a TI é recusada e o item continua desmarcado.
		var etapaDoRh = await NoEscopoAsync(async sp =>
			(await sp.GetRequiredService<ObterCasoHandler>().HandleAsync(casoId, new QuemAge(Guid.NewGuid(), "x", new HashSet<Guid> { _rh }, new HashSet<Guid>(), false))).Value.Etapas[0].Id);
		var recusada = await PostarAsync(ti, $"/processos/abrir/{_modeloId}", $"{casoUrl}/etapas/{etapaDoRh}/itens/0", ("marcado", "true"));

		recusada.StatusCode.Should().Be(HttpStatusCode.OK);
		(await TextoAsync(recusada)).Should().Contain("Esta etapa pertence a outro setor.");

		var depois = await NoEscopoAsync(async sp =>
			(await sp.GetRequiredService<ObterCasoHandler>().HandleAsync(casoId, new QuemAge(Guid.NewGuid(), "x", new HashSet<Guid> { _rh }, new HashSet<Guid>(), false))).Value);
		depois.Etapas[0].Itens[0].Marcado.Should().BeFalse();
	}

	private static async Task<HttpResponseMessage> MarcarEmSegundoPlanoAsync(HttpClient client, string casoUrl, string acao, bool marcado)
	{
		var token = await TokenAsync(client, casoUrl);
		using var pedido = new HttpRequestMessage(HttpMethod.Post, acao)
		{
			Content = Form(("marcado", marcado ? "true" : "false"), ("__RequestVerificationToken", token)),
		};
		pedido.Headers.Add("X-Requested-With", "fetch");

		return await client.SendAsync(pedido);
	}

	[Fact]
	public async Task MarcarItem_EmSegundoPlano_RespondeSemRedirecionar_ComQuemMarcou()
	{
		var casoId = await AbrirDiretoAsync("Caso marcado sem recarregar", Guid.NewGuid());
		var casoUrl = $"/processos/casos/{casoId}";
		var rh = CriarCliente(RoleRh);
		var pagina = await TextoAsync(await rh.GetAsync(casoUrl));
		var acao = Regex.Match(pagina, $"action=\"({Regex.Escape(casoUrl)}/etapas/[0-9a-f-]{{36}}/itens/0)\"").Groups[1].Value;

		var resposta = await MarcarEmSegundoPlanoAsync(rh, casoUrl, acao, marcado: true);

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		resposta.RequestMessage!.RequestUri!.AbsolutePath.Should().Be(acao, "a resposta não redireciona para a página do caso");
		resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
		var json = await resposta.Content.ReadAsStringAsync();
		json.Should().Contain("\"marcado\":true").And.Contain("\"quem\":");

		var depois = await NoEscopoAsync(async sp =>
			(await sp.GetRequiredService<ObterCasoHandler>().HandleAsync(casoId, new QuemAge(Guid.NewGuid(), "x", new HashSet<Guid> { _rh }, new HashSet<Guid>(), false))).Value);
		depois.Etapas[0].Itens[0].Marcado.Should().BeTrue();
	}

	[Fact]
	public async Task MarcarItem_EmSegundoPlano_Recusado_DevolveAMensagem()
	{
		var casoId = await AbrirDiretoAsync("Caso de outro setor em segundo plano", Guid.NewGuid());
		var casoUrl = $"/processos/casos/{casoId}";
		var etapaDoRh = await NoEscopoAsync(async sp =>
			(await sp.GetRequiredService<ObterCasoHandler>().HandleAsync(casoId, new QuemAge(Guid.NewGuid(), "x", new HashSet<Guid> { _rh }, new HashSet<Guid>(), false))).Value.Etapas[0].Id);
		var ti = CriarCliente(RoleTi);

		var resposta = await MarcarEmSegundoPlanoAsync(ti, casoUrl, $"{casoUrl}/etapas/{etapaDoRh}/itens/0", marcado: true);

		resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
		(await resposta.Content.ReadAsStringAsync()).Should().Contain("Esta etapa pertence a outro setor.");
	}

	[Fact]
	public async Task Caso_ItensMarcaveis_TemOsGanchosDoScript()
	{
		var casoId = await AbrirDiretoAsync("Caso com ganchos", Guid.NewGuid());
		var pagina = await TextoAsync(await CriarCliente(RoleRh).GetAsync($"/processos/casos/{casoId}"));

		pagina.Should().Contain("data-processo-item").And.Contain("data-processo-pendentes").And.Contain("js/processos.js");
	}

	[Fact]
	public async Task Concluir_ComItemDesmarcado_MostraErro()
	{
		var casoId = await AbrirDiretoAsync("Caso com item pendente", Guid.NewGuid());
		var casoUrl = $"/processos/casos/{casoId}";
		var rh = CriarCliente(RoleRh);

		var pagina = await TextoAsync(await rh.GetAsync(casoUrl));
		pagina.Should().Contain("Marque todos os itens para concluir.");
		var etapaId = Regex.Match(pagina, "/etapas/([0-9a-f-]{36})/").Groups[1].Value;

		var token = await TokenAsync(rh, casoUrl);
		var resposta = await rh.PostAsync(
			$"{casoUrl}/etapas/{etapaId}/concluir",
			new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } });

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await TextoAsync(resposta)).Should().Contain("Marque todos os itens da etapa antes de concluí-la.");
	}

	[Fact]
	public async Task Cancelar_PorQuemAbriu()
	{
		var usuario = Guid.NewGuid();
		var casoId = await AbrirDiretoAsync("Caso a cancelar", usuario);
		var casoUrl = $"/processos/casos/{casoId}";
		var quemAbriu = CriarCliente(RoleSemSetor, usuario);

		var pagina = await TextoAsync(await quemAbriu.GetAsync(casoUrl));
		pagina.Should().Contain("data-confirmar=\"Cancelar este processo? As etapas não concluídas serão canceladas.\"");

		var resposta = await PostarAsync(quemAbriu, casoUrl, $"{casoUrl}/cancelar", ("motivo", "Aberto por engano"));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		var depois = await TextoAsync(resposta);
		depois.Should().Contain("Cancelado").And.Contain("Aberto por engano");
		depois.Should().NotContain("Cancelar processo");
	}

	[Fact]
	public async Task Cancelar_QuemSoVe_NaoPode()
	{
		var casoId = await AbrirDiretoAsync("Caso que a TI nao cancela", Guid.NewGuid());
		var casoUrl = $"/processos/casos/{casoId}";
		var ti = CriarCliente(RoleTi);

		(await TextoAsync(await ti.GetAsync(casoUrl))).Should().NotContain("Cancelar processo");

		var resposta = await PostarAsync(ti, $"/processos/abrir/{_modeloId}", $"{casoUrl}/cancelar", ("motivo", "Quero cancelar"));

		(await TextoAsync(resposta)).Should().NotContain("Quero cancelar");
		(await TextoAsync(await ti.GetAsync(casoUrl))).Should().NotContain("Cancelado");
	}

	[Fact]
	public async Task Comentar_AparecePassandoPeloCaso()
	{
		var usuario = Guid.NewGuid();
		var casoId = await AbrirDiretoAsync("Caso comentado", usuario);
		var casoUrl = $"/processos/casos/{casoId}";
		var cliente = CriarCliente(RoleSemSetor, usuario);
		var token = await TokenAsync(cliente, casoUrl);

		var resposta = await cliente.PostAsync(
			$"{casoUrl}/comentar",
			new MultipartFormDataContent { { new StringContent("Combinado com o RH"), "texto" }, { new StringContent(token), "__RequestVerificationToken" } });

		(await TextoAsync(resposta)).Should().Contain("Combinado com o RH");
	}

	[Fact]
	public async Task Anexo_DownloadSoParaQuemVe()
	{
		var usuario = Guid.NewGuid();
		var quemAbriu = CriarCliente(RoleSemSetor, usuario);
		var abrirUrl = $"/processos/abrir/{_modeloId}";
		var token = await TokenAsync(quemAbriu, abrirUrl);
		var arquivo = new ByteArrayContent(Encoding.UTF8.GetBytes("conteúdo do combinado"));
		arquivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");

		var aberto = await quemAbriu.PostAsync(abrirUrl, new MultipartFormDataContent
		{
			{ new StringContent("Caso com anexo"), "titulo" },
			{ new StringContent(token), "__RequestVerificationToken" },
			{ arquivo, "anexos", "combinado.txt" },
		});

		aberto.StatusCode.Should().Be(HttpStatusCode.OK);
		var casoUrl = aberto.RequestMessage!.RequestUri!.AbsolutePath;
		var pagina = await TextoAsync(aberto);
		pagina.Should().Contain("combinado.txt");
		var link = AnexoNaPagina().Match(pagina);
		link.Success.Should().BeTrue();
		var anexoUrl = link.Value;

		var baixado = await quemAbriu.GetAsync(anexoUrl);
		baixado.StatusCode.Should().Be(HttpStatusCode.OK);
		baixado.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
		(await baixado.Content.ReadAsStringAsync()).Should().Be("conteúdo do combinado");

		// Setor do caso baixa; quem não tem relação recebe 404.
		(await CriarCliente(RoleRh).GetAsync(anexoUrl)).StatusCode.Should().Be(HttpStatusCode.OK);
		(await CriarCliente(RoleEstranho).GetAsync(anexoUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await CriarCliente(RoleRh).GetAsync($"{casoUrl}/anexos/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task Abrir_SemTitulo_VoltaComErro_ModeloDeOutroSetorQueNaoAbre_404()
	{
		var cliente = CriarCliente(RoleSemSetor);
		var abrirUrl = $"/processos/abrir/{_modeloId}";
		var token = await TokenAsync(cliente, abrirUrl);

		var resposta = await cliente.PostAsync(abrirUrl, new MultipartFormDataContent
		{
			{ new StringContent("  "), "titulo" },
			{ new StringContent(token), "__RequestVerificationToken" },
		});

		(await TextoAsync(resposta)).Should().Contain("O título do caso é obrigatório.");
		(await cliente.GetAsync($"/processos/abrir/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Telas_SemEstiloNemScriptEmbutido(string tema)
	{
		var usuario = Guid.NewGuid();
		var casoId = await AbrirDiretoAsync("Caso para o CSP", usuario);
		var rh = CriarCliente(RoleRh, usuario, tema);

		foreach (var url in new[] { "/processos", $"/processos/abrir/{_modeloId}", $"/processos/casos/{casoId}" })
		{
			var resposta = await rh.GetAsync(url);
			resposta.StatusCode.Should().Be(HttpStatusCode.OK, url);
			var html = await resposta.Content.ReadAsStringAsync();

			AtributoStyle().IsMatch(html).Should().BeFalse($"{url} não pode ter style=\"\"");
			ScriptInline().IsMatch(html).Should().BeFalse($"{url} não pode ter <script> embutido");
			ManipuladorInline().IsMatch(html).Should().BeFalse($"{url} não pode ter onclick e afins");
		}
	}

	[Fact]
	public async Task Menu_MostraProcessosComContagem()
	{
		await AbrirDiretoAsync("Caso na fila do RH", Guid.NewGuid());

		var html = await TextoAsync(await CriarCliente(RoleRh).GetAsync("/processos"));

		html.Should().Contain("sc-nav__contagem").And.Contain("pendentes");
		(await TextoAsync(await CriarCliente(RoleSemSetor).GetAsync("/processos"))).Should().NotContain("sc-nav__contagem");
	}
}
