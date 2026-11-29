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
	public async Task Aberta_ClicarNaOpcaoVota_SemBotao_ESemRecarregar(string tema)
	{
		var (id, titulo) = await f.NovaVotacaoAsync(secreta: false);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}");
		await Expect(pagina.GetByText(titulo).First).ToBeVisibleAsync();
		var bloco = pagina.Locator(".sc-votacao");
		await Expect(bloco.GetByText("Votação · Aberta")).ToBeVisibleAsync();
		await Expect(bloco.GetByRole(AriaRole.Button, new() { Name = "Votar", Exact = true })).ToBeHiddenAsync();

		// Uma marca na janela some se a página recarregar.
		await pagina.EvaluateAsync("() => { window.__semRecarga = true; }");

		await bloco.GetByLabel("Segunda").CheckAsync();

		await Expect(bloco.GetByText("Voto registrado.")).ToBeVisibleAsync();
		await Expect(bloco.GetByText("1 voto", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(bloco.GetByLabel("Segunda")).ToBeCheckedAsync();
		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Segunda" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("1");
		await Expect(bloco.GetByRole(AriaRole.Button, new() { Name = "Trocar voto", Exact = true })).ToBeHiddenAsync();

		await bloco.GetByLabel("Terça").CheckAsync();

		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Terça" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("1");
		await Expect(bloco.Locator(".sc-votacao__opcao", new() { HasText = "Segunda" }).Locator(".sc-votacao__contagem")).ToHaveTextAsync("0");
		await Expect(bloco.GetByLabel("Terça")).ToBeCheckedAsync();
		await Expect(bloco.GetByText("1 voto", new() { Exact = true })).ToBeVisibleAsync();
		(await pagina.EvaluateAsync<bool>("() => window.__semRecarga === true")).Should().BeTrue("votar não recarrega a página");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Aberta_SemJavaScript_VotaPeloBotao(string tema)
	{
		var (id, _) = await f.NovaVotacaoAsync(secreta: false);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}", javaScript: false);
		var bloco = pagina.Locator(".sc-votacao");

		await bloco.GetByLabel("Segunda").CheckAsync();
		await bloco.GetByRole(AriaRole.Button, new() { Name = "Votar", Exact = true }).ClickAsync();

		await Expect(pagina).ToHaveURLAsync(DetalheDe(id));
		await Expect(bloco.GetByText("1 voto", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(bloco.GetByRole(AriaRole.Button, new() { Name = "Trocar voto", Exact = true })).ToBeVisibleAsync();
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

		await pagina.EvaluateAsync("() => { window.__semRecarga = true; }");
		await bloco.GetByLabel("Quarta").CheckAsync();
		await Expect(bloco.GetByText("Seu voto foi registrado")).ToHaveCountAsync(0, new() { Timeout = 1000 });
		await bloco.GetByRole(AriaRole.Button, new() { Name = "Votar", Exact = true }).ClickAsync();

		await Expect(bloco.GetByText("Seu voto foi registrado")).ToBeVisibleAsync();
		(await pagina.EvaluateAsync<bool>("() => window.__semRecarga === true")).Should().BeTrue("votar não recarrega a página");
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

		// O formulário fica numa sanfona fechada: a lista aparece primeiro, e um clique abre o cadastro.
		await Expect(tipo).ToBeHiddenAsync();
		await pagina.GetByText("Publicar aviso", new() { Exact = true }).ClickAsync();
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
		await pagina.GetByText("Publicar aviso", new() { Exact = true }).ClickAsync();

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
		await pagina.GetByText("Publicar aviso", new() { Exact = true }).ClickAsync();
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
		await pagina.GetByText("Publicar aviso", new() { Exact = true }).ClickAsync();
		await Expect(pagina.Locator("select[name='Form.Tipo']")).ToBeVisibleAsync();
		await pagina.Locator("select[name='Form.Tipo']").SelectOptionAsync(new SelectOptionValue { Label = "Votação" });
		await Expect(pagina.Locator("[data-votacao-campos]")).ToBeVisibleAsync();

		f.ViolacoesDeCsp(pagina).Should().BeEmpty("as telas de votação não escrevem script nem style inline");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Resultado_SemVotos_BarrasVazias_VoltarParaAvisos(string tema)
	{
		var (id, _) = await f.NovaVotacaoAsync(secreta: false);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}/resultado?voltar=/{f.SlugDoSetorRh}/avisos");

		var larguras = await pagina.Locator(".sc-votacao__barra").EvaluateAllAsync<double[]>("barras => barras.map(b => b.getBoundingClientRect().width)");
		larguras.Should().NotBeEmpty().And.OnlyContain(largura => largura == 0, "sem votos nenhuma barra é preenchida");

		var voltar = pagina.GetByRole(AriaRole.Link, new() { Name = "Voltar para Avisos" });
		await Expect(voltar).ToHaveAttributeAsync("href", $"/{f.SlugDoSetorRh}/avisos");

		// Campo do prazo e botão alinhados na mesma linha.
		var campo = await pagina.Locator("#encerraEm").BoundingBoxAsync();
		var botao = await pagina.GetByRole(AriaRole.Button, new() { Name = "Mudar prazo" }).BoundingBoxAsync();
		Math.Abs(campo!.Y - botao!.Y).Should().BeLessThan(2, "o botão fica na altura do campo");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task CampoDeData_CalendarioPreencheNoFormatoDaIntranet(string tema)
	{
		var (id, _) = await f.NovaVotacaoAsync(secreta: false);
		var pagina = await f.AbrirMuralAsync(tema, $"/publicacoes/{id}/resultado");
		var campo = pagina.Locator("#encerraEm");

		await Expect(pagina.GetByRole(AriaRole.Button, new() { Name = "Escolher data e hora no calendário" })).ToBeVisibleAsync();

		// O seletor do navegador não é controlável pelo teste: escolhe-se o valor direto no campo nativo,
		// que é o que o seletor faz ao fechar.
		await pagina.Locator(".sc-calendario__nativo").FillAsync("2030-01-03T14:30", new() { Force = true });

		await Expect(campo).ToHaveValueAsync("03/01/2030 14:30");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task CaixaDeMarcar_TemaClaro_BordaVisivel(string tema)
	{
		var pagina = await f.AbrirMuralAsync(tema, $"/{f.SlugDoSetorRh}/avisos");
		await pagina.EvaluateAsync("() => document.documentElement.setAttribute('data-bs-theme', 'light')");
		await pagina.GetByText("Publicar aviso", new() { Exact = true }).ClickAsync();
		await pagina.Locator("select[name='Form.Tipo']").SelectOptionAsync(new SelectOptionValue { Label = "Votação" });

		var borda = await pagina.GetByLabel("Votação secreta").EvaluateAsync<string>("e => getComputedStyle(e).borderTopColor");

		borda.Should().NotBe("rgb(222, 226, 230)", "a borda cinza-clara do Bootstrap some no fundo branco");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}
}
