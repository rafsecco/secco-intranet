using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Web.Theming.Contracts;

namespace Secco.Intranet.Web.Navigation;

/// <summary>Entrada para a montagem do menu.</summary>
/// <param name="Setores">Setores que o usuário enxerga (filtrados por permissão em <see cref="Secco.Intranet.Web.ViewComponents.NavigationViewComponent"/>).</param>
/// <param name="CaminhoAtual">Caminho da requisição, usado para marcar o item ativo.</param>
/// <param name="MostrarAdministracao">Se o grupo de administração deve aparecer.</param>
/// <param name="MostrarDiretorio">Se o item Diretório deve aparecer (nível de acesso de Usuário ou acima).</param>
/// <param name="MostrarSalas">Se o item Salas deve aparecer (usuário autenticado, ou o modo aberto de desenvolvimento).</param>
/// <param name="MostrarProcessos">Se o item Processos deve aparecer, logo depois de Salas (usuário autenticado, ou o modo aberto de desenvolvimento).</param>
/// <param name="ContagemDeProcessos">Etapas abertas dos setores da pessoa, mostradas ao lado de Processos quando maior que zero.</param>
/// <param name="MostrarInventario">Se o item de menu do Inventário deve aparecer.</param>
/// <param name="Arvores">Itens ativos da árvore de cada setor, por SetorId (de <c>ListarArvoresDosSetoresHandler</c>); setor sem entrada não aparece.</param>
/// <param name="ItensExtras">Itens extras de projetos externos que o usuário pode ver.</param>
/// <param name="Posicoes">Posições salvas do menu do tenant; nulo = ordem padrão.</param>
/// <param name="SlugsReservados">Slugs que as rotas fixas ocupam; setor com um deles fica fora do menu. Nulo = nenhum.</param>
/// <param name="Bibliotecas">Bibliotecas ativas que o usuário pode ler; viram itens do grupo principal. Nulo = nenhuma.</param>
/// <param name="SetoresComEscrita">Setores em que o usuário escreve, para os itens restritos. Nulo = nenhum: a omissão esconde em vez de mostrar.</param>
/// <param name="SetoresSemLeitura">Setores de <paramref name="Setores"/> que o usuário não lê, presentes só pela escrita. Nulo = nenhum.</param>
/// <param name="LinksDoMenu">Links do menu principal cadastrados no tenant; entram no fim do grupo principal. Nulo = nenhum.</param>
public sealed record NavigationRequest(
	IReadOnlyList<SetorDto> Setores,
	string CaminhoAtual,
	bool MostrarAdministracao,
	bool MostrarDiretorio,
	bool MostrarInventario,
	IReadOnlyDictionary<Guid, IReadOnlyList<ItemMenuDto>>? Arvores = null,
	IReadOnlyList<ItemExtraDoMenu>? ItensExtras = null,
	PosicoesDoMenuDto? Posicoes = null,
	ISlugsReservados? SlugsReservados = null,
	IReadOnlyList<BibliotecaDto>? Bibliotecas = null,
	IReadOnlySet<Guid>? SetoresComEscrita = null,
	IReadOnlySet<Guid>? SetoresSemLeitura = null,
	bool MostrarSalas = false,
	IReadOnlyList<LinkDoMenuPrincipalDto>? LinksDoMenu = null,
	bool MostrarProcessos = false,
	int ContagemDeProcessos = 0);

/// <summary>
/// Montagem do menu. O Mural é o único item fixo que fala com a empresa toda; a seção Setores
/// vem da árvore <c>ItemMenu</c> de cada setor, e os demais itens fixos continuam aqui.
/// </summary>
public static class IntranetNavigation
{
	/// <summary>Monta o menu para a requisição atual.</summary>
	/// <param name="request">Dados já resolvidos da requisição.</param>
	public static NavigationModel Build(NavigationRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		var caminho = string.IsNullOrWhiteSpace(request.CaminhoAtual) ? "/" : request.CaminhoAtual;

		var padrao = PrincipalNaOrdemPadrao(request.MostrarDiretorio, request.ItensExtras ?? [], request.Bibliotecas, request.LinksDoMenu, request.MostrarSalas, request.MostrarProcessos);

		var principais = OrdemDoMenu.Ordenar(padrao, entrada => entrada.Chave, request.Posicoes?.Principal)
			.Select(entrada => new NavigationItemModel(
				entrada.Rotulo,
				entrada.Icone,
				entrada.Url,
				entrada.Chave == CatalogoDeItensDoMenuPrincipal.ChaveMural
					? EhMural(caminho)
					: entrada.Url.StartsWith('/') && Corresponde(caminho, CaminhoDe(entrada.Url)),
				NovaAba: entrada.NovaAba,
				Contagem: entrada.Chave == CatalogoDeItensDoMenuPrincipal.ChaveProcessos && request.ContagemDeProcessos > 0
					? request.ContagemDeProcessos
					: null))
			.ToList();

		var setores = OrdemDoMenu.Ordenar(request.Setores, setor => setor.Id.ToString("D"), request.Posicoes?.Setores)
			// Setor com slug de rota fixa (criado antes da rota existir): a rota vence e o link daria 404.
			.Where(setor => request.SlugsReservados?.Contem(setor.Slug) != true)
			.Select(setor => SetorNoMenu(setor, request, caminho))
			.OfType<NavigationItemModel>()
			.ToList();

		var grupos = new List<NavigationGroupModel>
		{
			new(null, principais),
			new("Setores", setores),
		};

		// O Inventário mora na Administração, mas tem gate próprio: quem só tem acesso a ele
		// (inventario-admin, inventario:read) vê o grupo só com esse item.
		var administracao = new List<NavigationItemModel>();

		if (request.MostrarAdministracao)
		{
			administracao.Add(new NavigationItemModel("Setores", "bi-sliders", "/setores", Corresponde(caminho, "/setores")));
			administracao.Add(new NavigationItemModel("Bibliotecas", "bi-journal-text", "/bibliotecas", Corresponde(caminho, "/bibliotecas")));
			administracao.Add(new NavigationItemModel("Acesso", "bi-shield-lock", "/acesso", Corresponde(caminho, "/acesso")));
			administracao.Add(new NavigationItemModel("Menu", "bi-list-ol", "/menu", Corresponde(caminho, "/menu")));
		}

		if (request.MostrarInventario)
		{
			administracao.Add(new NavigationItemModel(
				"Inventário", "bi-box-seam", "/inventario", Corresponde(caminho, "/inventario")));
		}

		if (administracao.Count > 0)
		{
			grupos.Add(new NavigationGroupModel("Administração", administracao));
		}

		return new NavigationModel(grupos);
	}

	/// <summary>
	/// Entradas do grupo principal na ordem padrão: Mural, Diretório (se pedido), Salas (se pedido), as bibliotecas por
	/// nome, os extras por <see cref="ItemExtraDoMenu.Ordem"/> e depois <see cref="ItemExtraDoMenu.Rotulo"/>, e os links do menu por rótulo.
	/// </summary>
	/// <param name="incluirDiretorio">Se o Diretório entra.</param>
	/// <param name="extras">Itens extras visíveis.</param>
	/// <param name="bibliotecas">Bibliotecas que entram no menu; nulo = nenhuma.</param>
	/// <param name="links">Links do menu principal; nulo = nenhum.</param>
	/// <param name="incluirSalas">Se o item Salas entra, logo depois do Diretório.</param>
	/// <param name="incluirProcessos">Se o item Processos entra, logo depois de Salas.</param>
	public static IReadOnlyList<EntradaDoMenuPrincipal> PrincipalNaOrdemPadrao(
		bool incluirDiretorio, IEnumerable<ItemExtraDoMenu> extras, IEnumerable<BibliotecaDto>? bibliotecas = null,
		IEnumerable<LinkDoMenuPrincipalDto>? links = null, bool incluirSalas = false, bool incluirProcessos = false)
	{
		ArgumentNullException.ThrowIfNull(extras);

		var entradas = new List<EntradaDoMenuPrincipal>
		{
			new(CatalogoDeItensDoMenuPrincipal.ChaveMural, "Mural", "bi-megaphone", "/"),
		};

		if (incluirDiretorio)
		{
			entradas.Add(new EntradaDoMenuPrincipal(CatalogoDeItensDoMenuPrincipal.ChaveDiretorio, "Diretório", "bi-people", "/diretorio"));
		}

		if (incluirSalas)
		{
			entradas.Add(new EntradaDoMenuPrincipal(CatalogoDeItensDoMenuPrincipal.ChaveSalas, "Salas", "bi-door-open", "/salas"));
		}

		if (incluirProcessos)
		{
			entradas.Add(new EntradaDoMenuPrincipal(CatalogoDeItensDoMenuPrincipal.ChaveProcessos, "Processos", "bi-diagram-2", "/processos"));
		}

		entradas.AddRange((bibliotecas ?? [])
			.OrderBy(biblioteca => biblioteca.Nome, StringComparer.OrdinalIgnoreCase)
			.Select(biblioteca => new EntradaDoMenuPrincipal(
				CatalogoDeItensDoMenuPrincipal.ChaveDeBiblioteca(biblioteca.Slug),
				biblioteca.Nome,
				biblioteca.Icone,
				$"/bibliotecas/{biblioteca.Slug}")));

		entradas.AddRange(extras
			.OrderBy(extra => extra.Ordem)
			.ThenBy(extra => extra.Rotulo, StringComparer.OrdinalIgnoreCase)
			.Select(extra => new EntradaDoMenuPrincipal(extra.Chave, extra.Rotulo, extra.Icone, extra.Url)));

		entradas.AddRange((links ?? [])
			.OrderBy(link => link.Rotulo, StringComparer.OrdinalIgnoreCase)
			.Select(link => new EntradaDoMenuPrincipal(link.Chave, link.Rotulo, link.Icone, link.Url, link.NovaAba)));

		return entradas;
	}

	/// <summary>Caminho de uma URL: sem query nem fragmento e sem a barra final (exceto a raiz).</summary>
	private static string CaminhoDe(string url)
	{
		var corte = url.IndexOfAny(['?', '#']);
		var caminho = corte < 0 ? url : url[..corte];
		var semBarra = caminho.TrimEnd('/');

		return semBarra.Length == 0 ? "/" : semBarra;
	}

	/// <summary>O setor como nó de nível 0, sem link; nulo se nada debaixo dele leva a algum lugar.</summary>
	private static NavigationItemModel? SetorNoMenu(SetorDto setor, NavigationRequest request, string caminho)
	{
		if (request.Arvores is null || !request.Arvores.TryGetValue(setor.Id, out var itens))
		{
			return null;
		}

		var raiz = itens.FirstOrDefault(item => item.Tipo == TipoDeItemMenu.Setor);

		if (raiz is null)
		{
			return null;
		}

		var acesso = new AcessoAoSetor(
			PodeLer: request.SetoresSemLeitura?.Contains(setor.Id) != true,
			PodeEscrever: request.SetoresComEscrita?.Contains(setor.Id) == true);

		var filhos = Filhos(raiz.Id, $"/{setor.Slug}", itens, caminho, acesso);

		return filhos.Count == 0
			? null
			: new NavigationItemModel(setor.Nome, setor.Icone, Url: null, filhos.Exists(filho => filho.Ativo), setor.Slug, filhos);
	}

	/// <summary>
	/// Filhos de um nó, em ordem, já podados: item restrito sem escrita some com a subárvore, e nó
	/// sem destino e sem filhos visíveis some (de baixo para cima, então uma cadeia de agrupadores
	/// vazios some inteira). Para quem não lê o setor, um item de leitura perde o link e só agrupa,
	/// senão um item restrito dentro dele ficaria inalcançável.
	/// </summary>
	private static List<NavigationItemModel> Filhos(
		Guid paiId, string caminhoDoPai, IReadOnlyList<ItemMenuDto> itens, string caminhoAtual, AcessoAoSetor acesso)
	{
		var resultado = new List<NavigationItemModel>();

		foreach (var item in itens.Where(item => item.ParentId == paiId).OrderBy(item => item.Ordem))
		{
			var restrito = item.NivelDeAcesso == NivelDeAcessoItemMenu.Escrita;

			if (restrito && !acesso.PodeEscrever)
			{
				continue;
			}

			var caminhoDoItem = $"{caminhoDoPai}/{item.Slug}";
			var netos = Filhos(item.Id, caminhoDoItem, itens, caminhoAtual, acesso);
			var url = restrito || acesso.PodeLer ? Destino(item, caminhoDoPai, caminhoDoItem) : null;

			// O nó Links mora na raiz do setor (caminhoDoPai = "/{slug}"); quem escreve ganha a entrada
			// de gestão por último, o que também mantém o nó visível quando ainda não há link nenhum.
			if (item.Tipo == TipoDeItemMenu.Links && acesso.PodeEscrever)
			{
				var urlDeGestao = $"{caminhoDoPai}/links";

				netos.Add(new NavigationItemModel("Gerenciar links", "bi-gear", urlDeGestao, Corresponde(caminhoAtual, urlDeGestao)));
			}

			if (url is null && netos.Count == 0)
			{
				continue;
			}

			var ativo = Corresponde(caminhoAtual, caminhoDoItem)
				|| (item.Rota is { } rota && rota.StartsWith('/') && Corresponde(caminhoAtual, rota))
				|| (item.Tipo == TipoDeItemMenu.Processos && url is not null && Corresponde(caminhoAtual, url))
				|| netos.Exists(neto => neto.Ativo);

			resultado.Add(new NavigationItemModel(item.Nome, item.Icone, url, ativo, Filhos: netos.Count == 0 ? null : netos, NovaAba: item.NovaAba));
		}

		return resultado;
	}

	/// <summary>
	/// Documentos/Avisos/Vencimentos abrem no caminho da árvore; Processos, que só existe na raiz do setor,
	/// abre na rota fixa das telas de modelos (<c>/{setor}/processos</c>), qualquer que seja o slug do item;
	/// Personalizado vai direto para a rota, se tiver.
	/// </summary>
	private static string? Destino(ItemMenuDto item, string caminhoDoPai, string caminhoDoItem) => item.Tipo switch
	{
		TipoDeItemMenu.Documentos or TipoDeItemMenu.Avisos or TipoDeItemMenu.Vencimentos => caminhoDoItem,
		TipoDeItemMenu.Processos => $"{caminhoDoPai}/processos",
		TipoDeItemMenu.Personalizado when !string.IsNullOrWhiteSpace(item.Rota) => item.Rota,
		_ => null,
	};

	/// <summary>O que o usuário pode no setor cuja árvore está sendo montada.</summary>
	private readonly record struct AcessoAoSetor(bool PodeLer, bool PodeEscrever);

	private static bool EhMural(string caminho) =>
		caminho == "/" || Corresponde(caminho, "/mural");

	private static bool Corresponde(string caminho, string prefixo) =>
		caminho.Equals(prefixo, StringComparison.OrdinalIgnoreCase)
		|| caminho.StartsWith(prefixo + "/", StringComparison.OrdinalIgnoreCase);
}
