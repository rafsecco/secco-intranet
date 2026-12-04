using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>A faixa do modo "acessar como" nos dois temas oficiais: aparece só no modo, com o essencial para sair dele.</summary>
public class PreVisualizacaoFaixaTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private const string Marcador = "sc-pre-visualizacao";

	public static TheoryData<string> Temas => new() { "Vertical", "Horizontal" };

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private HttpClient CriarCliente(string tema, Guid sub)
	{
		var client = factory
			.WithWebHostBuilder(builder => builder.UseSetting("Intranet:Theme:Nome", tema))
			.CreateClient(new() { AllowAutoRedirect = false });

		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, "intranet-admin");
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.HeaderUsuario, sub.ToString());

		return client;
	}

	private async Task LigarAsync(Guid sub, string rotulo, string[] perfis, string? aviso)
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);
		await escopo.ServiceProvider.GetRequiredService<IPreVisualizacaoRepository>()
			.SubstituirAsync(PreVisualizacao.Iniciar(sub.ToString(), Guid.NewGuid(), rotulo, perfis, aviso, DateTimeOffset.UtcNow));
	}

	[Theory]
	[MemberData(nameof(Temas))]
	public async Task Mural_NoModo_MostraAFaixaComRotuloPerfisEBotaoDeSair(string tema)
	{
		var sub = Guid.NewGuid();
		await LigarAsync(sub, "Maria Souza", ["financeiro-user", "rh-admin"], null);

		var resposta = await CriarCliente(tema, sub).GetAsync("/");

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		var html = WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync());
		html.Should().Contain(Marcador);
		html.Should().Contain("Maria Souza").And.Contain("financeiro-user").And.Contain("rh-admin");
		html.Should().Contain("action=\"/PreVisualizacao/Sair\"");
		html.Should().Contain("Sair da pré-visualização");
	}

	[Theory]
	[MemberData(nameof(Temas))]
	public async Task Mural_NoModoComContaDesativada_MostraOAviso(string tema)
	{
		var sub = Guid.NewGuid();
		await LigarAsync(sub, "Maria Souza", ["financeiro-user"], "A conta está desativada.");

		var html = WebUtility.HtmlDecode(await CriarCliente(tema, sub).GetStringAsync("/"));

		html.Should().Contain("A conta está desativada.");
	}

	[Theory]
	[MemberData(nameof(Temas))]
	public async Task Mural_ForaDoModo_SemFaixa(string tema)
	{
		var html = await CriarCliente(tema, Guid.NewGuid()).GetStringAsync("/");

		html.Should().NotContain(Marcador);
	}
}
