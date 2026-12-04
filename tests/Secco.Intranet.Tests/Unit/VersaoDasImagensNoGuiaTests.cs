using System.Text.RegularExpressions;
using System.Xml.Linq;
using AwesomeAssertions;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>
/// A versão de imagem da plataforma que a Intranet exige sai dos clients NSwag que ela usa: cada versão de
/// imagem atende um contrato (tabela de compatibilidade do secco-platform). O client 0.27.0 do SecureGate
/// entrou aqui com o guia ainda pedindo as imagens 0.2.0, que não devolvem o <c>effectiveRoles</c> do qual o
/// "Acessar como" depende. Estes testes prendem o parágrafo "Versão das imagens" do guia de deploy aos
/// clients do <c>Directory.Packages.props</c>: subir um client obriga a rever a versão de imagem.
/// </summary>
public partial class VersaoDasImagensNoGuiaTests
{
	private const string ComoCorrigir =
		"subiu um client da plataforma: ache na tabela de compatibilidade do secco-platform a versão das imagens " +
		"que atende esse contrato (publique a tag vX.Y.Z se ela não existir) e atualize o parágrafo " +
		"\"Versão das imagens\" de docs/guia-de-deploy.md e o CHANGELOG";

	[GeneratedRegex(@"^Secco\.\w+\.Client$")]
	private static partial Regex NomeDeClient();

	[GeneratedRegex(@"`(Secco\.\w+\.Client)` (\d+\.\d+\.\d+)")]
	private static partial Regex ClientCitado();

	private static string Raiz()
	{
		var raiz = new DirectoryInfo(AppContext.BaseDirectory);

		while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "Secco.Intranet.slnx")))
		{
			raiz = raiz.Parent;
		}

		raiz.Should().NotBeNull("o teste lê o Directory.Packages.props e o guia a partir da raiz do repositório");
		return raiz.FullName;
	}

	private static Dictionary<string, string> ClientsDoProjeto() =>
		XDocument.Load(Path.Combine(Raiz(), "Directory.Packages.props"))
			.Descendants("PackageVersion")
			.Where(p => NomeDeClient().IsMatch((string?)p.Attribute("Include") ?? ""))
			.ToDictionary(p => (string)p.Attribute("Include")!, p => (string)p.Attribute("Version")!);

	private static string ParagrafoDaVersaoDasImagens()
	{
		var guia = File.ReadAllText(Path.Combine(Raiz(), "docs", "guia-de-deploy.md")).Replace("\r\n", "\n");
		var inicio = guia.IndexOf("**Versão das imagens.**", StringComparison.Ordinal);

		inicio.Should().BeGreaterThanOrEqualTo(0, "o guia de deploy tem o parágrafo \"**Versão das imagens.**\"");

		var fim = guia.IndexOf("\n\n", inicio, StringComparison.Ordinal);
		return fim < 0 ? guia[inicio..] : guia[inicio..fim];
	}

	[Fact]
	public void DirectoryPackagesProps_TemOsClientsDaPlataforma()
	{
		ClientsDoProjeto().Keys.Should().Contain(
			["Secco.SecureGate.Client", "Secco.LogStream.Client", "Secco.NotificationHub.Client"],
			"o teste abaixo só protege alguma coisa se achar os clients no Directory.Packages.props");
	}

	[Fact]
	public void GuiaDeDeploy_CitaOsClientsNasVersoesDoProjeto()
	{
		var citados = ClientCitado().Matches(ParagrafoDaVersaoDasImagens())
			.Select(m => $"{m.Groups[1].Value} {m.Groups[2].Value}");

		var doProjeto = ClientsDoProjeto().Select(c => $"{c.Key} {c.Value}");

		citados.Should().BeEquivalentTo(doProjeto, ComoCorrigir);
	}
}
