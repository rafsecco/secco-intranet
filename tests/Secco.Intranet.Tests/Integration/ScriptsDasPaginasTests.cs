using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Os scripts de comportamento das páginas (editor, votação, processos, salas, recorte da foto) são do
/// core, não de um tema: a view do core que os cita não pode depender de qual tema está ativo, nem
/// de um pacote de tema existir. Os testes prendem as views a caminhos <c>~/js</c> e <c>~/css</c> da
/// Web e conferem que esses caminhos são servidos com qualquer tema.
/// </summary>
public partial class ScriptsDasPaginasTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>
{
	// Se uma view nova citar outro script do core, a lista cresce junto.
	private static readonly string[] CaminhosDoCore =
	[
		"js/editor.js",
		"js/votacao.js",
		"js/processos.js",
		"js/salas.js",
		"js/recorte-foto.js",
		"js/vendor/editor-tiptap.js",
		"js/vendor/cropper.min.js",
		"css/vendor/cropper.min.css",
	];

	[GeneratedRegex("\"~/((?:js|css)/[^\"?]+)\"")]
	private static partial Regex CaminhoDoCore();

	private static Dictionary<string, string> LerViewsDoCore()
	{
		var raiz = new DirectoryInfo(AppContext.BaseDirectory);

		while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "Secco.Intranet.slnx")))
		{
			raiz = raiz.Parent;
		}

		raiz.Should().NotBeNull("o teste lê as views a partir da raiz do repositório");

		var views = Path.Combine(raiz!.FullName, "src", "Secco.Intranet.Web", "Views");

		return Directory.EnumerateFiles(views, "*.cshtml", SearchOption.AllDirectories)
			.ToDictionary(arquivo => Path.GetRelativePath(views, arquivo), File.ReadAllText);
	}

	[Fact]
	public void ViewsDoCore_NaoCitamPacoteDeTema()
	{
		var citam = LerViewsDoCore()
			.Where(view => view.Value.Contains("_content/Secco.Intranet.Themes.", StringComparison.Ordinal))
			.Select(view => view.Key)
			.Order()
			.ToList();

		citam.Should().BeEmpty("view do core não pode depender do pacote de um tema; citam: {0}", string.Join(", ", citam));
	}

	[Fact]
	public void ViewsDoCore_CitamExatamenteOsScriptsDoCore()
	{
		var citados = LerViewsDoCore().Values
			.SelectMany(texto => CaminhoDoCore().Matches(texto).Select(m => m.Groups[1].Value))
			.Distinct()
			.ToList();

		citados.Should().BeEquivalentTo(CaminhosDoCore);
	}

	[Theory]
	[InlineData("Vertical")]
	[InlineData("Horizontal")]
	public async Task ScriptsDoCore_SaoServidosComQualquerTema(string tema)
	{
		var client = factory
			.WithWebHostBuilder(builder => builder.UseSetting("Intranet:Theme:Nome", tema))
			.CreateClient();

		foreach (var caminho in CaminhosDoCore)
		{
			var resposta = await client.GetAsync($"/{caminho}");

			resposta.StatusCode.Should().Be(HttpStatusCode.OK, "o caminho /{0} é do core e vale para o tema {1}", caminho, tema);
		}
	}
}
