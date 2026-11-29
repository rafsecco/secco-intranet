using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Secco.Intranet.Tests.Ui;

/// <summary>
/// O motor de processos num navegador de verdade, nos dois temas: abrir um caso e andar por ele (itens, conclusão
/// de etapa, liberação das etapas seguintes), o editor de modelos sem JavaScript, o celular sem rolagem
/// horizontal e a CSP. Usa os dois setores, o modelo e o caso da <see cref="TelaFixture"/>.
/// </summary>
public class ProcessosTelaTests(TelaFixture f) : IClassFixture<TelaFixture>
{
	private static async Task<bool> TransbordaAsync(IPage pagina) =>
		await pagina.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

	private static ILocator Etapa(IPage pagina, string nome) =>
		pagina.Locator("li.sc-processos__etapa", new() { Has = pagina.GetByRole(AriaRole.Heading, new() { Name = nome }) });

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Caso_MarcarItensEConcluir_AbreAProxima(string tema)
	{
		var titulo = $"Admissão {tema} {Guid.NewGuid():N}"[..30];
		var pagina = await f.AbrirProcessosAsync(tema, $"/processos/abrir/{f.ModeloDeProcessoId}");

		await pagina.GetByLabel("Título do caso").FillAsync(titulo);
		await pagina.GetByRole(AriaRole.Button, new() { Name = "Abrir caso", Exact = true }).ClickAsync();

		await Expect(pagina).ToHaveURLAsync(new Regex("/processos/casos/[0-9a-f-]{36}$", RegexOptions.IgnoreCase));
		var receber = Etapa(pagina, "1. Receber");
		var revisar = Etapa(pagina, "2. Revisar");
		var configurar = Etapa(pagina, "3. Configurar");
		var encerrar = Etapa(pagina, "4. Encerrar");
		await Expect(receber).ToHaveClassAsync(new Regex("is-aberta"));
		await Expect(revisar).ToHaveClassAsync(new Regex("is-aguardando"));
		await Expect(configurar).ToHaveClassAsync(new Regex("is-aguardando"));

		var concluir = receber.GetByRole(AriaRole.Button, new() { Name = "Concluir etapa", Exact = true });
		await Expect(concluir).ToBeDisabledAsync();

		await receber.GetByRole(AriaRole.Button, new() { Name = "Conferir documentos" }).ClickAsync();

		await Expect(receber.GetByRole(AriaRole.Button, new() { Name = "Conferir documentos" })).ToHaveAttributeAsync("aria-pressed", "true");
		await Expect(concluir).ToBeEnabledAsync();

		await receber.GetByLabel("Comentário da conclusão").FillAsync("Tudo conferido.");
		await concluir.ClickAsync();

		await Expect(receber).ToHaveClassAsync(new Regex("is-concluida"));
		await Expect(revisar).ToHaveClassAsync(new Regex("is-aberta"));
		await Expect(configurar).ToHaveClassAsync(new Regex("is-aberta"));
		await Expect(encerrar).ToHaveClassAsync(new Regex("is-aguardando"));
		await Expect(pagina.GetByText("Tudo conferido.")).ToBeVisibleAsync();
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task MarcarItem_NaoRecarregaAPagina_EMostraQuemMarcou(string tema)
	{
		var titulo = $"Sem recarga {tema} {Guid.NewGuid():N}"[..30];
		var pagina = await f.AbrirProcessosAsync(tema, $"/processos/abrir/{f.ModeloDeProcessoId}");
		await pagina.GetByLabel("Título do caso").FillAsync(titulo);
		await pagina.GetByRole(AriaRole.Button, new() { Name = "Abrir caso", Exact = true }).ClickAsync();
		await Expect(pagina).ToHaveURLAsync(new Regex("/processos/casos/[0-9a-f-]{36}$", RegexOptions.IgnoreCase));

		// Uma marca na janela some se a página recarregar.
		await pagina.EvaluateAsync("() => { window.__semRecarga = true; }");
		var receber = Etapa(pagina, "1. Receber");
		var item = receber.GetByRole(AriaRole.Button, new() { Name = "Conferir documentos" });
		var concluir = receber.GetByRole(AriaRole.Button, new() { Name = "Concluir etapa", Exact = true });

		await item.ClickAsync();

		await Expect(item).ToHaveAttributeAsync("aria-pressed", "true");
		await Expect(concluir).ToBeEnabledAsync();
		await Expect(receber.Locator("[data-processo-pendentes]")).ToBeHiddenAsync();
		await Expect(receber.Locator("[data-processo-quem]")).ToBeVisibleAsync();
		(await pagina.EvaluateAsync<bool>("() => window.__semRecarga === true")).Should().BeTrue("marcar não recarrega a página");

		await item.ClickAsync();

		await Expect(item).ToHaveAttributeAsync("aria-pressed", "false");
		await Expect(concluir).ToBeDisabledAsync();
		await Expect(receber.Locator("[data-processo-quem]")).ToBeHiddenAsync();
		(await pagina.EvaluateAsync<bool>("() => window.__semRecarga === true")).Should().BeTrue();
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task EditorDoModelo_SemJavaScript_CriaEtapaComDependencias(string tema)
	{
		var nome = $"Modelo {tema} {Guid.NewGuid():N}"[..24];
		var pagina = await f.AbrirProcessosAsync(tema, $"/{f.SlugDoSetorRh}/processos/novo", javaScript: false);

		await pagina.GetByLabel("Nome", new() { Exact = true }).FillAsync(nome);
		await pagina.GetByRole(AriaRole.Button, new() { Name = "Salvar modelo", Exact = true }).ClickAsync();
		await Expect(pagina).ToHaveURLAsync(new Regex($"/{f.SlugDoSetorRh}/processos/[0-9a-f-]{{36}}$", RegexOptions.IgnoreCase));

		await pagina.GetByRole(AriaRole.Link, new() { Name = "Nova etapa" }).First.ClickAsync();
		await pagina.GetByLabel("Nome da etapa").FillAsync("Primeira");
		await pagina.GetByLabel("Prazo (dias)").FillAsync("2");
		await pagina.GetByLabel("Itens do checklist").FillAsync("Item um\n\nItem dois");
		await pagina.GetByRole(AriaRole.Button, new() { Name = "Salvar etapa", Exact = true }).ClickAsync();
		await Expect(pagina).ToHaveURLAsync(new Regex($"/{f.SlugDoSetorRh}/processos/[0-9a-f-]{{36}}$", RegexOptions.IgnoreCase));

		await pagina.GetByRole(AriaRole.Link, new() { Name = "Nova etapa" }).First.ClickAsync();
		await pagina.GetByLabel("Nome da etapa").FillAsync("Segunda");
		await pagina.GetByLabel("Setor responsável").SelectOptionAsync(f.SetorTiId.ToString());
		await pagina.GetByLabel("Prazo (dias)").FillAsync("5");
		await pagina.GetByLabel("1. Primeira").CheckAsync();
		await pagina.GetByRole(AriaRole.Button, new() { Name = "Salvar etapa", Exact = true }).ClickAsync();
		await Expect(pagina).ToHaveURLAsync(new Regex($"/{f.SlugDoSetorRh}/processos/[0-9a-f-]{{36}}$", RegexOptions.IgnoreCase));

		var primeira = pagina.Locator("ol > li.sc-panel", new() { Has = pagina.GetByRole(AriaRole.Heading, new() { Name = "1. Primeira" }) });
		var segunda = pagina.Locator("ol > li.sc-panel", new() { Has = pagina.GetByRole(AriaRole.Heading, new() { Name = "2. Segunda" }) });
		await Expect(primeira).ToContainTextAsync("Depende de: nenhuma");
		await Expect(primeira.Locator("li")).ToHaveCountAsync(2);
		await Expect(segunda).ToContainTextAsync("Depende de: 1. Primeira");
		await Expect(segunda).ToContainTextAsync($"Setor: Setor {f.SlugDoSetorTi}");
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Celular_PaginaDoCasoEPainel_SemRolagemHorizontal(string tema)
	{
		var pagina = await f.AbrirProcessosAsync(tema, "/processos", largura: 375, altura: 700);

		await Expect(pagina.GetByText(f.TituloDoCasoAberto).First).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("o painel não rola a página na horizontal no celular");

		await pagina.GotoAsync($"/processos/casos/{f.CasoAbertoId}");

		await Expect(Etapa(pagina, "1. Receber")).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("a página do caso não rola na horizontal no celular");

		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/processos/{f.ModeloDeProcessoId}");

		await Expect(pagina.GetByText("4. Encerrar").First).ToBeVisibleAsync();
		(await TransbordaAsync(pagina)).Should().BeFalse("o detalhe do modelo não rola na horizontal no celular");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}

	[UiTheory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task Telas_SemViolacaoDeCsp(string tema)
	{
		var pagina = await f.AbrirProcessosAsync(tema, "/processos");
		await Expect(pagina.GetByText(f.TituloDoCasoAberto).First).ToBeVisibleAsync();

		await pagina.GotoAsync($"/processos/abrir/{f.ModeloDeProcessoId}");
		await Expect(pagina.GetByLabel("Título do caso")).ToBeVisibleAsync();
		await pagina.GotoAsync($"/processos/casos/{f.CasoAbertoId}");
		await Expect(Etapa(pagina, "1. Receber")).ToBeVisibleAsync();
		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/processos");
		await Expect(pagina.GetByText(f.NomeDoModelo).First).ToBeVisibleAsync();
		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/processos/{f.ModeloDeProcessoId}");
		await Expect(pagina.GetByText("3. Configurar").First).ToBeVisibleAsync();
		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/processos/{f.ModeloDeProcessoId}/etapas/nova");
		await Expect(pagina.GetByLabel("Nome da etapa")).ToBeVisibleAsync();
		await pagina.GotoAsync($"/{f.SlugDoSetorRh}/processos/novo");
		await Expect(pagina.GetByRole(AriaRole.Button, new() { Name = "Salvar modelo" })).ToBeVisibleAsync();

		f.ViolacoesDeCsp(pagina).Should().BeEmpty("as telas de processos não escrevem script nem style inline");
		f.ErrosDeScript(pagina).Should().BeEmpty();
	}
}
