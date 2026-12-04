using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Todo tema que existe em <c>src/Secco.Intranet.Themes.*</c> precisa ser carregado pela Web e
/// renderizar a inicial com o próprio layout (ADR-0020).
/// </summary>
public class TemaInstaladoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void TemaDaPasta_ECarregadoPelaWeb(string tema)
	{
		var partes = factory.Services.GetRequiredService<ApplicationPartManager>()
			.ApplicationParts.Select(parte => parte.Name);

		partes.Should().Contain($"Secco.Intranet.Themes.{tema}", "a referência por curinga precisa trazer o tema para a Web");
	}

	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public async Task TemaAtivo_RenderizaAInicialComOProprioLayout(string tema)
	{
		using var cliente = factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", tema)).CreateClient();

		var resposta = await cliente.GetAsync("/");
		var html = await resposta.Content.ReadAsStringAsync();

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain($"_content/Secco.Intranet.Themes.{tema}/", "o layout precisa vir da RCL do tema ativo");
	}

	private static IEnumerable<string> Mensagens(Exception excecao)
	{
		for (var atual = excecao; atual is not null; atual = atual.InnerException)
		{
			yield return atual.Message;
		}
	}

	[Theory]
	[InlineData("Acme")]
	[InlineData("vertical")]
	public void TemaNaoInstalado_NaoSobe_EListaOsTemasEncontrados(string nome)
	{
		using var invalida = factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", nome));

		var subir = () => invalida.CreateClient();

		var excecao = subir.Should().Throw<Exception>().Which;
		var mensagens = Mensagens(excecao).ToList();
		mensagens.Should().Contain(m => m.Contains($"O tema '{nome}' não está instalado.", StringComparison.Ordinal));
		mensagens.Should().Contain(m => m.Contains("Horizontal, Vertical", StringComparison.Ordinal));
		mensagens.Should().Contain(m => m.Contains($"src/Secco.Intranet.Themes.{nome}", StringComparison.Ordinal));
		excecao.Should().Match<Exception>(e => e is OptionsValidationException || e.InnerException is OptionsValidationException);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public async Task NomeVazio_UsaOTemaPadrao(string nome)
	{
		using var cliente = factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", nome)).CreateClient();

		var html = await cliente.GetStringAsync("/");

		html.Should().Contain("_content/Secco.Intranet.Themes.Vertical/");
	}
}
