using AwesomeAssertions;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Regras do caso de processo: abertura, andamento das etapas, cancelamento e versão.</summary>
public class CasoDeProcessoTests
{
	private static readonly Guid SetorA = Guid.NewGuid();
	private static readonly Guid SetorB = Guid.NewGuid();
	private static readonly Autor Pessoa = new(Guid.NewGuid(), "Ana Teste");
	private static readonly DateTimeOffset Agora = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

	private static readonly IReadOnlyDictionary<Guid, string> Nomes =
		new Dictionary<Guid, string> { [SetorA] = "Financeiro", [SetorB] = "Pessoal" };

	private static DateOnly Vencimento(DateTimeOffset abertaEm, int dias) =>
		DateOnly.FromDateTime(abertaEm.UtcDateTime).AddDays(dias);

	private static DadosDaEtapa Dados(string nome, Guid? setor = null, int prazo = 3, IReadOnlyList<string>? itens = null,
		IReadOnlyList<Guid>? dependencias = null) =>
		new(nome, setor ?? SetorA, prazo, "Siga o manual", itens ?? [], dependencias);

	private static CasoDeProcesso Abrir(ModeloDeProcesso modelo) =>
		CasoDeProcesso.Abrir(modelo, Nomes, "Admissão de Beatriz", "Contratação", Pessoa, Agora, Vencimento);

	/// <summary>Fila: cada etapa depende da anterior.</summary>
	private static ModeloDeProcesso ModeloEmFila(int etapas, IReadOnlyList<string>? itens = null)
	{
		var modelo = new ModeloDeProcesso(SetorA, "Admissão", null, QuemPodeAbrir.SetorDono);
		for (var i = 1; i <= etapas; i++)
		{
			modelo.AdicionarEtapa(Dados($"Etapa {i}", itens: itens));
		}

		return modelo;
	}

	/// <summary>1 sem dependência; 2, 3 e 4 dependem da 1; 5 depende de 2 e 4.</summary>
	private static ModeloDeProcesso ModeloEmLeque()
	{
		var modelo = new ModeloDeProcesso(SetorA, "Leque", null, QuemPodeAbrir.SetorDono);
		var e1 = modelo.AdicionarEtapa(Dados("Etapa 1"));
		var e2 = modelo.AdicionarEtapa(Dados("Etapa 2", dependencias: [e1.Id]));
		modelo.AdicionarEtapa(Dados("Etapa 3", setor: SetorB, dependencias: [e1.Id]));
		var e4 = modelo.AdicionarEtapa(Dados("Etapa 4", dependencias: [e1.Id]));
		modelo.AdicionarEtapa(Dados("Etapa 5", dependencias: [e2.Id, e4.Id]));
		return modelo;
	}

	private static EtapaDoCaso Etapa(CasoDeProcesso caso, int numero) => caso.Etapas.Single(e => e.Ordem == numero - 1);

	private static IReadOnlyList<EtapaDoCaso> Concluir(CasoDeProcesso caso, int numero) =>
		caso.ConcluirEtapa(Etapa(caso, numero).Id, null, Pessoa, Agora, Vencimento);

	[Fact]
	public void Abrir_Fila_SoAPrimeiraAbre_ComVencimentoCalculado()
	{
		var caso = Abrir(ModeloEmFila(3));

		caso.Estado.Should().Be(EstadoDoCaso.EmAndamento);
		caso.Etapas.Select(e => e.Estado).Should().Equal(EstadoDaEtapa.Aberta, EstadoDaEtapa.Aguardando, EstadoDaEtapa.Aguardando);
		var primeira = Etapa(caso, 1);
		primeira.AbertaEm.Should().Be(Agora);
		primeira.VenceEm.Should().Be(new DateOnly(2026, 12, 1));
		Etapa(caso, 2).AbertaEm.Should().BeNull();
		Etapa(caso, 2).VenceEm.Should().BeNull();
		caso.AbertoPor.Should().Be(Pessoa);
		caso.AbertoEm.Should().Be(Agora);
		caso.Versao.Should().Be(0);
	}

	[Fact]
	public void Abrir_TresSemDependencia_TodasAbrem()
	{
		var modelo = new ModeloDeProcesso(SetorA, "Paralelo", null, QuemPodeAbrir.SetorDono);
		for (var i = 1; i <= 3; i++)
		{
			modelo.AdicionarEtapa(Dados($"Etapa {i}", dependencias: []));
		}

		var caso = Abrir(modelo);

		caso.Etapas.Should().OnlyContain(e => e.Estado == EstadoDaEtapa.Aberta);
	}

	[Fact]
	public void Abrir_AlterarOModeloDepois_NaoMudaOCaso()
	{
		var modelo = ModeloEmFila(2, itens: ["Conferir documentos"]);
		var caso = Abrir(modelo);
		var idsDoModelo = modelo.Etapas.Select(e => e.Id).ToHashSet();

		modelo.Editar("Outro nome", null, QuemPodeAbrir.QualquerPessoa);
		modelo.EditarEtapa(modelo.Etapas[0].Id, Dados("Renomeada", setor: SetorB, prazo: 9, itens: ["Novo item"], dependencias: []));
		modelo.ExcluirEtapa(modelo.Etapas[1].Id);

		caso.NomeDoModelo.Should().Be("Admissão");
		caso.ModeloId.Should().Be(modelo.Id);
		caso.SetorDonoId.Should().Be(SetorA);
		caso.Etapas.Should().HaveCount(2);
		var primeira = Etapa(caso, 1);
		primeira.Nome.Should().Be("Etapa 1");
		primeira.SetorResponsavelId.Should().Be(SetorA);
		primeira.PrazoEmDias.Should().Be(3);
		primeira.Itens.Select(i => i.Texto).Should().Equal("Conferir documentos");
		primeira.Itens[0].Indice.Should().Be(0);
		primeira.Itens[0].Marcado.Should().BeFalse();
		caso.Etapas.Select(e => e.Id).Should().NotIntersectWith(idsDoModelo);
		Etapa(caso, 2).Dependencias.Should().Equal(primeira.Id);
		caso.Etapas.Should().OnlyContain(e => e.CasoId == caso.Id);
		primeira.Itens.Should().OnlyContain(i => i.EtapaId == primeira.Id);
	}

	[Fact]
	public void Abrir_ModeloSemEtapas_Lanca()
	{
		var modelo = new ModeloDeProcesso(SetorA, "Vazio", null, QuemPodeAbrir.SetorDono);

		var abrir = () => Abrir(modelo);

		abrir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Abrir_SetorSemNome_Lanca()
	{
		var abrir = () => CasoDeProcesso.Abrir(ModeloEmFila(1), new Dictionary<Guid, string>(), "Título", null, Pessoa, Agora, Vencimento);

		abrir.Should().Throw<DomainInvariantException>();
	}

	[Theory]
	[InlineData("  ")]
	[InlineData(null)]
	public void Abrir_TituloVazio_Lanca(string? titulo)
	{
		var abrir = () => CasoDeProcesso.Abrir(ModeloEmFila(1), Nomes, titulo!, null, Pessoa, Agora, Vencimento);

		abrir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Abrir_TituloEDescricaoLongos_Lanca()
	{
		var tituloLongo = () => CasoDeProcesso.Abrir(ModeloEmFila(1), Nomes, new string('t', CasoDeProcesso.TituloMaximo + 1), null, Pessoa, Agora, Vencimento);
		var descricaoLonga = () => CasoDeProcesso.Abrir(ModeloEmFila(1), Nomes, "Título", new string('d', CasoDeProcesso.DescricaoMaxima + 1), Pessoa, Agora, Vencimento);

		tituloLongo.Should().Throw<DomainInvariantException>();
		descricaoLonga.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Concluir_ADaQualAQuintaDepende_SoAbreQuandoASegundaEAQuartaTerminam()
	{
		var caso = Abrir(ModeloEmLeque());

		var abriram = Concluir(caso, 1);
		abriram.Select(e => e.Nome).Should().Equal("Etapa 2", "Etapa 3", "Etapa 4");
		Etapa(caso, 5).Estado.Should().Be(EstadoDaEtapa.Aguardando);

		Concluir(caso, 2).Should().BeEmpty();
		Etapa(caso, 5).Estado.Should().Be(EstadoDaEtapa.Aguardando);

		var apos4 = Concluir(caso, 4);
		apos4.Select(e => e.Nome).Should().Equal("Etapa 5");
		var quinta = Etapa(caso, 5);
		quinta.Estado.Should().Be(EstadoDaEtapa.Aberta);
		quinta.AbertaEm.Should().Be(Agora);
		quinta.VenceEm.Should().Be(new DateOnly(2026, 12, 1));
	}

	[Fact]
	public void Concluir_TerceiraNaoSeguraAQuinta()
	{
		var caso = Abrir(ModeloEmLeque());

		Concluir(caso, 1);
		Concluir(caso, 2);
		var abriram = Concluir(caso, 4);

		Etapa(caso, 3).Estado.Should().Be(EstadoDaEtapa.Aberta);
		abriram.Should().ContainSingle().Which.Nome.Should().Be("Etapa 5");
		caso.Estado.Should().Be(EstadoDoCaso.EmAndamento);
	}

	[Fact]
	public void Concluir_ComItemDesmarcado_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1, itens: ["A", "B"]));
		var etapa = Etapa(caso, 1);
		caso.MarcarItem(etapa.Id, 0, true, Pessoa, Agora);

		var concluir = () => Concluir(caso, 1);

		concluir.Should().Throw<DomainInvariantException>();
		etapa.Estado.Should().Be(EstadoDaEtapa.Aberta);
	}

	[Fact]
	public void Concluir_ComTodosOsItensMarcados_Conclui()
	{
		var caso = Abrir(ModeloEmFila(1, itens: ["A", "B"]));
		var etapa = Etapa(caso, 1);
		caso.MarcarItem(etapa.Id, 0, true, Pessoa, Agora);
		caso.MarcarItem(etapa.Id, 1, true, Pessoa, Agora);

		caso.ConcluirEtapa(etapa.Id, "Feito", Pessoa, Agora.AddHours(1), Vencimento);

		etapa.Estado.Should().Be(EstadoDaEtapa.Concluida);
		etapa.ConcluidaPor.Should().Be(Pessoa);
		etapa.ConcluidaEm.Should().Be(Agora.AddHours(1));
		etapa.ComentarioDaConclusao.Should().Be("Feito");
		etapa.Itens[0].MarcadoPor.Should().Be(Pessoa);
		etapa.Itens[0].MarcadoEm.Should().Be(Agora);
	}

	[Fact]
	public void Concluir_EtapaAguardando_Lanca()
	{
		var caso = Abrir(ModeloEmFila(2));

		var concluir = () => Concluir(caso, 2);

		concluir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Concluir_EtapaDeOutroCaso_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1));

		var concluir = () => caso.ConcluirEtapa(Guid.NewGuid(), null, Pessoa, Agora, Vencimento);

		concluir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Concluir_ComentarioLongo_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1));

		var concluir = () => caso.ConcluirEtapa(Etapa(caso, 1).Id, new string('c', CasoDeProcesso.ComentarioMaximo + 1), Pessoa, Agora, Vencimento);

		concluir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Concluir_Ultima_TerminaOCaso()
	{
		var caso = Abrir(ModeloEmFila(2));
		Concluir(caso, 1);

		var fim = Agora.AddDays(2);
		caso.ConcluirEtapa(Etapa(caso, 2).Id, null, Pessoa, fim, Vencimento);

		caso.Estado.Should().Be(EstadoDoCaso.Concluido);
		caso.TerminadoEm.Should().Be(fim);
	}

	[Fact]
	public void Concluir_QuandoOCasoJaTerminou_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1));
		Concluir(caso, 1);

		var comentar = () => caso.Comentar("Oi", Pessoa, Agora);

		comentar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Cancelar_EtapasNaoConcluidasViramCanceladas_EMarcarDepoisLanca()
	{
		var caso = Abrir(ModeloEmFila(3, itens: ["A"]));
		caso.MarcarItem(Etapa(caso, 1).Id, 0, true, Pessoa, Agora);
		Concluir(caso, 1);
		caso.MarcarItem(Etapa(caso, 2).Id, 0, true, Pessoa, Agora);
		var fim = Agora.AddDays(1);

		caso.Cancelar("Candidato desistiu", Pessoa, fim);

		caso.Estado.Should().Be(EstadoDoCaso.Cancelado);
		caso.MotivoDoCancelamento.Should().Be("Candidato desistiu");
		caso.TerminadoEm.Should().Be(fim);
		caso.Etapas.Select(e => e.Estado).Should().Equal(EstadoDaEtapa.Concluida, EstadoDaEtapa.Cancelada, EstadoDaEtapa.Cancelada);
		var marcar = () => caso.MarcarItem(Etapa(caso, 2).Id, 0, false, Pessoa, Agora);
		marcar.Should().Throw<DomainInvariantException>();
		var cancelarDeNovo = () => caso.Cancelar("Outra vez", Pessoa, Agora);
		cancelarDeNovo.Should().Throw<DomainInvariantException>();
	}

	[Theory]
	[InlineData("  ")]
	[InlineData(null)]
	public void Cancelar_SemMotivo_Lanca(string? motivo)
	{
		var caso = Abrir(ModeloEmFila(1));

		var cancelar = () => caso.Cancelar(motivo!, Pessoa, Agora);

		cancelar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Cancelar_MotivoLongo_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1));

		var cancelar = () => caso.Cancelar(new string('m', CasoDeProcesso.MotivoMaximo + 1), Pessoa, Agora);

		cancelar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void MarcarItem_EtapaConcluida_Lanca()
	{
		var caso = Abrir(ModeloEmFila(2, itens: ["A"]));
		var primeira = Etapa(caso, 1);
		caso.MarcarItem(primeira.Id, 0, true, Pessoa, Agora);
		Concluir(caso, 1);

		var marcar = () => caso.MarcarItem(primeira.Id, 0, false, Pessoa, Agora);

		marcar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void MarcarItem_EtapaAguardando_Lanca()
	{
		var caso = Abrir(ModeloEmFila(2, itens: ["A"]));

		var marcar = () => caso.MarcarItem(Etapa(caso, 2).Id, 0, true, Pessoa, Agora);

		marcar.Should().Throw<DomainInvariantException>();
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(1)]
	public void MarcarItem_IndiceForaDoIntervalo_Lanca(int indice)
	{
		var caso = Abrir(ModeloEmFila(1, itens: ["A"]));

		var marcar = () => caso.MarcarItem(Etapa(caso, 1).Id, indice, true, Pessoa, Agora);

		marcar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void MarcarItem_Desmarcar_LimpaQuemEQuando()
	{
		var caso = Abrir(ModeloEmFila(1, itens: ["A"]));
		var etapa = Etapa(caso, 1);
		caso.MarcarItem(etapa.Id, 0, true, Pessoa, Agora);

		caso.MarcarItem(etapa.Id, 0, false, Pessoa, Agora);

		etapa.Itens[0].Marcado.Should().BeFalse();
		etapa.Itens[0].MarcadoPor.Should().BeNull();
		etapa.Itens[0].MarcadoEm.Should().BeNull();
	}

	[Fact]
	public void Atrasada_SoDepoisDoDiaDoVencimento()
	{
		var caso = Abrir(ModeloEmFila(2));
		var primeira = Etapa(caso, 1);

		primeira.Atrasada(new DateOnly(2026, 12, 1)).Should().BeFalse();
		primeira.Atrasada(new DateOnly(2026, 12, 2)).Should().BeTrue();
		Etapa(caso, 2).Atrasada(new DateOnly(2027, 1, 1)).Should().BeFalse();
		Concluir(caso, 1);
		primeira.Atrasada(new DateOnly(2026, 12, 2)).Should().BeFalse();
	}

	[Fact]
	public void SetorDaEtapa_GuardaONomeCopiado()
	{
		var modelo = ModeloEmLeque();

		var caso = Abrir(modelo);

		Etapa(caso, 1).NomeDoSetor.Should().Be("Financeiro");
		Etapa(caso, 3).NomeDoSetor.Should().Be("Pessoal");
		Etapa(caso, 3).SetorResponsavelId.Should().Be(SetorB);
		caso.SetoresEnvolvidos().Should().BeEquivalentTo([SetorA, SetorB]);
		caso.SetoresEnvolvidos().Should().OnlyHaveUniqueItems();
	}

	[Fact]
	public void Comentar_RegistraAutorETexto_ValidaTexto()
	{
		var caso = Abrir(ModeloEmFila(1));

		caso.Comentar("  Tudo certo  ", Pessoa, Agora);

		var comentario = caso.Comentarios.Should().ContainSingle().Subject;
		comentario.Texto.Should().Be("Tudo certo");
		comentario.Autor.Should().Be(Pessoa);
		comentario.Em.Should().Be(Agora);
		comentario.CasoId.Should().Be(caso.Id);
		var vazio = () => caso.Comentar(" ", Pessoa, Agora);
		var longo = () => caso.Comentar(new string('x', CasoDeProcesso.ComentarioMaximo + 1), Pessoa, Agora);
		vazio.Should().Throw<DomainInvariantException>();
		longo.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Anexar_VinculaAoCaso_EAnexoDeEtapaDeOutroCasoLanca()
	{
		var caso = Abrir(ModeloEmFila(1));
		var anexo = new AnexoDoCaso(Etapa(caso, 1).Id, "contrato.pdf", "application/pdf", 1024, "casos/contrato.bin", "chave", Pessoa, Agora);

		caso.Anexar(anexo);

		caso.Anexos.Should().ContainSingle().Which.CasoId.Should().Be(caso.Id);
		var alheio = new AnexoDoCaso(Guid.NewGuid(), "x.pdf", "application/pdf", 1, "x.bin", "chave", Pessoa, Agora);
		var anexar = () => caso.Anexar(alheio);
		anexar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Anexar_CasoCancelado_Lanca()
	{
		var caso = Abrir(ModeloEmFila(1));
		caso.Cancelar("Desistência", Pessoa, Agora);
		var versao = caso.Versao;

		var anexar = () => caso.Anexar(new AnexoDoCaso(null, "a.pdf", "application/pdf", 1, "a.bin", "chave", Pessoa, Agora));

		anexar.Should().Throw<DomainInvariantException>();
		caso.Anexos.Should().BeEmpty();
		caso.Versao.Should().Be(versao);
	}

	[Fact]
	public void RegistrarAvisoDeAtraso_MarcaESomaVersao()
	{
		var caso = Abrir(ModeloEmFila(1));
		var etapa = Etapa(caso, 1);

		caso.RegistrarAvisoDeAtraso(etapa.Id);

		etapa.AvisoDeAtrasoEnviado.Should().BeTrue();
		caso.Versao.Should().Be(1);
	}

	[Fact]
	public void RegistrarAvisoDeAtraso_DeNovo_NaoMudaNada()
	{
		var caso = Abrir(ModeloEmFila(1));
		var etapa = Etapa(caso, 1);
		caso.RegistrarAvisoDeAtraso(etapa.Id);

		caso.RegistrarAvisoDeAtraso(etapa.Id);

		etapa.AvisoDeAtrasoEnviado.Should().BeTrue();
		caso.Versao.Should().Be(1);
	}

	[Fact]
	public void RegistrarAvisoDeAtraso_EtapaConcluida_Lanca()
	{
		var caso = Abrir(ModeloEmFila(2));
		var primeira = Etapa(caso, 1);
		Concluir(caso, 1);

		var registrar = () => caso.RegistrarAvisoDeAtraso(primeira.Id);

		registrar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void TodaMudanca_SomaVersao()
	{
		var caso = Abrir(ModeloEmFila(2, itens: ["A"]));
		var etapa = Etapa(caso, 1);
		caso.Versao.Should().Be(0);

		caso.MarcarItem(etapa.Id, 0, true, Pessoa, Agora);
		caso.Versao.Should().Be(1);

		caso.Comentar("Oi", Pessoa, Agora);
		caso.Versao.Should().Be(2);

		caso.Anexar(new AnexoDoCaso(null, "a.pdf", "application/pdf", 1, "a.bin", "chave", Pessoa, Agora));
		caso.Versao.Should().Be(3);

		Concluir(caso, 1);
		caso.Versao.Should().Be(4);

		caso.Cancelar("Desistência", Pessoa, Agora);
		caso.Versao.Should().Be(5);
	}
}
