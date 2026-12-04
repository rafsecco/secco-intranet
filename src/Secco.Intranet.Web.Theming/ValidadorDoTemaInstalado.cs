using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Options;

namespace Secco.Intranet.Web.Theming;

/// <summary>
/// Recusa a subida quando <c>Intranet:Theme:Nome</c> aponta para um tema que a Web não carregou.
/// Os temas instalados são as partes de aplicação <c>Secco.Intranet.Themes.*</c> (ADR-0020).
/// </summary>
/// <param name="partes">Gerenciador de partes do MVC, registrado por <c>AddControllersWithViews</c>.</param>
internal sealed class ValidadorDoTemaInstalado(ApplicationPartManager? partes) : IValidateOptions<ThemeOptions>
{
	private const string Prefixo = "Secco.Intranet.Themes.";

	/// <inheritdoc />
	public ValidateOptionsResult Validate(string? name, ThemeOptions options)
	{
		if (partes is null)
		{
			return ValidateOptionsResult.Fail(
				"O sistema de temas exige o MVC registrado (AddControllersWithViews) para descobrir os temas instalados.");
		}

		var instalados = partes.ApplicationParts
			.Select(parte => parte.Name)
			.Where(nome => nome.StartsWith(Prefixo, StringComparison.Ordinal))
			.Select(nome => nome[Prefixo.Length..])
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal)
			.ToList();

		if (instalados.Contains(options.Nome, StringComparer.Ordinal))
		{
			return ValidateOptionsResult.Success;
		}

		return ValidateOptionsResult.Fail(
			$"O tema '{options.Nome}' não está instalado. Temas encontrados: {string.Join(", ", instalados)}. " +
			$"Crie src/Secco.Intranet.Themes.{options.Nome} ou corrija {ThemeOptions.SectionKey}:Nome.");
	}
}
