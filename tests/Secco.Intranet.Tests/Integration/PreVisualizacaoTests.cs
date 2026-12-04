using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Tests.Integration.Exportacao;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Secco.SharedKernel.Results;
using Xunit;
using static Secco.Intranet.Tests.Support.AuxiliaresDeHttp;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// "Acessar como" pela web: o modo é gravado direto pelo repositório (o início tem teste próprio) e
/// as requisições chegam como <c>intranet-admin</c>; o middleware troca os perfis pelos do alvo.
/// </summary>
public class PreVisualizacaoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private sealed class TrilhaAceitaFalsa : ITrilhaObrigatoria
	{
		public Task<Result> RegistrarAsync(RegistroDeAuditoria registro, CancellationToken cancellationToken = default) =>
			Task.FromResult(Result.Success());
	}

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync()
	{
		factory.GestaoDeAcesso = null;
		factory.TrilhaObrigatoria = null;

		return Task.CompletedTask;
	}

	private HttpClient CriarCliente(Guid sub)
	{
		var client = factory.CreateClient(new() { AllowAutoRedirect = false });
		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, "intranet-admin");
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.HeaderUsuario, sub.ToString());

		return client;
	}

	private async Task GravarAsync(Guid sub, Guid alvo, string[] perfis, DateTimeOffset agora)
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);
		await escopo.ServiceProvider.GetRequiredService<IPreVisualizacaoRepository>()
			.SubstituirAsync(PreVisualizacao.Iniciar(sub.ToString(), alvo, "Alvo", perfis, null, agora));
	}

	private async Task<bool> ExisteAsync(Guid sub)
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return await escopo.ServiceProvider.GetRequiredService<IPreVisualizacaoRepository>().ObterDeAsync(sub.ToString()) is not null;
	}

	private async Task<(HttpClient Client, Guid Sub, Guid Alvo)> NoModoAsync(params string[] perfisDoAlvo)
	{
		var sub = Guid.NewGuid();
		var alvo = Guid.NewGuid();
		await GravarAsync(sub, alvo, perfisDoAlvo.Length == 0 ? ["tenant-member"] : perfisDoAlvo, DateTimeOffset.UtcNow);

		return (CriarCliente(sub), sub, alvo);
	}

	[Fact]
	public async Task Mural_NoModo_NaoMostraOItemAcesso()
	{
		var (client, _, _) = await NoModoAsync();
		var semModo = await CriarCliente(Guid.NewGuid()).GetStringAsync("/");

		semModo.Should().Contain("href=\"/acesso\"", "sem o modo, o intranet-admin vê o item");

		var resposta = await client.GetAsync("/");

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await resposta.Content.ReadAsStringAsync()).Should().NotContain("href=\"/acesso\"");
	}

	[Fact]
	public async Task Acesso_NoModo_403()
	{
		var (client, _, _) = await NoModoAsync();

		var resposta = await client.GetAsync("/Acesso");

		resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
	}

	[Fact]
	public async Task Post_NoModoSemTokenAntifalsificacao_403()
	{
		var (client, _, _) = await NoModoAsync("intranet-admin");

		foreach (var rota in new[] { "/Acesso/CriarPerfil", "/Setores/Create" })
		{
			var resposta = await client.PostAsync(rota, Form(("nome", "x")));

			resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, rota);
			Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("só leitura", rota);
		}
	}

	[Fact]
	public async Task Download_NoModo_403()
	{
		var (client, _, _) = await NoModoAsync("intranet-admin");

		var resposta = await client.GetAsync($"/documentos/{Guid.NewGuid()}/download");

		resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		Decodificar(await resposta.Content.ReadAsStringAsync()).Should().Contain("só leitura");
	}

	[Fact]
	public async Task Exportacao_NoModo_403()
	{
		var (client, _, _) = await NoModoAsync("intranet-admin");

		var resposta = await client.PostAsync(ExportacaoDeTesteController.Caminho, Form(("formato", "xlsx"), ("filtro", "outubro")));

		resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
	}

	[Fact]
	public async Task Sair_NoModo_ApagaALinhaEVoltaAoDetalhe()
	{
		var (client, sub, alvo) = await NoModoAsync();
		// Com o modo ligado o detalhe do usuário é 403: o token vem da rota de teste, que é um GET liberado.
		var token = await client.GetStringAsync(ExportacaoDeTesteController.Caminho);

		var resposta = await client.PostAsync("/PreVisualizacao/Sair", Form(("__RequestVerificationToken", token)));

		resposta.StatusCode.Should().Be(HttpStatusCode.Redirect);
		resposta.Headers.Location!.OriginalString.Should().Be($"/Acesso/Usuario/{alvo}");
		(await ExisteAsync(sub)).Should().BeFalse();
		(await client.GetAsync("/Acesso")).StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task LinhaVencida_Ignorada()
	{
		var sub = Guid.NewGuid();
		await GravarAsync(sub, Guid.NewGuid(), ["tenant-member"], DateTimeOffset.UtcNow.AddHours(-2));
		var client = CriarCliente(sub);

		(await client.GetAsync("/Acesso")).StatusCode.Should().Be(HttpStatusCode.OK);
		(await ExisteAsync(sub)).Should().BeFalse();
	}

	[Fact]
	public async Task PreVisualizar_ComIntranetAdmin_GravaERedirecionaAoMural()
	{
		var sub = Guid.NewGuid();
		var alvo = Guid.NewGuid();
		factory.TrilhaObrigatoria = new TrilhaAceitaFalsa();
		factory.GestaoDeAcesso = new GestaoDeAcessoFalsa().ComUsuario(alvo, "alvo@exemplo.com", SituacaoDoUsuario.Ativo, "financeiro-user");
		var client = CriarCliente(sub);
		var token = await TokenAsync(client, $"/Acesso/Usuario/{alvo}");

		var resposta = await client.PostAsync($"/Acesso/PreVisualizar/{alvo}", Form(("__RequestVerificationToken", token)));

		resposta.StatusCode.Should().Be(HttpStatusCode.Redirect);
		resposta.Headers.Location!.OriginalString.Should().Be("/");
		(await ExisteAsync(sub)).Should().BeTrue();
	}

	[Fact]
	public async Task Detalhe_DaPropriaConta_NaoOfereceOBotao()
	{
		var sub = Guid.NewGuid();
		factory.GestaoDeAcesso = new GestaoDeAcessoFalsa().ComUsuario(sub, "eu@exemplo.com");

		var html = await CriarCliente(sub).GetStringAsync($"/Acesso/Usuario/{sub}");

		html.Should().NotContain("Ver como esta pessoa");
	}
}
