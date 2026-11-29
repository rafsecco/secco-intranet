using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Playwright;
using Secco.Intranet.Domain.Publicacoes;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Secco.Intranet.Tests.Ui;

/// <summary>
/// A votação num navegador de verdade, nos dois temas: votar e trocar o voto na aberta, o voto registrado
/// na secreta, os campos do formulário que aparecem com o tipo Votação, o cartão no celular sem rolagem
/// horizontal e a CSP. Os testes que votam criam a própria votação (a fixture é compartilhada).
/// </summary>
public class VotacaoTelaTests(TelaFixture f) : IClassFixture<TelaFixture>
{
	private static async Task<bool> TransbordaAsync(IPage pagina) =>
		await pagina.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

	private static Regex DetalheDe(Guid id) => new($"/publicacoes/{id}(#.*)?$", RegexOptions.IgnoreCase);

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Aberta_VotarVerContagemETrocar(string tema)
	{
		var (id, titulo) = await f.NovaVotacaoAsync(secreta: false);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}");
		await Expect(pagina.GetByText(titulo).First).ToBeVisibleAsync();
		var bloco = pagina.Locator(".sc-votacao");
		await Expect(bloco.GetByText("Votação · Aberta")).ToBeVisibleAsync();

		await bloco.GetByLabel("Segunda").CheckAsync();
		await bloco.GetByRole(AriaRole.Button, new() { Name = "Votar", Exact = true }).ClickAsync();

		await Expect(pagina).ToHaveURLAsync(DetalheDe(id));
		await Expect(pagina.GetByText("Voto registrado.")).ToBeVisibleAsync();
		await Expect(bloco.GetByText("1 voto", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(bloco.GetByLabel("Segunda")).ToBeCheckedAsync();
		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Segunda" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("1");

		await bloco.GetByLabel("Terça").CheckAsync();
		await bloco.GetByRole(AriaRole.Button, new() { Name = "Trocar voto", Exact = true }).ClickAsync();

		await Expect(pagina).ToHaveURLAsync(DetalheDe(id));
		await Expect(bloco.GetByLabel("Terça")).ToBeCheckedAsync();
		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Segunda" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("0");
		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Terça" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("1");
		await Expect(bloco.GetByText("1 voto", new() { Exact = true })).ToBeVisibleAsync();
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Secreta_VotarVerRegistrado(string tema)
	{
		var (id, _) = await f.NovaVotacaoAsync(secreta: true);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}");
		var bloco = pagina.Locator(".sc-votacao");
		await Expect(bloco.GetByText("Votação · Secreta")).ToBeVisibleAsync();
		await Expect(bloco.GetByText("Ninguém vai saber em quem você votou", new() { Exact = false })).ToBeVisibleAsync();

		await bloco.GetByLabel("Quarta").CheckAsync();
		await bloco.GetByRole(AriaRole.Button, new() { Name = "Votar", Exact = true }).ClickAsync();

		await Expect(pagina).ToHaveURLAsync(DetalheDe(id));
		await Expect(bloco.GetByText("Seu voto foi registrado")).ToBeVisibleAsync();
		await Expect(bloco.GetByRole(AriaRole.Button, new() { Name = "Votar" })).ToHaveCountAsync(0);
		await Expect(bloco.GetByRole(AriaRole.Button, new() { Name = "Trocar voto" })).ToHaveCountAsync(0);
		await Expect(bloco.Locator(".sc-votacao__contagem")).ToHaveCountAsync(0);
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Formulario_TipoVotacao_MostraOsCampos(string tema)
	{
		var pagina = await f.AbrirMuralAsync(tema, $"/{f.SlugDoSetorRh}/avisos");
		var tipo = pagina.Locator("select[name='Form.Tipo']");
		var visibilidade = pagina.Locator("select[name='Form.Visibilidade']");
		var campos = pagina.Locator("[data-votacao-campos]");
		var setores = pagina.Locator("[data-votacao-setores]");

		await Expect(tipo).ToBeVisibleAsync();
		await Expect(campos).ToBeHiddenAsync();
		await Expect(setores).ToBeHiddenAsync();

		await tipo.SelectOptionAsync(new SelectOptionValue { Label = "Votação" });

		await Expect(campos).ToBeVisibleAsync();
		await Expect(campos.GetByLabel("Opções")).ToBeVisibleAsync();
		await Expect(campos.GetByLabel("Votação secreta")).ToBeVisibleAsync();
		await Expect(campos.GetByLabel("Permitir mais de uma escolha")).ToBeVisibleAsync();
		await Expect(campos.GetByLabel("Encerra em")).ToBeVisibleAsync();

		await tipo.SelectOptionAsync(new SelectOptionValue { Label = "Aviso" });
		await Expect(campos).ToBeHiddenAsync();

		await visibilidade.SelectOptionAsync(new SelectOptionValue { Label = "Setores escolhidos" });
		await Expect(setores).ToBeVisibleAsync();
		await Expect(setores.GetByLabel($"Setor {f.SlugDoSetorTi}")).ToBeVisibleAsync();

		await visibilidade.SelectOptionAsync(new SelectOptionValue { Label = "Toda a empresa" });
		await Expect(setores).ToBeHiddenAsync();
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Formulario_SemJavaScript_MostraTodosOsCampos(string tema)
	{
		var pagina = await f.AbrirMuralAsync(tema, $"/{f.SlugDoSetorRh}/avisos", javaScript: false);

		await Expect(pagina.Locator("[data-votacao-campos]")).ToBeVisibleAsync();
		await Expect(pagina.Locator("[data-votacao-setores]")).ToBeVisibleAsync();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Celular_CartaoDeVotacao_SemRolagemHorizontal(string tema)
	{
		var pagina = await f.AbrirMuralAsync(tema, "/?tipo=Votacao", largura: 375, altura: 700);

		await Expect(pagina.GetByText(f.TituloDaVotacaoAberta).First).ToBeVisibleAsync();
		await Expect(pagina.GetByText(f.TituloDaVotacaoSecreta).First).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("o cartão de votação não rola a página na horizontal no celular");

		await pagina.GotoAsync($"/publicacoes/{f.VotacaoAbertaId}/resultado");
		await Expect(pagina.GetByText(f.TituloDaVotacaoAberta).First).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("o resultado não rola a página na horizontal no celular");

		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/avisos");
		await Expect(pagina.Locator("select[name='Form.Tipo']")).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("o formulário não rola a página na horizontal no celular");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Telas_SemViolacaoDeCsp(string tema)
	{
		var pagina = await f.AbrirMuralAsync(tema, "/?tipo=Votacao");
		await Expect(pagina.GetByText(f.TituloDaVotacaoAberta).First).ToBeVisibleAsync();

		await pagina.GotoAsync($"/publicacoes/{f.VotacaoSecretaId}");
		await Expect(pagina.Locator(".sc-votacao")).ToBeVisibleAsync();
		await pagina.GotoAsync($"/publicacoes/{f.VotacaoAbertaId}/resultado");
		await Expect(pagina.Locator(".sc-votacao--resultado")).ToBeVisibleAsync();
		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/avisos");
		await Expect(pagina.Locator("select[name='Form.Tipo']")).ToBeVisibleAsync();
		await pagina.Locator("select[name='Form.Tipo']").SelectOptionAsync(new SelectOptionValue { Label = "Votação" });
		await Expect(pagina.Locator("[data-votacao-campos]")).ToBeVisibleAsync();

		f.ViolacoesDeCsp(pagina).Should().BeEmpty("as telas de votação não escrevem script nem style inline");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}
}
