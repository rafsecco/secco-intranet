using System.Security.Claims;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Web.Navigation;

namespace Secco.Intranet.Web.Votacoes;

/// <summary>
/// Monta, a partir da requisição, quem vota (<see cref="Eleitor"/>) e quem organiza
/// (<see cref="Organizador"/>) — as duas identidades que os casos de uso de votação conhecem.
/// </summary>
/// <param name="acesso">Leitura e escrita por setor, com o bypass do modo aberto de desenvolvimento.</param>
/// <param name="usuarios">Nomes das pessoas, guardados só na votação aberta.</param>
public sealed class EleitorDaRequisicao(AcessoAoRecursoDoSetor acesso, IUsuariosParaDiretorio usuarios)
{
	private const string NomeDoVisitante = "Visitante";
	private const string NomeSemDiretorio = "Usuário";

	/// <summary>Id fixo de quem usa o modo aberto de desenvolvimento sem usuário (o mesmo das salas).</summary>
	public static readonly Guid UsuarioDeDesenvolvimento = Guid.Parse("00000000-0000-0000-0000-00000000d0e5");

	/// <summary>
	/// Quem vota, com o nome do Diretório (ou o e-mail) para a votação aberta. Nulo quando não há usuário
	/// autenticado e o modo aberto de desenvolvimento não está ativo — quem chama pede o login.
	/// </summary>
	/// <param name="usuario">Usuário da requisição.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Eleitor?> MontarAsync(ClaimsPrincipal usuario, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(usuario);

		var usuarioId = AcessoAoDiretorio.UsuarioId(usuario);

		if (usuarioId is null)
		{
			return acesso.ModoAbertoDeDev
				? new Eleitor(UsuarioDeDesenvolvimento, NomeDoVisitante, [], ModoAberto: true)
				: null;
		}

		var leitura = await acesso.SlugsComLeituraAsync(usuario, cancellationToken).ConfigureAwait(false);

		return new Eleitor(
			usuarioId.Value,
			await NomeAsync(usuarioId.Value, usuario, cancellationToken).ConfigureAwait(false),
			[.. leitura],
			acesso.ModoAbertoDeDev);
	}

	/// <summary>
	/// Quem lê o Mural, sem consultar o Diretório: o nome só importa na hora de votar, e a página do Mural
	/// já calculou os setores que a pessoa lê.
	/// </summary>
	/// <param name="usuario">Usuário da requisição.</param>
	/// <param name="slugsComLeitura">Slugs que a pessoa lê, como o Mural já os calculou.</param>
	public Eleitor? MontarParaLeitura(ClaimsPrincipal usuario, IReadOnlyList<string> slugsComLeitura)
	{
		ArgumentNullException.ThrowIfNull(usuario);
		ArgumentNullException.ThrowIfNull(slugsComLeitura);

		var usuarioId = AcessoAoDiretorio.UsuarioId(usuario);

		if (usuarioId is null)
		{
			return acesso.ModoAbertoDeDev
				? new Eleitor(UsuarioDeDesenvolvimento, NomeDoVisitante, [], ModoAberto: true)
				: null;
		}

		return new Eleitor(usuarioId.Value, NomeSemDiretorio, slugsComLeitura, acesso.ModoAbertoDeDev);
	}

	/// <summary>Quem organiza: escreve nos setores donos ou administra a intranet (no modo aberto, todos).</summary>
	/// <param name="usuario">Usuário da requisição.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Organizador> OrganizadorAsync(ClaimsPrincipal usuario, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(usuario);

		if (acesso.ModoAbertoDeDev)
		{
			return new Organizador(new HashSet<string>(), EhAdministrador: true);
		}

		var administrador = AcessoAdministrativo.SomenteIntranetAdmin(usuario);
		var escrita = administrador
			? new HashSet<string>()
			: await acesso.SlugsComEscritaAsync(usuario, cancellationToken).ConfigureAwait(false);

		return new Organizador(escrita, administrador);
	}

	/// <summary>Se o organizador pode organizar a votação de um setor.</summary>
	/// <param name="organizador">Quem organiza.</param>
	/// <param name="setorSlug">Slug do setor dono da publicação.</param>
	public static bool Pode(Organizador organizador, string setorSlug)
	{
		ArgumentNullException.ThrowIfNull(organizador);

		return organizador.EhAdministrador
			|| organizador.SlugsComEscrita.Any(slug => string.Equals(slug, setorSlug, StringComparison.OrdinalIgnoreCase));
	}

	private async Task<string> NomeAsync(Guid usuarioId, ClaimsPrincipal usuario, CancellationToken cancellationToken)
	{
		var ativos = await usuarios.ListarAtivosAsync(cancellationToken).ConfigureAwait(false);

		if (ativos.IsSuccess && ativos.Value.FirstOrDefault(pessoa => pessoa.Id == usuarioId) is { } pessoa)
		{
			return string.IsNullOrWhiteSpace(pessoa.Nome) ? pessoa.Email : pessoa.Nome;
		}

		return string.IsNullOrWhiteSpace(usuario.Identity?.Name) ? NomeSemDiretorio : usuario.Identity.Name;
	}
}
