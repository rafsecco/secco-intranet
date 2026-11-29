using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Domain.Menu;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Setores;

/// <summary>Um recurso que o setor pode ligar: o tipo do item de menu e como ele nasce na raiz.</summary>
/// <param name="Tipo">Tipo do item de menu.</param>
/// <param name="Nome">Nome com que o item nasce.</param>
/// <param name="Slug">Slug com que o item nasce.</param>
/// <param name="Icone">Ícone com que o item nasce, se houver.</param>
public sealed record RecursoDoSetor(TipoDeItemMenu Tipo, string Nome, string Slug, string? Icone);

/// <summary>
/// Os recursos do setor, na ordem do cadastro. Ligar um recurso é existir um item ativo desse tipo na
/// árvore do setor (em qualquer nível); a criação do setor e a edição usam a mesma lista.
/// </summary>
public static class RecursosDoSetor
{
	/// <summary>Recursos em ordem alfabética, a mesma em que a criação do setor monta a raiz.</summary>
	public static readonly IReadOnlyList<RecursoDoSetor> Todos =
	[
		new(TipoDeItemMenu.Avisos, "Avisos", "avisos", null),
		new(TipoDeItemMenu.Documentos, "Documentos", "documentos", null),
		new(TipoDeItemMenu.Links, "Links", "links", "bi-link-45deg"),
		new(TipoDeItemMenu.Processos, "Processos", "processos", "bi-diagram-2"),
		new(TipoDeItemMenu.Vencimentos, "Vencimentos", "vencimentos", null),
	];

	/// <summary>Cria o item de menu de um recurso, debaixo da raiz do setor.</summary>
	/// <param name="recurso">Recurso a criar.</param>
	/// <param name="setorId">Setor dono.</param>
	/// <param name="raizId">Raiz da árvore do setor.</param>
	/// <param name="ordem">Posição entre os filhos da raiz.</param>
	public static ItemMenu NovoItem(RecursoDoSetor recurso, Guid setorId, Guid raizId, int ordem)
	{
		ArgumentNullException.ThrowIfNull(recurso);

		return new ItemMenu(setorId, raizId, recurso.Nome, recurso.Slug, recurso.Tipo, null, recurso.Icone, ordem);
	}
}

/// <summary>Quais recursos estão ligados no setor: os tipos que têm item ativo na árvore.</summary>
public sealed class ObterRecursosDoSetorHandler(IItemMenuRepository repository)
{
	/// <summary>Executa a consulta.</summary>
	/// <param name="setorId">Setor.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<IReadOnlySet<TipoDeItemMenu>> HandleAsync(Guid setorId, CancellationToken cancellationToken = default)
	{
		var itens = await repository.ListarPorSetorAsync(setorId, cancellationToken).ConfigureAwait(false);
		var tipos = RecursosDoSetor.Todos.Select(recurso => recurso.Tipo).ToHashSet();

		return itens.Where(item => item.Ativo && tipos.Contains(item.Tipo)).Select(item => item.Tipo).ToHashSet();
	}
}

/// <summary>Pedido de ligar e desligar os recursos do setor.</summary>
/// <param name="SetorId">Setor.</param>
/// <param name="Ligados">Recursos que devem ficar ligados; os demais do catálogo são desligados.</param>
public sealed record DefinirRecursosDoSetorCommand(Guid SetorId, IReadOnlySet<TipoDeItemMenu> Ligados);

/// <summary>
/// Liga e desliga os recursos do setor pela edição. Marcar um recurso que o setor não tem cria o item
/// na raiz, depois dos que já existem; marcar um desligado religa o mesmo item (com nome, posição e
/// conteúdo que tinha); desmarcar desliga sem excluir, então o conteúdo volta quando o recurso é
/// religado. Itens personalizados e a ordem continuam na tela "Itens de menu".
/// </summary>
public sealed class DefinirRecursosDoSetorHandler(IItemMenuRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(DefinirRecursosDoSetorCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		var itens = await repository.ListarPorSetorAsync(command.SetorId, cancellationToken).ConfigureAwait(false);
		var raiz = itens.FirstOrDefault(item => item.Tipo == TipoDeItemMenu.Setor);

		if (raiz is null)
		{
			return Result.Failure(IntranetErrors.Menu.NotFound);
		}

		var proximaOrdem = itens.Where(item => item.ParentId == raiz.Id).Select(item => item.Ordem + 1).DefaultIfEmpty(0).Max();
		var mudancas = new List<(string Verbo, ItemMenu Item)>();

		foreach (var recurso in RecursosDoSetor.Todos)
		{
			var querLigado = command.Ligados.Contains(recurso.Tipo);
			var existente = itens.FirstOrDefault(item => item.Tipo == recurso.Tipo);

			if (existente is null)
			{
				if (querLigado)
				{
					var novo = RecursosDoSetor.NovoItem(recurso, command.SetorId, raiz.Id, proximaOrdem++);
					await repository.AddAsync(novo, cancellationToken).ConfigureAwait(false);
					mudancas.Add((VerbosDeAuditoria.MenuItemCriar, novo));
				}

				continue;
			}

			if (existente.Ativo == querLigado)
			{
				continue;
			}

			// A listagem não rastreia: a alteração vai pelo item carregado para edição.
			var item = await repository.GetParaEdicaoAsync(existente.Id, cancellationToken).ConfigureAwait(false) ?? existente;

			if (querLigado)
			{
				item.Ativar();
				mudancas.Add((VerbosDeAuditoria.MenuItemAtivar, item));
			}
			else
			{
				item.Desativar();
				mudancas.Add((VerbosDeAuditoria.MenuItemDesativar, item));
			}
		}

		if (mudancas.Count == 0)
		{
			return Result.Success();
		}

		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		foreach (var (verbo, item) in mudancas)
		{
			await AuditoriaDeMenu.ItemAsync(
				trilha, verbo, item, new { setorId = item.SetorId, nome = item.Nome, tipo = item.Tipo.ToString() },
				cancellationToken).ConfigureAwait(false);
		}

		return Result.Success();
	}
}
