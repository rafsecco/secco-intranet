using System.Net;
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
/// As telas dos modelos de processo em <c>/{setor}/processos</c> sobre o host completo: quem lê vê,
/// quem escreve edita, recurso desligado e outro setor respondem 404.
/// </summary>
public partial class ProcessosDoSetorTelasTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private static readonly QuemAge Administrador =
		new(Guid.NewGuid(), "Admin Teste", new HashSet<Guid>(), new HashSet<Guid>(), true);

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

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

	private HttpClient CriarCliente(string role, string tema = "Vertical")
	{
		var client = factory
			.WithWebHostBuilder(builder => builder.UseSetting("Intranet:Theme:Nome", tema))
			.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, role);
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.HeaderUsuario, Guid.NewGuid().ToString());

		return client;
	}

	private HttpClient CriarClienteAdmin(string tema = "Vertical") => CriarCliente("intranet-admin", tema);

	/// <summary>Cliente cuja única Role tem as permissões pedidas; Role nova a cada chamada (o resolvedor guarda por role).</summary>
	private HttpClient CriarClienteComPermissoes(params (string Slug, string Acao)[] permissoes)
	{
		var role = $"papel-{Guid.NewGuid():N}";
		var resolvedor = new PermissionResolverDeTeste();

		foreach (var (slug, acao) in permissoes)
		{
			resolvedor.ComPermissao(role, acao == "read" ? IntranetPermissoes.Setor.Read(slug) : IntranetPermissoes.Setor.Write(slug));
		}

		factory.ResolvedorDePermissoes = resolvedor;

		return CriarCliente(role);
	}

	private async Task<string> NovoSetorAsync(bool comProcessos = true)
	{
		var slug = $"prc-{Guid.NewGuid():N}"[..20];

		using var escopo = factory.Services.CreateScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		var criado = await escopo.ServiceProvider
			.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug, HabilitarProcessos: comProcessos));

		criado.IsSuccess.Should().BeTrue();

		return slug;
	}

	private async Task<T> NoEscopoAsync<T>(string slug, Func<IServiceProvider, SetorDto, Task<T>> acao)
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		var setor = await escopo.ServiceProvider.GetRequiredService<GetSetorBySlugHandler>().HandleAsync(slug);

		return await acao(escopo.ServiceProvider, setor.Value);
	}

	private Task<Guid> CriarModeloAsync(string slug, string nome, QuemPodeAbrir quemPodeAbrir = QuemPodeAbrir.QualquerPessoa) =>
		NoEscopoAsync(slug, async (sp, setor) =>
			(await sp.GetRequiredService<CriarModeloHandler>().HandleAsync(
				new SalvarModeloCommand(null, setor.Id, nome, null, quemPodeAbrir, Administrador))).Value);

	private Task<Guid> CriarEtapaAsync(string slug, Guid modeloId, string nome, IReadOnlyList<Guid>? dependencias = null) =>
		NoEscopoAsync(slug, async (sp, setor) =>
		{
			var criada = await sp.GetRequiredService<SalvarEtapaDoModeloHandler>().HandleAsync(
				new SalvarEtapaCommand(setor.Id, modeloId, null, nome, setor.Id, 3, null, [], dependencias, Administrador));

			criada.IsSuccess.Should().BeTrue();

			return criada.Value;
		});

	private Task<ModeloDto> ObterAsync(string slug, Guid modeloId) =>
		NoEscopoAsync(slug, async (sp, setor) =>
			(await sp.GetRequiredService<ObterModeloHandler>().HandleAsync(setor.Id, modeloId, Administrador)).Value);

	private static async Task<HttpResponseMessage> PostarAsync(HttpClient client, string paginaDoToken, string url, params (string Chave, string Valor)[] campos)
	{
		var token = await TokenAsync(client, paginaDoToken);

		return await client.PostAsync(url, Form([.. campos, ("__RequestVerificationToken", token)]));
	}

	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Menu_DoSetorComProcessos_TemOLinkParaOsModelos(string tema)
	{
		var slug = await NovoSetorAsync();

		var html = Decodificar(await CriarClienteAdmin(tema).GetStringAsync("/"));

		html.Should().Contain($"href=\"/{slug}/processos\"", "o item Processos do setor aparece no menu");
	}

	[Fact]
	public async Task Lista_LeitorVeSemNovoModelo_EscritorVeNovo()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Admissão de pessoas");
		await CriarEtapaAsync(slug, modeloId, "Receber documentos");

		var leitor = CriarClienteComPermissoes((slug, "read"));
		var htmlDoLeitor = Decodificar(await leitor.GetStringAsync($"/{slug}/processos"));

		htmlDoLeitor.Should().Contain("Admissão de pessoas");
		htmlDoLeitor.Should().Contain($"/processos/abrir/{modeloId}");
		htmlDoLeitor.Should().NotContain($"/{slug}/processos/novo");

		var htmlDoEscritor = Decodificar(await CriarClienteAdmin().GetStringAsync($"/{slug}/processos"));

		htmlDoEscritor.Should().Contain($"/{slug}/processos/novo");
		htmlDoEscritor.Should().Contain("Admissão de pessoas");
	}

	[Fact]
	public async Task Leitor_VeODetalheSemBotoesDeEdicao_ENaoEscreve()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Reembolso");
		var etapaId = await CriarEtapaAsync(slug, modeloId, "Conferir nota");
		var leitor = CriarClienteComPermissoes((slug, "read"));

		var resposta = await leitor.GetAsync($"/{slug}/processos/{modeloId}");
		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		var html = Decodificar(await resposta.Content.ReadAsStringAsync());

		html.Should().Contain("Conferir nota").And.NotContain("/etapas/nova").And.NotContain("/editar").And.NotContain("/excluir");
		(await leitor.GetAsync($"/{slug}/processos/{modeloId}/editar")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await leitor.GetAsync($"/{slug}/processos/{modeloId}/etapas/nova")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await leitor.GetAsync($"/{slug}/processos/{modeloId}/etapas/{etapaId}/editar")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task RecursoDesligado_404()
	{
		var slug = await NovoSetorAsync(comProcessos: false);
		var admin = CriarClienteAdmin();

		(await admin.GetAsync($"/{slug}/processos")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await admin.GetAsync($"/{slug}/processos/novo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await admin.GetAsync($"/{slug}/processos/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task CriarModeloEEtapas_PelaTela()
	{
		var slug = await NovoSetorAsync();
		var admin = CriarClienteAdmin();
		var setorId = await NoEscopoAsync(slug, (_, setor) => Task.FromResult(setor.Id));

		var criado = await PostarAsync(admin, $"/{slug}/processos/novo", $"/{slug}/processos/novo",
			("Form.Nome", "Compra de equipamento"), ("Form.Descricao", "Do pedido à entrega."), ("Form.QuemPodeAbrir", "SetorDono"));
		criado.StatusCode.Should().Be(HttpStatusCode.OK);

		var modelo = await NoEscopoAsync(slug, async (sp, setor) =>
			(await sp.GetRequiredService<ListarModelosDoSetorHandler>().HandleAsync(setor.Id, Administrador)).Single(m => m.Nome == "Compra de equipamento"));

		modelo.QuemPodeAbrir.Should().Be(QuemPodeAbrir.SetorDono);

		var primeira = await PostarAsync(admin, $"/{slug}/processos/{modelo.Id}/etapas/nova", $"/{slug}/processos/{modelo.Id}/etapas/nova",
			("Form.Nome", "Cotar"), ("Form.SetorResponsavelId", setorId.ToString()), ("Form.PrazoEmDias", "2"),
			("Form.Instrucoes", "Peça **três** preços."), ("Form.Itens", "Fornecedor A\r\n\r\n  \r\nFornecedor B\r\n"));
		primeira.StatusCode.Should().Be(HttpStatusCode.OK);

		var depoisDaPrimeira = await ObterAsync(slug, modelo.Id);
		var cotar = depoisDaPrimeira.Etapas.Single();

		cotar.Itens.Should().Equal("Fornecedor A", "Fornecedor B");
		cotar.PrazoEmDias.Should().Be(2);

		var segunda = await PostarAsync(admin, $"/{slug}/processos/{modelo.Id}/etapas/nova", $"/{slug}/processos/{modelo.Id}/etapas/nova",
			("Form.Nome", "Aprovar"), ("Form.SetorResponsavelId", setorId.ToString()), ("Form.PrazoEmDias", "1"),
			("Form.Dependencias", cotar.Id.ToString()));
		segunda.StatusCode.Should().Be(HttpStatusCode.OK);

		var final = await ObterAsync(slug, modelo.Id);

		final.Etapas.Select(e => e.Nome).Should().Equal("Cotar", "Aprovar");
		final.Etapas[1].Dependencias.Should().Equal(cotar.Id);

		var html = Decodificar(await admin.GetStringAsync($"/{slug}/processos/{modelo.Id}"));

		html.Should().Contain("Cotar").And.Contain("Aprovar").And.Contain("<strong>três</strong>");
	}

	[Fact]
	public async Task EtapaNova_SemNome_VoltaComErroSemPerderOQueFoiDigitado()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Com erro");
		var setorId = await NoEscopoAsync(slug, (_, setor) => Task.FromResult(setor.Id));

		var resposta = await PostarAsync(CriarClienteAdmin(), $"/{slug}/processos/{modeloId}/etapas/nova", $"/{slug}/processos/{modeloId}/etapas/nova",
			("Form.Nome", ""), ("Form.SetorResponsavelId", setorId.ToString()), ("Form.PrazoEmDias", "4"), ("Form.Itens", "Item que fica"));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("Item que fica");
		(await ObterAsync(slug, modeloId)).Etapas.Should().BeEmpty();
	}

	[Fact]
	public async Task EtapaNova_JaVemComAAnteriorMarcada()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Fluxo de três");
		var a = await CriarEtapaAsync(slug, modeloId, "Primeira");
		var b = await CriarEtapaAsync(slug, modeloId, "Segunda", [a]);

		var html = await CriarClienteAdmin().GetStringAsync($"/{slug}/processos/{modeloId}/etapas/nova");

		CaixaDeDependencia(html, a).Should().NotBeNull().And.NotContain("checked");
		CaixaDeDependencia(html, b).Should().NotBeNull().And.Contain("checked");
	}

	[Fact]
	public async Task EtapaEditada_MantemAsDependenciasEscolhidas()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Edição");
		var a = await CriarEtapaAsync(slug, modeloId, "Primeira");
		var b = await CriarEtapaAsync(slug, modeloId, "Segunda", [a]);
		var c = await CriarEtapaAsync(slug, modeloId, "Terceira", [a]);

		var html = await CriarClienteAdmin().GetStringAsync($"/{slug}/processos/{modeloId}/etapas/{c}/editar");

		CaixaDeDependencia(html, a).Should().Contain("checked");
		CaixaDeDependencia(html, b).Should().NotBeNull().And.NotContain("checked");
		CaixaDeDependencia(html, c).Should().BeNull("a etapa não depende de si mesma");
	}

	private static string? CaixaDeDependencia(string html, Guid etapaId) =>
		Regex.Matches(html, "<input[^>]*>")
			.Select(m => m.Value)
			.FirstOrDefault(tag => tag.Contains("Form.Dependencias") && tag.Contains(etapaId.ToString(), StringComparison.OrdinalIgnoreCase));

	[Fact]
	public async Task MoverEtapa_QueRetiraDependencia_AvisaNaTela()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Ordem");
		var a = await CriarEtapaAsync(slug, modeloId, "Abrir");
		await CriarEtapaAsync(slug, modeloId, "Conferir", [a]);
		var admin = CriarClienteAdmin();

		var resposta = await PostarAsync(admin, $"/{slug}/processos/{modeloId}", $"/{slug}/processos/{modeloId}/etapas/{a}/mover", ("direcao", "descer"));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("A etapa Conferir perdeu dependências; confira.");
		(await ObterAsync(slug, modeloId)).Etapas.Select(e => e.Nome).Should().Equal("Conferir", "Abrir");
	}

	[Fact]
	public async Task ExcluirEtapa_QueRetiraDependencias_ListaOsNomes()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Exclusão de etapa");
		var a = await CriarEtapaAsync(slug, modeloId, "Origem");
		await CriarEtapaAsync(slug, modeloId, "Beta", [a]);
		await CriarEtapaAsync(slug, modeloId, "Gama", [a]);

		var resposta = await PostarAsync(CriarClienteAdmin(), $"/{slug}/processos/{modeloId}", $"/{slug}/processos/{modeloId}/etapas/{a}/excluir");

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("As etapas Beta e Gama perderam dependências; confira.");
	}

	[Fact]
	public async Task Excluir_ModeloComCaso_MostraOrientacao()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Com caso");
		await CriarEtapaAsync(slug, modeloId, "Única");

		await NoEscopoAsync(slug, async (sp, _) =>
		{
			var aberto = await sp.GetRequiredService<AbrirCasoHandler>().HandleAsync(
				new AbrirCasoCommand(modeloId, "Caso de teste", null, [], Administrador));
			aberto.IsSuccess.Should().BeTrue();

			return 0;
		});

		var resposta = await PostarAsync(CriarClienteAdmin(), $"/{slug}/processos/{modeloId}", $"/{slug}/processos/{modeloId}/excluir");

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("Este modelo já tem casos. Desative-o em vez de excluir.");
		(await ObterAsync(slug, modeloId)).Nome.Should().Be("Com caso");
	}

	[Fact]
	public async Task Desativar_EAtivar_PelaTela()
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Liga e desliga");
		var admin = CriarClienteAdmin();

		(await PostarAsync(admin, $"/{slug}/processos/{modeloId}", $"/{slug}/processos/{modeloId}/desativar")).StatusCode.Should().Be(HttpStatusCode.OK);
		(await ObterAsync(slug, modeloId)).Ativo.Should().BeFalse();

		(await PostarAsync(admin, $"/{slug}/processos/{modeloId}", $"/{slug}/processos/{modeloId}/ativar")).StatusCode.Should().Be(HttpStatusCode.OK);
		(await ObterAsync(slug, modeloId)).Ativo.Should().BeTrue();
	}

	[Fact]
	public async Task OutroSetor_EditarModelo_404()
	{
		var dono = await NovoSetorAsync();
		var outro = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(dono, "Do dono");
		var admin = CriarClienteAdmin();

		(await admin.GetAsync($"/{outro}/processos/{modeloId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await admin.GetAsync($"/{outro}/processos/{modeloId}/editar")).StatusCode.Should().Be(HttpStatusCode.NotFound);

		var token = await TokenAsync(admin, $"/{outro}/processos/novo");
		var post = await admin.PostAsync($"/{outro}/processos/{modeloId}/editar", Form(
			("Form.Nome", "Sequestrado"), ("Form.QuemPodeAbrir", "SetorDono"), ("__RequestVerificationToken", token)));

		post.StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await ObterAsync(dono, modeloId)).Nome.Should().Be("Do dono");
	}

	[Fact]
	public async Task SemAutenticar_NaoEscreve()
	{
		var slug = await NovoSetorAsync();
		var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());

		(await client.GetAsync($"/{slug}/processos/novo")).StatusCode.Should().NotBe(HttpStatusCode.OK);
	}

	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Telas_SemEstiloNemScriptEmbutido(string tema)
	{
		var slug = await NovoSetorAsync();
		var modeloId = await CriarModeloAsync(slug, "Tela segura");
		var a = await CriarEtapaAsync(slug, modeloId, "Primeira");
		await CriarEtapaAsync(slug, modeloId, "Segunda", [a]);
		var admin = CriarClienteAdmin(tema);

		foreach (var caminho in new[]
		{
			$"/{slug}/processos",
			$"/{slug}/processos/novo",
			$"/{slug}/processos/{modeloId}",
			$"/{slug}/processos/{modeloId}/editar",
			$"/{slug}/processos/{modeloId}/etapas/nova",
			$"/{slug}/processos/{modeloId}/etapas/{a}/editar",
		})
		{
			var resposta = await admin.GetAsync(caminho);
			resposta.StatusCode.Should().Be(HttpStatusCode.OK, $"{caminho} no tema {tema} precisa abrir");
			var html = await resposta.Content.ReadAsStringAsync();

			AtributoStyle().Matches(html).Should().BeEmpty($"{caminho} no tema {tema} não pode ter atributo style");
			ScriptInline().Matches(html).Should().BeEmpty($"{caminho} no tema {tema} não pode ter script sem src");
			ManipuladorInline().Matches(html).Should().BeEmpty($"{caminho} no tema {tema} não pode ter manipulador inline");
		}
	}
}
