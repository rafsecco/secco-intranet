using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Application.Setores;
using Secco.SDK.AspNetCore.Authorization;
using Secco.SDK.AspNetCore.Tenancy;

namespace Secco.Intranet.Infrastructure.Processos;

/// <summary>
/// Implementação de <see cref="IPessoasComEscritaNoSetor"/> sobre o diretório de usuários do tenant
/// e o resolvedor de permissões da plataforma: a mesma regra de <c>PermissoesDeSetor</c> (escrita
/// global em setores ou escrita no slug do setor), aplicada a quem não está logado.
/// </summary>
/// <param name="setores">Setores do tenant, de onde sai o slug.</param>
/// <param name="diretorio">Usuários do tenant e suas roles.</param>
/// <param name="resolvedor">Permissões de cada role.</param>
/// <param name="tenant">Tenant atual.</param>
public sealed class PessoasComEscritaNoSetor(
	ISetorRepository setores,
	IDiretorioDeUsuarios diretorio,
	IPermissionResolver resolvedor,
	ITenantContext tenant) : IPessoasComEscritaNoSetor
{
	private const string EscritaGlobal = "setores:write";

	/// <inheritdoc />
	public async Task<IReadOnlyList<DestinoDaMensagem>> ListarAsync(Guid setorId, CancellationToken ct = default)
	{
		if (!tenant.IsResolved)
		{
			return [];
		}

		var setor = await setores.GetByIdAsync(setorId, ct).ConfigureAwait(false);

		if (setor is null)
		{
			return [];
		}

		var tenantId = tenant.TenantId!.Value;
		var escritaDoSetor = IntranetPermissoes.Setor.Write(setor.Slug);
		var usuarios = await diretorio.ListarDoTenantAtualAsync(ct).ConfigureAwait(false);

		// Cache por chamada: muitos usuários repetem as mesmas roles.
		var escrevePorRole = new Dictionary<string, bool>(StringComparer.Ordinal);
		var destinos = new List<DestinoDaMensagem>();

		foreach (var usuario in usuarios)
		{
			var escreve = false;

			foreach (var role in usuario.Roles)
			{
				if (!escrevePorRole.TryGetValue(role, out var daRole))
				{
					var permissoes = await resolvedor.ResolveAsync(tenantId, role, ct).ConfigureAwait(false);
					daRole = permissoes.Contains(EscritaGlobal) || permissoes.Contains(escritaDoSetor);
					escrevePorRole[role] = daRole;
				}

				if (daRole)
				{
					escreve = true;

					break;
				}
			}

			if (escreve)
			{
				destinos.Add(new DestinoDaMensagem(usuario.Id, null));
			}
		}

		return destinos;
	}
}
