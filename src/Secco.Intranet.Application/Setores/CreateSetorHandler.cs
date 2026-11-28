using System.Text.Json;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Domain.Setores;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Setores;

/// <summary>Comando de criação de um setor.</summary>
/// <param name="Nome">Nome de exibição. Obrigatório.</param>
/// <param name="Slug">Identificador curto. Obrigatório, único por tenant.</param>
/// <param name="Fixo">Se o setor nasce como fixo do sistema. Default <c>false</c>.</param>
/// <param name="Icone">Classe do Bootstrap Icons para o menu; vazio usa o padrão.</param>
/// <param name="HabilitarDocumentos">Se nasce com o item Documentos na árvore de menu. Default <c>true</c>.</param>
/// <param name="HabilitarAvisos">Se nasce com o item Avisos na árvore de menu. Default <c>true</c>.</param>
/// <param name="HabilitarVencimentos">Se nasce com o item Vencimentos na árvore de menu. Default <c>false</c>.</param>
/// <param name="HabilitarLinks">Se nasce com o item Links na árvore de menu. Default <c>true</c>.</param>
/// <param name="HabilitarProcessos">Se nasce com o item Processos na árvore de menu. Default <c>false</c>.</param>
public sealed record CreateSetorCommand(
	string? Nome, string? Slug, bool Fixo = false, string? Icone = null,
	bool HabilitarDocumentos = true, bool HabilitarAvisos = true, bool HabilitarVencimentos = false, bool HabilitarLinks = true,
	bool HabilitarProcessos = false);

/// <summary>
/// Caso de uso: valida unicidade do slug (ADR-0020), provisiona as Roles do setor no
/// SecureGate (ADR-0001) e só então persiste a entidade — erros de negócio fluem por
/// <see cref="Result{T}"/>, nunca por exceção (ADR-0004).
/// </summary>
/// <param name="repository">Persistência de setores.</param>
/// <param name="options">Limites de entrada do produto.</param>
/// <param name="accessProvisioner">Provisionamento das Roles do setor no SecureGate.</param>
/// <param name="trilha">Trilha de auditoria.</param>
/// <param name="itemMenuRepository">Persistência da árvore de itens de menu do setor.</param>
/// <param name="slugsReservados">Slugs que as rotas fixas já ocupam.</param>
public sealed class CreateSetorHandler(
	ISetorRepository repository,
	IntranetOptions options,
	ISetorAccessProvisioner accessProvisioner,
	ITrilhaDeAuditoria trilha,
	IItemMenuRepository itemMenuRepository,
	ISlugsReservados slugsReservados)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Comando de criação.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<SetorDto>> HandleAsync(CreateSetorCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		if (string.IsNullOrWhiteSpace(command.Nome))
		{
			return IntranetErrors.Setores.NomeRequired;
		}

		if (command.Nome.Length > options.MaxNameLength)
		{
			return IntranetErrors.Setores.NomeTooLong(options.MaxNameLength);
		}

		if (string.IsNullOrWhiteSpace(command.Slug))
		{
			return IntranetErrors.Setores.SlugRequired;
		}

		// O setor mora na raiz da URL; um slug igual a uma rota do produto ficaria inalcançável.
		if (slugsReservados.Contem(command.Slug))
		{
			return IntranetErrors.Setores.SlugReservado(command.Slug.Trim());
		}

		// A entidade recusa ícone fora do formato com exceção, que é a rede de segurança para
		// chamador interno. Entrada de usuário vira Result (ADR-0004), então a checagem
		// acontece aqui — e antes de provisionar Roles, para não deixar Role órfã por causa
		// de um campo mal digitado.
		if (!Setor.IconeEhValido(command.Icone))
		{
			return IntranetErrors.Setores.IconeInvalido;
		}

		if (await repository.ExistsBySlugAsync(command.Slug, cancellationToken).ConfigureAwait(false))
		{
			return IntranetErrors.Setores.SlugAlreadyExists(command.Slug);
		}

		// ADR-0001: as Roles do SecureGate são provisionadas ANTES de persistir o setor.
		// Roles órfãs no SecureGate (se algo falhar depois) são inofensivas e a operação é
		// idempotente — tentar de novo não duplica nada. O inverso — setor persistido sem as
		// Roles — quebraria o modelo de acesso da ADR-0001: não haveria como vincular um
		// usuário a esse setor.
		var provisioningResult = await accessProvisioner
			.EnsureSetorRolesAsync(command.Slug, cancellationToken)
			.ConfigureAwait(false);

		if (provisioningResult.IsFailure)
		{
			return provisioningResult.Error;
		}

		var setor = new Setor(command.Nome, command.Slug, command.Fixo, command.Icone);

		await repository.AddAsync(setor, cancellationToken).ConfigureAwait(false);

		// A raiz da árvore nasce sempre; Avisos/Documentos/Links/Vencimentos são escolha do formulário.
		// Ordem alfabética: "Avisos", "Documentos", "Links", "Processos", "Vencimentos".
		var raiz = new ItemMenu(setor.Id, null, setor.Nome, setor.Slug, TipoDeItemMenu.Setor, null, null, 0);
		await itemMenuRepository.AddAsync(raiz, cancellationToken).ConfigureAwait(false);

		var ordem = 0;

		if (command.HabilitarAvisos)
		{
			await itemMenuRepository.AddAsync(
				new ItemMenu(setor.Id, raiz.Id, "Avisos", "avisos", TipoDeItemMenu.Avisos, null, null, ordem++),
				cancellationToken).ConfigureAwait(false);
		}

		if (command.HabilitarDocumentos)
		{
			await itemMenuRepository.AddAsync(
				new ItemMenu(setor.Id, raiz.Id, "Documentos", "documentos", TipoDeItemMenu.Documentos, null, null, ordem++),
				cancellationToken).ConfigureAwait(false);
		}

		if (command.HabilitarLinks)
		{
			await itemMenuRepository.AddAsync(
				new ItemMenu(setor.Id, raiz.Id, "Links", "links", TipoDeItemMenu.Links, null, "bi-link-45deg", ordem++),
				cancellationToken).ConfigureAwait(false);
		}

		if (command.HabilitarProcessos)
		{
			await itemMenuRepository.AddAsync(
				new ItemMenu(setor.Id, raiz.Id, "Processos", "processos", TipoDeItemMenu.Processos, null, "bi-diagram-2", ordem++),
				cancellationToken).ConfigureAwait(false);
		}

		if (command.HabilitarVencimentos)
		{
			await itemMenuRepository.AddAsync(
				new ItemMenu(setor.Id, raiz.Id, "Vencimentos", "vencimentos", TipoDeItemMenu.Vencimentos, null, null, ordem),
				cancellationToken).ConfigureAwait(false);
		}

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.SetorCriar,
					RecursosDeAuditoria.Setor,
					setor.Id.ToString(),
					JsonSerializer.Serialize(new
					{
						nome = setor.Nome,
						slug = setor.Slug,
						icone = setor.Icone,
						fixo = setor.Fixo,
						// Mesmo ResourceType do EditarSetorHandler: quem filtra a trilha por
						// "ativo" precisa achar a entrada de criação também — um setor nasce
						// ativo. "fixo" continua, é informação só da criação.
						ativo = setor.Ativo,
					})),
				cancellationToken)
			.ConfigureAwait(false);

		return SetorDto.FromEntity(setor);
	}
}
