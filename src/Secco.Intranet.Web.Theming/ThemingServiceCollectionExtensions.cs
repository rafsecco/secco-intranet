using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Secco.Intranet.Web.Theming;

/// <summary>Composição de DI do sistema de temas.</summary>
public static class ThemingServiceCollectionExtensions
{
	/// <summary>
	/// Registra o tema ativo e o expander que dá precedência às views dele. O bind das
	/// options é lazy — o mesmo padrão do resto do produto, para respeitar fontes de
	/// configuração adicionadas por testes ou por hosting tardio.
	/// </summary>
	/// <param name="services">Coleção de serviços da aplicação.</param>
	public static IServiceCollection AddIntranetTheming(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		// Nome vazio vale o tema padrão; nome de tema não instalado derruba a subida (ver o validador).
		services.AddOptions<ThemeOptions>()
			.Configure<IConfiguration>((options, configuration) =>
				configuration.GetSection(ThemeOptions.SectionKey).Bind(options))
			.PostConfigure(options =>
			{
				if (string.IsNullOrWhiteSpace(options.Nome))
				{
					options.Nome = ThemeOptions.DefaultTheme;
				}
			})
			.ValidateOnStart();

		services.AddSingleton<IValidateOptions<ThemeOptions>, ValidadorDoTemaInstalado>();
		services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<ThemeOptions>>().Value);

		// Registrado por último para que a prefixação das localizações do tema seja a
		// transformação final — nenhum outro expander reordena o que ele decidiu.
		services.AddOptions<RazorViewEngineOptions>()
			.Configure<ThemeOptions>((razorOptions, themeOptions) =>
				razorOptions.ViewLocationExpanders.Add(new ThemeViewLocationExpander(themeOptions)));

		return services;
	}
}
