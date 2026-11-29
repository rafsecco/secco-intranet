using AwesomeAssertions;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Domain;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>A regra única de quem enxerga uma publicação, a mesma do filtro do Mural.</summary>
public class PublicoDaPublicacaoTests
{
	[Fact]
	public void Empresa_TodoMundoVe_MesmoSemSetor()
	{
		PublicoDaPublicacao.Ve(Visibilidade.Empresa, "financeiro", [], []).Should().BeTrue();
	}

	[Fact]
	public void Setor_VeSoQuemLeOSetorDono()
	{
		PublicoDaPublicacao.Ve(Visibilidade.Setor, "financeiro", [], ["financeiro"]).Should().BeTrue();
		PublicoDaPublicacao.Ve(Visibilidade.Setor, "financeiro", [], ["rh"]).Should().BeFalse();
	}

	[Fact]
	public void Setor_ComparaSlugsIgnorandoMaiusculas()
	{
		PublicoDaPublicacao.Ve(Visibilidade.Setor, "financeiro", [], ["Financeiro"]).Should().BeTrue();
	}

	[Fact]
	public void SetoresEscolhidos_VeQuemLeAlgumEscolhido()
	{
		PublicoDaPublicacao.Ve(Visibilidade.SetoresEscolhidos, "financeiro", ["rh", "ti"], ["ti"]).Should().BeTrue();
	}

	[Fact]
	public void SetoresEscolhidos_QuemNaoLeNenhumEscolhidoNaoVe()
	{
		PublicoDaPublicacao.Ve(Visibilidade.SetoresEscolhidos, "financeiro", ["rh", "ti"], ["juridico"]).Should().BeFalse();
	}

	[Fact]
	public void SetoresEscolhidos_SetorDonoForaDosEscolhidos_NaoVe()
	{
		PublicoDaPublicacao.Ve(Visibilidade.SetoresEscolhidos, "financeiro", ["rh"], ["financeiro"]).Should().BeFalse();
	}

	[Fact]
	public void LeitorSemSetores_SoVeEmpresa()
	{
		PublicoDaPublicacao.Ve(Visibilidade.Setor, "financeiro", [], []).Should().BeFalse();
		PublicoDaPublicacao.Ve(Visibilidade.SetoresEscolhidos, "financeiro", ["rh"], []).Should().BeFalse();
	}
}
