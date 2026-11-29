using AwesomeAssertions;
using Secco.Intranet.Domain.Votacoes;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Invariantes do agregado da votação: opções, prazo, contadores e sigilo.</summary>
public class VotacaoTests
{
	private static readonly DateTimeOffset Agora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

	private static Votacao Criar(
		bool secreta = false,
		bool multipla = false,
		DateTimeOffset? encerraEm = null,
		params string[] opcoes) =>
		new(Guid.NewGuid(), opcoes.Length == 0 ? ["Sim", "Não", "Talvez"] : opcoes, secreta, multipla, encerraEm, Agora);

	private static IReadOnlySet<Guid> Escolha(Votacao votacao, params int[] indices) =>
		indices.Select(i => votacao.Opcoes[i].Id).ToHashSet();

	private static int Votos(Votacao votacao, int indice) => votacao.Opcoes[indice].Votos;

	[Theory]
	[InlineData(1)]
	[InlineData(11)]
	public void Construtor_UmaOpcaoOuOnze_Lanca(int quantidade)
	{
		var opcoes = Enumerable.Range(1, quantidade).Select(i => $"Opção {i}").ToArray();

		var criar = () => Criar(opcoes: opcoes);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Construtor_OpcaoRepetidaIgnorandoMaiusculas_Lanca()
	{
		var criar = () => Criar(opcoes: ["Sim", " sim "]);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Construtor_OpcaoVaziaOuLonga_Lanca()
	{
		var vazia = () => Criar(opcoes: ["Sim", "  "]);
		var longa = () => Criar(opcoes: ["Sim", new string('x', Votacao.OpcaoMaxima + 1)]);

		vazia.Should().Throw<DomainInvariantException>();
		longa.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Construtor_CortaTextoEGuardaOrdem()
	{
		var votacao = Criar(opcoes: ["  A ", "B"]);

		votacao.Opcoes.Select(o => o.Texto).Should().Equal("A", "B");
		votacao.Opcoes.Select(o => o.Ordem).Should().Equal(0, 1);
		votacao.Opcoes.Should().OnlyContain(o => o.VotacaoId == votacao.Id && o.Votos == 0);
		votacao.Versao.Should().Be(1);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-5)]
	public void Construtor_PrazoNoPassado_Lanca(int minutos)
	{
		var criar = () => Criar(encerraEm: Agora.AddMinutes(minutos));

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Votar_Primeiro_SomaParticipanteEOpcao_DevolveParticipacao()
	{
		var votacao = Criar();
		var usuario = Guid.NewGuid();

		var resultado = votacao.Votar(usuario, "Ana", Escolha(votacao, 1), null, null, Agora);

		votacao.Participantes.Should().Be(1);
		Votos(votacao, 1).Should().Be(1);
		Votos(votacao, 0).Should().Be(0);
		resultado.ParticipacaoNova.Should().NotBeNull();
		resultado.ParticipacaoNova!.UsuarioId.Should().Be(usuario);
		resultado.ParticipacaoNova.VotacaoId.Should().Be(votacao.Id);
		resultado.VotoNovo.Should().NotBeNull();
		resultado.VotoNovo!.Nome.Should().Be("Ana");
		resultado.VotoNovo.Opcoes.Should().Equal(votacao.Opcoes[1].Id);
		resultado.VotoRemovido.Should().BeNull();
		votacao.Versao.Should().Be(2);
		votacao.TemVotos.Should().BeTrue();
	}

	[Fact]
	public void Votar_Secreta_DeNovo_Lanca_VoceJaVotou()
	{
		var votacao = Criar(secreta: true);
		var usuario = Guid.NewGuid();
		var participacao = votacao.Votar(usuario, "Ana", Escolha(votacao, 0), null, null, Agora).ParticipacaoNova;
		var versao = votacao.Versao;

		var votar = () => votacao.Votar(usuario, "Ana", Escolha(votacao, 1), participacao, null, Agora);

		votar.Should().Throw<DomainInvariantException>().WithMessage("Você já votou.");
		votacao.Versao.Should().Be(versao);
		Votos(votacao, 1).Should().Be(0);
	}

	[Fact]
	public void Votar_Secreta_NaoDevolveVotoNominal()
	{
		var votacao = Criar(secreta: true);

		var resultado = votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0), null, null, Agora);

		resultado.VotoNovo.Should().BeNull();
		resultado.VotoRemovido.Should().BeNull();
		resultado.ParticipacaoNova.Should().NotBeNull();
	}

	[Fact]
	public void Votar_Aberta_Trocar_MoveOContador_NaoSomaParticipante()
	{
		var votacao = Criar();
		var usuario = Guid.NewGuid();
		var primeiro = votacao.Votar(usuario, "Ana", Escolha(votacao, 0), null, null, Agora);

		var troca = votacao.Votar(usuario, "Ana", Escolha(votacao, 2), primeiro.ParticipacaoNova, primeiro.VotoNovo, Agora);

		votacao.Participantes.Should().Be(1);
		Votos(votacao, 0).Should().Be(0);
		Votos(votacao, 2).Should().Be(1);
		troca.ParticipacaoNova.Should().BeNull();
		troca.VotoRemovido.Should().BeSameAs(primeiro.VotoNovo);
		troca.VotoNovo.Should().NotBeNull();
		troca.VotoNovo!.Opcoes.Should().Equal(votacao.Opcoes[2].Id);
		votacao.Versao.Should().Be(3);
	}

	[Fact]
	public void Votar_DuasOpcoesSemMultipla_Lanca()
	{
		var votacao = Criar();

		var votar = () => votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0, 1), null, null, Agora);

		votar.Should().Throw<DomainInvariantException>().WithMessage("Esta votação aceita uma escolha só.");
		votacao.Participantes.Should().Be(0);
		votacao.Versao.Should().Be(1);
	}

	[Fact]
	public void Votar_MultiplaDuasOpcoes_SomaAsDuas()
	{
		var votacao = Criar(multipla: true);

		votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0, 2), null, null, Agora);

		Votos(votacao, 0).Should().Be(1);
		Votos(votacao, 1).Should().Be(0);
		Votos(votacao, 2).Should().Be(1);
		votacao.Participantes.Should().Be(1);
	}

	[Fact]
	public void Votar_Nenhuma_Lanca()
	{
		var votacao = Criar();

		var votar = () => votacao.Votar(Guid.NewGuid(), "Ana", new HashSet<Guid>(), null, null, Agora);

		votar.Should().Throw<DomainInvariantException>().WithMessage("Escolha pelo menos uma opção.");
	}

	[Fact]
	public void Votar_OpcaoDeOutraVotacao_Lanca()
	{
		var votacao = Criar();

		var votar = () => votacao.Votar(Guid.NewGuid(), "Ana", new HashSet<Guid> { Guid.NewGuid() }, null, null, Agora);

		votar.Should().Throw<DomainInvariantException>().WithMessage("Opção inválida.");
		votacao.Versao.Should().Be(1);
	}

	[Fact]
	public void Votar_PrazoVencido_Lanca_Encerrada()
	{
		var votacao = Criar(encerraEm: Agora.AddHours(1));

		var votar = () => votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0), null, null, Agora.AddHours(1));

		votar.Should().Throw<DomainInvariantException>().WithMessage("A votação está encerrada.");
		votacao.Participantes.Should().Be(0);
	}

	[Fact]
	public void Encerrar_DepoisNaoVota_EMudarPrazoLanca()
	{
		var votacao = Criar();

		votacao.Encerrar(Agora);

		votacao.EncerradaEm.Should().Be(Agora);
		votacao.Encerrada(Agora).Should().BeTrue();
		var votar = () => votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0), null, null, Agora);
		var prazo = () => votacao.MudarPrazo(Agora.AddDays(1), Agora);
		var encerrarDeNovo = () => votacao.Encerrar(Agora);
		votar.Should().Throw<DomainInvariantException>().WithMessage("A votação está encerrada.");
		prazo.Should().Throw<DomainInvariantException>();
		encerrarDeNovo.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void MudarPrazo_NoPassado_Lanca_ENoFuturoGrava()
	{
		var votacao = Criar();

		var passado = () => votacao.MudarPrazo(Agora, Agora);
		passado.Should().Throw<DomainInvariantException>();

		votacao.MudarPrazo(Agora.AddDays(2), Agora);
		votacao.EncerraEm.Should().Be(Agora.AddDays(2));

		votacao.MudarPrazo(null, Agora);
		votacao.EncerraEm.Should().BeNull();
	}

	[Fact]
	public void TrocarOpcoes_ComVotos_Lanca()
	{
		var votacao = Criar();
		votacao.Votar(Guid.NewGuid(), "Ana", Escolha(votacao, 0), null, null, Agora);

		var trocar = () => votacao.TrocarOpcoes(["X", "Y"], false);

		trocar.Should().Throw<DomainInvariantException>();
		votacao.Opcoes.Should().HaveCount(3);
	}

	[Fact]
	public void TrocarOpcoes_SemVotos_Troca()
	{
		var votacao = Criar();

		votacao.TrocarOpcoes(["X", "Y"], true);

		votacao.Opcoes.Select(o => o.Texto).Should().Equal("X", "Y");
		votacao.Opcoes.Should().OnlyContain(o => o.VotacaoId == votacao.Id);
		votacao.MultiplaEscolha.Should().BeTrue();
	}

	[Fact]
	public void TrocarOpcoes_Invalidas_NaoMudaNada()
	{
		var votacao = Criar();

		var trocar = () => votacao.TrocarOpcoes(["X"], true);

		trocar.Should().Throw<DomainInvariantException>();
		votacao.Opcoes.Should().HaveCount(3);
		votacao.MultiplaEscolha.Should().BeFalse();
	}
}
