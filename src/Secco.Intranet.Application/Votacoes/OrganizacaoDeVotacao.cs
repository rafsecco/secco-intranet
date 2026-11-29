namespace Secco.Intranet.Application.Votacoes;

/// <summary>A regra de quem organiza uma votação, num lugar só.</summary>
internal static class OrganizacaoDeVotacao
{
	/// <summary>Administrador organiza todas; os demais, as votações dos setores em que escrevem.</summary>
	/// <param name="organizador">Quem pede.</param>
	/// <param name="slugDoDono">Slug do setor dono da publicação.</param>
	internal static bool Pode(Organizador organizador, string slugDoDono)
	{
		ArgumentNullException.ThrowIfNull(organizador);

		return organizador.EhAdministrador || organizador.SlugsComEscrita.Contains(slugDoDono);
	}
}
