using AwesomeAssertions;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Regras do modelo de processo e de suas etapas.</summary>
public class ModeloDeProcessoTests
{
	private static readonly Guid SetorId = Guid.NewGuid();

	private static ModeloDeProcesso Modelo() =>
		new(SetorId, "Admissão", "Entrada de pessoas", QuemPodeAbrir.SetorDono);

	private static DadosDaEtapa Dados(string nome = "Etapa", int prazo = 3, IReadOnlyList<string>? itens = null, IReadOnlyList<Guid>? dependencias = null) =>
		new(nome, SetorId, prazo, null, itens ?? [], dependencias);

	[Fact]
	public void Construtor_NomeVazio_Lanca()
	{
		var criar = () => new ModeloDeProcesso(SetorId, "  ", null, QuemPodeAbrir.SetorDono);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void AdicionarEtapa_PrimeiraSemDependencia_SeguintesDependemDaAnterior()
	{
		var modelo = Modelo();

		var primeira = modelo.AdicionarEtapa(Dados("Primeira"));
		var segunda = modelo.AdicionarEtapa(Dados("Segunda"));
		var terceira = modelo.AdicionarEtapa(Dados("Terceira"));

		primeira.Dependencias.Should().BeEmpty();
		segunda.Dependencias.Should().Equal(primeira.Id);
		terceira.Dependencias.Should().Equal(segunda.Id);
		modelo.Etapas.Select(e => e.Ordem).Should().Equal(0, 1, 2);
		modelo.Etapas.Should().OnlyContain(e => e.ModeloId == modelo.Id);
	}

	[Fact]
	public void AdicionarEtapa_DependenciaExplicitaDeDuasAnteriores_Grava()
	{
		var modelo = Modelo();
		var etapas = Enumerable.Range(1, 4).Select(i => modelo.AdicionarEtapa(Dados($"E{i}"))).ToList();

		var quinta = modelo.AdicionarEtapa(Dados("E5", dependencias: [etapas[1].Id, etapas[3].Id]));

		quinta.Dependencias.Should().BeEquivalentTo([etapas[1].Id, etapas[3].Id]);
	}

	[Fact]
	public void AdicionarEtapa_DependenciaParaFrente_Lanca()
	{
		var modelo = Modelo();
		modelo.AdicionarEtapa(Dados("E1"));

		var adicionar = () => modelo.AdicionarEtapa(Dados("E2", dependencias: [Guid.NewGuid()]));

		adicionar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void AdicionarEtapa_DependenciaRepetida_Lanca()
	{
		var modelo = Modelo();
		var primeira = modelo.AdicionarEtapa(Dados("E1"));

		var adicionar = () => modelo.AdicionarEtapa(Dados("E2", dependencias: [primeira.Id, primeira.Id]));

		adicionar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void AdicionarEtapa_ListaVazia_SemDependencia()
	{
		var modelo = Modelo();
		modelo.AdicionarEtapa(Dados("E1"));

		var segunda = modelo.AdicionarEtapa(Dados("E2", dependencias: []));

		segunda.Dependencias.Should().BeEmpty();
	}

	[Fact]
	public void AdicionarEtapa_TrigesimaPrimeira_Lanca()
	{
		var modelo = Modelo();
		for (var i = 1; i <= ModeloDeProcesso.MaximoDeEtapas; i++)
		{
			modelo.AdicionarEtapa(Dados($"E{i}"));
		}

		var adicionar = () => modelo.AdicionarEtapa(Dados("E31"));

		adicionar.Should().Throw<DomainInvariantException>();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(366)]
	public void Etapa_PrazoZeroOu366_Lanca(int prazo)
	{
		var modelo = Modelo();

		var adicionar = () => modelo.AdicionarEtapa(Dados(prazo: prazo));

		adicionar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Etapa_21Itens_Lanca()
	{
		var modelo = Modelo();
		var itens = Enumerable.Range(1, 21).Select(i => $"Item {i}").ToList();

		var adicionar = () => modelo.AdicionarEtapa(Dados(itens: itens));

		adicionar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Etapa_ItensComEspaco_SaoCortadosEVaziosLancam()
	{
		var modelo = Modelo();

		var etapa = modelo.AdicionarEtapa(Dados(itens: ["  Contrato  ", "Documento"]));
		var vazio = () => modelo.AdicionarEtapa(Dados(itens: ["Contrato", "   "]));

		etapa.Itens.Should().Equal("Contrato", "Documento");
		vazio.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void MoverEtapa_ParaAntesDaDependencia_RetiraEDevolveONome()
	{
		var modelo = Modelo();
		var a = modelo.AdicionarEtapa(Dados("A"));
		var b = modelo.AdicionarEtapa(Dados("B"));
		var c = modelo.AdicionarEtapa(Dados("C"));

		// C (depende de B) vai para antes de B
		var afetadas = modelo.MoverEtapa(c.Id, 1);

		afetadas.Should().Equal("C");
		c.Dependencias.Should().BeEmpty();
		b.Dependencias.Should().Equal(a.Id);
	}

	[Fact]
	public void ExcluirEtapa_DeQueOutraDepende_RetiraEDevolveONome()
	{
		var modelo = Modelo();
		var a = modelo.AdicionarEtapa(Dados("A"));
		var b = modelo.AdicionarEtapa(Dados("B"));
		var c = modelo.AdicionarEtapa(Dados("C", dependencias: [a.Id, b.Id]));

		var afetadas = modelo.ExcluirEtapa(b.Id);

		afetadas.Should().Equal("C");
		c.Dependencias.Should().Equal(a.Id);
		modelo.Etapas.Select(e => e.Ordem).Should().Equal(0, 1);
	}

	[Fact]
	public void MoverEtapa_RenumeraAsOrdens()
	{
		var modelo = Modelo();
		var a = modelo.AdicionarEtapa(Dados("A"));
		var b = modelo.AdicionarEtapa(Dados("B"));
		var c = modelo.AdicionarEtapa(Dados("C"));

		modelo.MoverEtapa(a.Id, 2);

		modelo.Etapas.Select(e => e.Nome).Should().Equal("B", "C", "A");
		modelo.Etapas.Select(e => e.Ordem).Should().Equal(0, 1, 2);
		b.Ordem.Should().Be(0);
		c.Ordem.Should().Be(1);
		a.Ordem.Should().Be(2);
	}
}
