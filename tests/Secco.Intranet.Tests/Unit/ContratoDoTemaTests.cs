using AwesomeAssertions;
using Secco.Intranet.Tests.Support;
using Secco.Intranet.Web.Theming;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>
/// Contrato de tema (ADR-0004) conferido em todo projeto <c>src/Secco.Intranet.Themes.*</c> que
/// existir (ADR-0020): quem cria um tema novo ganha estes casos sem escrever teste.
/// </summary>
public class ContratoDoTemaTests
{
	private static readonly string[] ViewsDoContrato =
	[
		"_ViewImports.cshtml",
		"Shared/_Layout.cshtml",
		"Shared/_PageHeader.cshtml",
		"Shared/_Card.cshtml",
		"Shared/_Badge.cshtml",
		"Shared/_Avatar.cshtml",
		"Shared/_Organograma.cshtml",
		"Shared/_ListaDeDocumentos.cshtml",
		"Shared/_EmptyState.cshtml",
		"Shared/_Pagination.cshtml",
		"Shared/Components/Navigation/Default.cshtml",
		"Shared/Components/UserMenu/Default.cshtml",
		"Shared/Components/Feedback/Default.cshtml",
		"Shared/Components/Notificacoes/Default.cshtml",
		"Shared/Components/PreVisualizacao/Default.cshtml",
	];

	private static string CssDe(string tema) =>
		File.ReadAllText(Path.Combine(TemasInstalados.Pasta(tema), "wwwroot", "css", "theme.css"));

	[Fact]
	public void TemasInstalados_IncluemOTemaPadrao() =>
		TemasInstalados.Nomes.Should().Contain(ThemeOptions.DefaultTheme);

	// A cor do setor sai por classe porque a CSP não aceita atributo style: um matiz sem a classe no
	// CSS compilado deixaria o setor sem cor, sem nenhum erro visível.
	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void CssDoTema_DefineUmaClassePorMatizDoSetorHue(string tema)
	{
		var css = CssDe(tema);

		foreach (var matiz in SetorHue.Matizes)
		{
			css.Should().MatchRegex($@"\.sc-hue-{matiz}\{{--sc-setor-hue:\s*{matiz}\}}");
		}
	}

	// A barra do resultado da votação tem a largura por classe (CSP): uma largura inválida no CSS
	// compilado ("40 %") é descartada pelo navegador e a barra ocupa a linha inteira.
	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void CssDoTema_BarraDaVotacao_TemLarguraValidaEmCadaPasso(string tema)
	{
		var css = CssDe(tema);

		for (var passo = 0; passo <= 100; passo += 10)
		{
			css.Should().MatchRegex($@"\.sc-votacao__barra--{passo}\{{width:\s*{passo}%\}}");
		}
	}

	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void CssDoTema_DefineAsClassesQueOCoreUsa(string tema)
	{
		var css = CssDe(tema);

		for (var n = 0; n <= 10; n++)
		{
			css.Should().Contain($".sc-list__item--nivel-{n}");
		}

		css.Should().Contain(".sc-recorte-foto");
	}

	// O CSS compilado tira as aspas do seletor de atributo, por isso elas são opcionais.
	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void CssDoTema_TemClaroEEscuro(string tema)
	{
		var css = CssDe(tema);

		css.Should().MatchRegex(@"prefers-color-scheme:\s*dark");
		css.Should().MatchRegex(@"\[data-bs-theme=""?dark""?\]");
	}

	[Theory]
	[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]
	public void Tema_TemAsViewsDoContrato(string tema)
	{
		var views = Path.Combine(TemasInstalados.Pasta(tema), "Themes", tema, "Views");

		foreach (var arquivo in ViewsDoContrato)
		{
			File.Exists(Path.Combine(views, arquivo)).Should().BeTrue($"o tema {tema} precisa de Themes/{tema}/Views/{arquivo}");
		}
	}
}
