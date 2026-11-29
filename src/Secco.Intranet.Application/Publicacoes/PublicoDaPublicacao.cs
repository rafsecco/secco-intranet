using Secco.Intranet.Domain;

namespace Secco.Intranet.Application.Publicacoes;

/// <summary>
/// A regra de quem enxerga uma publicação, num lugar só. O filtro do Mural no repositório é a
/// tradução desta regra para SQL: as duas precisam concordar.
/// </summary>
public static class PublicoDaPublicacao
{
	/// <summary>
	/// Empresa: qualquer leitor. Setor: quem lê o setor dono. SetoresEscolhidos: quem lê algum dos
	/// escolhidos; o setor dono, se não estiver entre eles, não vê.
	/// </summary>
	/// <param name="visibilidade">Visibilidade da publicação.</param>
	/// <param name="slugDoDono">Slug do setor dono.</param>
	/// <param name="slugsEscolhidos">Slugs dos setores escolhidos; só conta em <see cref="Visibilidade.SetoresEscolhidos"/>.</param>
	/// <param name="slugsDoLeitor">Slugs dos setores que o leitor lê.</param>
	public static bool Ve(
		Visibilidade visibilidade,
		string slugDoDono,
		IReadOnlyCollection<string> slugsEscolhidos,
		IReadOnlyCollection<string> slugsDoLeitor)
	{
		ArgumentNullException.ThrowIfNull(slugsEscolhidos);
		ArgumentNullException.ThrowIfNull(slugsDoLeitor);

		return visibilidade switch
		{
			Visibilidade.Empresa => true,
			Visibilidade.Setor => slugsDoLeitor.Contains(slugDoDono, StringComparer.OrdinalIgnoreCase),
			Visibilidade.SetoresEscolhidos => slugsEscolhidos.Any(
				slug => slugsDoLeitor.Contains(slug, StringComparer.OrdinalIgnoreCase)),
			_ => false,
		};
	}

	/// <summary>Aplica a regra a uma publicação carregada, com o setor dono e o público já resolvidos.</summary>
	/// <param name="encontrada">Publicação com o setor dono e o público.</param>
	/// <param name="slugsDoLeitor">Slugs dos setores que o leitor lê.</param>
	internal static bool Ve(PublicacaoComSetor encontrada, IReadOnlyList<string> slugsDoLeitor) =>
		Ve(
			encontrada.Publicacao.Visibilidade,
			encontrada.SetorSlug,
			(encontrada.SetoresDoPublico ?? []).Select(s => s.Slug).ToList(),
			slugsDoLeitor);
}
