using Xunit;

namespace Secco.Intranet.Tests.Support;

/// <summary>
/// Os temas que existem em <c>src/Secco.Intranet.Themes.&lt;Nome&gt;</c> (ADR-0020). A Web os
/// referencia por curinga, então esta lista é a mesma que ela carrega.
/// </summary>
public static class TemasInstalados
{
	private const string Prefixo = "Secco.Intranet.Themes.";

	private static readonly string RaizDoRepositorio = AcharRaiz();

	/// <summary>Sufixo de cada pasta de tema que tem o seu csproj, em ordem ordinal.</summary>
	public static IReadOnlyList<string> Nomes { get; } = Directory
		.EnumerateDirectories(Path.Combine(RaizDoRepositorio, "src"), Prefixo + "*")
		.Select(pasta => Path.GetFileName(pasta)[Prefixo.Length..])
		.Where(nome => File.Exists(Path.Combine(RaizDoRepositorio, "src", Prefixo + nome, Prefixo + nome + ".csproj")))
		.Order(StringComparer.Ordinal)
		.ToList();

	/// <summary>Os nomes no formato do <c>MemberData</c>.</summary>
	public static TheoryData<string> Dados { get; } = [.. Nomes];

	/// <summary>Caminho absoluto da pasta do projeto do tema.</summary>
	public static string Pasta(string nome) => Path.Combine(RaizDoRepositorio, "src", Prefixo + nome);

	private static string AcharRaiz()
	{
		var raiz = new DirectoryInfo(AppContext.BaseDirectory);

		while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "Secco.Intranet.slnx")))
		{
			raiz = raiz.Parent;
		}

		return raiz?.FullName
			?? throw new InvalidOperationException("Secco.Intranet.slnx não foi achado acima de " + AppContext.BaseDirectory);
	}
}
