using System.Security.Claims;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Web.Navigation;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Web.Processos;

/// <summary>
/// Monta o <see cref="QuemAge"/> da requisição: quem é a pessoa, em quais setores ela lê e escreve
/// (já em ids, que é o que os casos de uso de processos conhecem) e se administra a intranet.
/// Peça comum às telas do modelo e às do caso.
/// </summary>
/// <param name="acesso">Leitura e escrita por setor, com o bypass do modo aberto de desenvolvimento.</param>
/// <param name="searchSetores">Listagem dos setores, para converter slugs em ids.</param>
/// <param name="usuarios">Nomes das pessoas, para registrar autoria.</param>
public sealed class QuemAgeDaRequisicao(
	AcessoAoRecursoDoSetor acesso,
	SearchSetoresHandler searchSetores,
	IUsuariosParaDiretorio usuarios)
{
	private const int LimiteSetoresConsultados = 200;
	private const string NomeDoVisitante = "Visitante";
	private const string NomeSemDiretorio = "Usuário";

	/// <summary>Id fixo de quem usa o modo aberto de desenvolvimento sem usuário (o mesmo das salas).</summary>
	public static readonly Guid UsuarioDeDesenvolvimento = Guid.Parse("00000000-0000-0000-0000-00000000d0e5");

	/// <summary>
	/// Quem age nesta requisição. <c>null</c> quando não há usuário autenticado e o modo aberto de
	/// desenvolvimento não está ativo — quem chama pede o login (<c>Challenge</c>).
	/// </summary>
	/// <param name="usuario">Usuário da requisição.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<QuemAge?> MontarAsync(ClaimsPrincipal usuario, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(usuario);

		var usuarioId = AcessoAoDiretorio.UsuarioId(usuario);

		if (usuarioId is null)
		{
			return acesso.ModoAbertoDeDev
				? new QuemAge(UsuarioDeDesenvolvimento, NomeDoVisitante, new HashSet<Guid>(), new HashSet<Guid>(), EhAdministrador: true)
				: null;
		}

		var administrador = AcessoAdministrativo.SomenteIntranetAdmin(usuario);
		var escrita = new HashSet<Guid>();
		var leitura = new HashSet<Guid>();

		// O administrador não precisa dos conjuntos: o QuemAge já o trata como dono de todos os setores.
		if (!administrador)
		{
			var slugsComEscrita = await acesso.SlugsComEscritaAsync(usuario, cancellationToken).ConfigureAwait(false);
			var slugsComLeitura = await acesso.SlugsComLeituraAsync(usuario, cancellationToken).ConfigureAwait(false);
			var setores = await searchSetores
				.HandleAsync(new SetorSearchCriteria(ApenasAtivos: true, Page: new PageRequest(1, LimiteSetoresConsultados)), cancellationToken)
				.ConfigureAwait(false);

			if (setores.IsSuccess)
			{
				foreach (var setor in setores.Value.Items)
				{
					if (slugsComEscrita.Contains(setor.Slug))
					{
						escrita.Add(setor.Id);
					}

					if (slugsComLeitura.Contains(setor.Slug))
					{
						leitura.Add(setor.Id);
					}
				}
			}
		}

		return new QuemAge(
			usuarioId.Value,
			await NomeAsync(usuarioId.Value, usuario, cancellationToken).ConfigureAwait(false),
			escrita,
			leitura,
			administrador);
	}

	/// <summary>Nome de exibição do diretório; sem ele, o e-mail; sem diretório, o nome da identidade.</summary>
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
