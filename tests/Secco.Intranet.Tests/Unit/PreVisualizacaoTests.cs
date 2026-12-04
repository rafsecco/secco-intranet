using AwesomeAssertions;
using Secco.Intranet.Domain.Acesso;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

public class PreVisualizacaoTests
{
	private static readonly DateTimeOffset Agora = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public void Iniciar_DadosValidos_ExpiraEmTrintaMinutos()
	{
		var previa = PreVisualizacao.Iniciar(
			"quem", Guid.NewGuid(), "Fulano", ["financeiro-user", "tenant-member"], null, Agora);

		previa.IniciadaEm.Should().Be(Agora);
		previa.ExpiraEm.Should().Be(Agora.AddMinutes(30));
		previa.ListaDePerfis().Should().Equal("financeiro-user", "tenant-member");
	}

	[Fact]
	public void Iniciar_SemPerfis_ListaVazia()
	{
		var previa = PreVisualizacao.Iniciar("quem", Guid.NewGuid(), "Fulano", [], null, Agora);

		previa.ListaDePerfis().Should().BeEmpty();
	}

	[Fact]
	public void Iniciar_PerfilComVirgula_Lanca()
	{
		var acao = () => PreVisualizacao.Iniciar("quem", Guid.NewGuid(), "Fulano", ["a,b"], null, Agora);

		acao.Should().Throw<ArgumentException>();
	}

	[Fact]
	public void Iniciar_QuemVeEmBranco_Lanca()
	{
		var acao = () => PreVisualizacao.Iniciar(" ", Guid.NewGuid(), "Fulano", [], null, Agora);

		acao.Should().Throw<ArgumentException>();
	}

	[Fact]
	public void Vencida_NoInstanteDeExpirar_True()
	{
		var previa = PreVisualizacao.Iniciar("quem", Guid.NewGuid(), "Fulano", [], null, Agora);

		previa.Vencida(previa.ExpiraEm).Should().BeTrue();
	}

	[Fact]
	public void Vencida_UmTickAntes_False()
	{
		var previa = PreVisualizacao.Iniciar("quem", Guid.NewGuid(), "Fulano", [], null, Agora);

		previa.Vencida(previa.ExpiraEm.AddTicks(-1)).Should().BeFalse();
	}
}
