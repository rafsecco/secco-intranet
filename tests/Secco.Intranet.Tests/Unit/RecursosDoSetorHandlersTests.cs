using AwesomeAssertions;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>
/// Os recursos do setor na edição: marcar cria o item que falta ou religa o desligado; desmarcar
/// desliga sem excluir, para o conteúdo voltar quando o recurso for religado.
/// </summary>
public class RecursosDoSetorHandlersTests
{
	private readonly ItemMenuRepositorioFalso _itens = new();
	private readonly Guid _setorId = Guid.NewGuid();
	private readonly ItemMenu _raiz;

	public RecursosDoSetorHandlersTests()
	{
		_raiz = new ItemMenu(_setorId, null, "Financeiro", "financeiro", TipoDeItemMenu.Setor, null, null, 0);
		_itens.Itens.Add(_raiz);
	}

	private ItemMenu Item(TipoDeItemMenu tipo, string nome, string slug, int ordem, Guid? pai = null)
	{
		var item = new ItemMenu(_setorId, pai ?? _raiz.Id, nome, slug, tipo, null, null, ordem);
		_itens.Itens.Add(item);

		return item;
	}

	private Task<Secco.SharedKernel.Results.Result> DefinirAsync(params TipoDeItemMenu[] ligados) =>
		new DefinirRecursosDoSetorHandler(_itens, new TrilhaDeAcessoFalsa())
			.HandleAsync(new DefinirRecursosDoSetorCommand(_setorId, ligados.ToHashSet()));

	[Fact]
	public async Task Obter_DevolveSoOsTiposComItemAtivo()
	{
		Item(TipoDeItemMenu.Documentos, "Documentos", "documentos", 0);
		Item(TipoDeItemMenu.Avisos, "Avisos", "avisos", 1).Desativar();
		Item(TipoDeItemMenu.Personalizado, "Portal", "portal", 2);

		var ligados = await new ObterRecursosDoSetorHandler(_itens).HandleAsync(_setorId);

		ligados.Should().BeEquivalentTo([TipoDeItemMenu.Documentos]);
	}

	[Fact]
	public async Task Definir_MarcarOQueFalta_CriaNaRaizDepoisDosOutros_ComONomeDoCadastro()
	{
		Item(TipoDeItemMenu.Documentos, "Documentos", "documentos", 0);
		Item(TipoDeItemMenu.Personalizado, "Portal", "portal", 4);

		(await DefinirAsync(TipoDeItemMenu.Documentos, TipoDeItemMenu.Processos)).IsSuccess.Should().BeTrue();

		var processos = _itens.Itens.Single(item => item.Tipo == TipoDeItemMenu.Processos);
		processos.Nome.Should().Be("Processos");
		processos.Slug.Should().Be("processos");
		processos.Icone.Should().Be("bi-diagram-2");
		processos.ParentId.Should().Be(_raiz.Id);
		processos.Ordem.Should().Be(5, "entra depois do último item da raiz");
		processos.Ativo.Should().BeTrue();
	}

	[Fact]
	public async Task Definir_Desmarcar_DesligaSemExcluir()
	{
		var vencimentos = Item(TipoDeItemMenu.Vencimentos, "Vencimentos", "vencimentos", 0);

		await DefinirAsync();

		_itens.Itens.Should().Contain(vencimentos);
		vencimentos.Ativo.Should().BeFalse();
	}

	[Fact]
	public async Task Definir_MarcarODesligado_ReligaOMesmoItem_SemCriarOutro()
	{
		var links = Item(TipoDeItemMenu.Links, "Meus links", "meus-links", 0);
		links.Desativar();

		await DefinirAsync(TipoDeItemMenu.Links);

		_itens.Itens.Where(item => item.Tipo == TipoDeItemMenu.Links).Should().ContainSingle().Which.Ativo.Should().BeTrue();
		links.Nome.Should().Be("Meus links", "o nome que o admin deu é mantido");
	}

	[Fact]
	public async Task Definir_ItemDentroDeOutroItem_ContaComoExistente()
	{
		var grupo = Item(TipoDeItemMenu.Personalizado, "Gestão", "gestao", 0);
		var documentos = Item(TipoDeItemMenu.Documentos, "Documentos", "documentos", 0, grupo.Id);

		await DefinirAsync(TipoDeItemMenu.Documentos);

		_itens.Itens.Where(item => item.Tipo == TipoDeItemMenu.Documentos).Should().ContainSingle();
		documentos.Ativo.Should().BeTrue();
	}

	[Fact]
	public async Task Definir_SemMudanca_NaoRegistraNada()
	{
		Item(TipoDeItemMenu.Avisos, "Avisos", "avisos", 0);
		var trilha = new TrilhaDeAcessoFalsa();

		await new DefinirRecursosDoSetorHandler(_itens, trilha)
			.HandleAsync(new DefinirRecursosDoSetorCommand(_setorId, new HashSet<TipoDeItemMenu> { TipoDeItemMenu.Avisos }));

		trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task Definir_SetorSemRaiz_Falha()
	{
		var outro = Guid.NewGuid();

		var resultado = await new DefinirRecursosDoSetorHandler(_itens, new TrilhaDeAcessoFalsa())
			.HandleAsync(new DefinirRecursosDoSetorCommand(outro, new HashSet<TipoDeItemMenu> { TipoDeItemMenu.Avisos }));

		resultado.IsFailure.Should().BeTrue();
	}
}
