using AwesomeAssertions;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Casos de uso dos modelos de processo.</summary>
public class ModelosHandlersTests
{
	private readonly ModeloDeProcessoRepositorioFalso _repositorio = new();
	private readonly SetoresFalsos _setores = new();
	private readonly TrilhaDeAcessoFalsa _trilha = new();
	private readonly Setor _dono;
	private readonly Setor _apoio;

	public ModelosHandlersTests()
	{
		_dono = _setores.Com("Compras", "compras");
		_apoio = _setores.Com("Financeiro", "financeiro");
	}

	private static QuemAge Escritor(params Guid[] setores) =>
		new(Guid.NewGuid(), "Ana Teste", setores.ToHashSet(), new HashSet<Guid>(), false);

	private static QuemAge Leitor(params Guid[] setores) =>
		new(Guid.NewGuid(), "Beto Teste", new HashSet<Guid>(), setores.ToHashSet(), false);

	private SalvarModeloCommand ComandoModelo(QuemAge quem, Guid? id = null, string? nome = "Admissão", Guid? setorId = null,
		QuemPodeAbrir quemPodeAbrir = QuemPodeAbrir.SetorDono, string? descricao = "Fluxo de entrada") =>
		new(id, setorId ?? _dono.Id, nome, descricao, quemPodeAbrir, quem);

	private SalvarEtapaCommand ComandoEtapa(QuemAge quem, Guid modeloId, Guid? etapaId = null, string? nome = "Conferir documentos",
		Guid? setorResponsavelId = null, int prazo = 3, IReadOnlyList<Guid>? dependencias = null, Guid? setorId = null) =>
		new(setorId ?? _dono.Id, modeloId, etapaId, nome, setorResponsavelId ?? _apoio.Id, prazo, "Siga o roteiro", ["Item A", "Item B"], dependencias, quem);

	private CriarModeloHandler Criar() => new(_repositorio, _setores, _trilha);

	private EditarModeloHandler Editar() => new(_repositorio, _trilha);

	private AtivarModeloHandler Ativar() => new(_repositorio, _trilha);

	private ExcluirModeloHandler Excluir() => new(_repositorio, _trilha);

	private SalvarEtapaDoModeloHandler SalvarEtapa() => new(_repositorio, _setores, _trilha);

	private MoverEtapaDoModeloHandler Mover() => new(_repositorio, _trilha);

	private ExcluirEtapaDoModeloHandler ExcluirEtapa() => new(_repositorio, _trilha);

	private ListarModelosDoSetorHandler Listar() => new(_repositorio, _setores);

	private ObterModeloHandler Obter() => new(_repositorio, _setores);

	private ModeloDeProcesso Existente(string nome = "Modelo Existente", Setor? setor = null, bool comEtapas = false)
	{
		var modelo = new ModeloDeProcesso((setor ?? _dono).Id, nome, null, QuemPodeAbrir.SetorDono);

		if (comEtapas)
		{
			foreach (var etapa in new[] { "Primeira", "Segunda", "Terceira" })
			{
				modelo.AdicionarEtapa(new DadosDaEtapa(etapa, _apoio.Id, 2, null, [], null));
			}
		}

		_repositorio.Modelos.Add(modelo);

		return modelo;
	}

	[Fact]
	public async Task Criar_Valido_GravaEAudita()
	{
		var resultado = await Criar().HandleAsync(ComandoModelo(Escritor(_dono.Id), nome: "  Admissão  ", descricao: "  "));

		resultado.IsSuccess.Should().BeTrue();
		var modelo = _repositorio.Modelos.Should().ContainSingle().Subject;
		modelo.Id.Should().Be(resultado.Value);
		modelo.Nome.Should().Be("Admissão");
		modelo.Descricao.Should().BeNull();
		modelo.Ativo.Should().BeTrue();
		var registro = _trilha.Registros.Should().ContainSingle().Subject;
		registro.Verbo.Should().Be("processo-modelo.criar");
		registro.RecursoId.Should().Be(modelo.Id.ToString());
	}

	[Fact]
	public async Task Criar_SemEscritaNoSetor_Recusa()
	{
		var resultado = await Criar().HandleAsync(ComandoModelo(Leitor(_dono.Id)));

		resultado.Error.Should().Be(IntranetErrors.Processos.SetorNotFound);
		_repositorio.Modelos.Should().BeEmpty();
	}

	[Fact]
	public async Task Criar_SetorInexistenteOuInativo_Recusa()
	{
		var inativo = _setores.Com("Antigo", "antigo", ativo: false);

		(await Criar().HandleAsync(ComandoModelo(Escritor(inativo.Id), setorId: inativo.Id)))
			.Error.Should().Be(IntranetErrors.Processos.SetorNotFound);
		var fantasma = Guid.NewGuid();
		(await Criar().HandleAsync(ComandoModelo(Escritor(fantasma), setorId: fantasma)))
			.Error.Should().Be(IntranetErrors.Processos.SetorNotFound);
	}

	[Fact]
	public async Task Criar_AdministradorSemListaDeSetores_Aceita()
	{
		var admin = new QuemAge(Guid.NewGuid(), "Admin Teste", new HashSet<Guid>(), new HashSet<Guid>(), true);

		var resultado = await Criar().HandleAsync(ComandoModelo(admin));

		resultado.IsSuccess.Should().BeTrue();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public async Task Criar_NomeVazio_NomeRequired(string? nome)
	{
		var resultado = await Criar().HandleAsync(ComandoModelo(Escritor(_dono.Id), nome: nome));

		resultado.Error.Should().Be(IntranetErrors.Processos.NomeRequired);
	}

	[Fact]
	public async Task Criar_NomeEDescricaoAcimaDoLimite_Recusa()
	{
		var quem = Escritor(_dono.Id);

		(await Criar().HandleAsync(ComandoModelo(quem, nome: new string('a', ModeloDeProcesso.NomeMaximo + 1))))
			.Error.Code.Should().Be(IntranetErrors.Processos.NomeTooLong(1).Code);
		(await Criar().HandleAsync(ComandoModelo(quem, descricao: new string('a', ModeloDeProcesso.DescricaoMaxima + 1))))
			.Error.Code.Should().Be(IntranetErrors.Processos.DescricaoTooLong(1).Code);
	}

	[Fact]
	public async Task Criar_QuemPodeAbrirInvalido_Recusa()
	{
		var resultado = await Criar().HandleAsync(ComandoModelo(Escritor(_dono.Id), quemPodeAbrir: (QuemPodeAbrir)99));

		resultado.Error.Should().Be(IntranetErrors.Processos.QuemPodeAbrirInvalido);
	}

	[Fact]
	public async Task Criar_NomeRepetidoNoMesmoSetor_Recusa()
	{
		Existente("Admissão");

		var resultado = await Criar().HandleAsync(ComandoModelo(Escritor(_dono.Id), nome: "ADMISSÃO"));

		resultado.Error.Should().Be(IntranetErrors.Processos.NomeEmUso);
		_repositorio.Modelos.Should().ContainSingle();
	}

	[Fact]
	public async Task Criar_MesmoNomeEmOutroSetor_Aceita()
	{
		Existente("Admissão", _apoio);

		var resultado = await Criar().HandleAsync(ComandoModelo(Escritor(_dono.Id), nome: "Admissão"));

		resultado.IsSuccess.Should().BeTrue();
		_repositorio.Modelos.Should().HaveCount(2);
	}

	[Fact]
	public async Task Editar_Valido_AlteraEAudita()
	{
		var modelo = Existente("Antigo");

		var resultado = await Editar().HandleAsync(
			ComandoModelo(Escritor(_dono.Id), modelo.Id, "Novo", quemPodeAbrir: QuemPodeAbrir.QualquerPessoa, descricao: "Outra"));

		resultado.IsSuccess.Should().BeTrue();
		modelo.Nome.Should().Be("Novo");
		modelo.Descricao.Should().Be("Outra");
		modelo.QuemPodeAbrir.Should().Be(QuemPodeAbrir.QualquerPessoa);
		_repositorio.Gravacoes.Should().Be(1);
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-modelo.editar");
	}

	[Fact]
	public async Task Editar_ManterOProprioNome_Aceita()
	{
		var modelo = Existente("Admissão");

		var resultado = await Editar().HandleAsync(ComandoModelo(Escritor(_dono.Id), modelo.Id, "admissão"));

		resultado.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Editar_NomeDeOutroModeloDoSetor_Recusa()
	{
		Existente("Admissão");
		var modelo = Existente("Demissão");

		var resultado = await Editar().HandleAsync(ComandoModelo(Escritor(_dono.Id), modelo.Id, "admissão"));

		resultado.Error.Should().Be(IntranetErrors.Processos.NomeEmUso);
	}

	[Fact]
	public async Task Editar_SemEscrita_ModeloNotFound()
	{
		var modelo = Existente();

		var resultado = await Editar().HandleAsync(ComandoModelo(Leitor(_dono.Id), modelo.Id, "Outro"));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		modelo.Nome.Should().Be("Modelo Existente");
	}

	[Fact]
	public async Task Editar_ModeloDeOutroSetor_ModeloNotFound()
	{
		var modelo = Existente("Alheio", _apoio);

		var resultado = await Editar().HandleAsync(ComandoModelo(Escritor(_dono.Id, _apoio.Id), modelo.Id, "Outro", setorId: _dono.Id));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
	}

	[Fact]
	public async Task Editar_Inexistente_ModeloNotFound()
	{
		var resultado = await Editar().HandleAsync(ComandoModelo(Escritor(_dono.Id), Guid.NewGuid()));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
	}

	[Fact]
	public async Task Ativar_Desativar_AlteraSituacao()
	{
		var modelo = Existente();
		var quem = Escritor(_dono.Id);

		(await Ativar().HandleAsync(_dono.Id, modelo.Id, false, quem)).IsSuccess.Should().BeTrue();
		modelo.Ativo.Should().BeFalse();
		(await Ativar().HandleAsync(_dono.Id, modelo.Id, true, quem)).IsSuccess.Should().BeTrue();
		modelo.Ativo.Should().BeTrue();
		_trilha.Registros.Should().HaveCount(2).And.OnlyContain(r => r.Verbo == "processo-modelo.editar");
	}

	[Fact]
	public async Task Ativar_SemEscrita_ModeloNotFound()
	{
		var modelo = Existente();

		var resultado = await Ativar().HandleAsync(_dono.Id, modelo.Id, false, Leitor(_dono.Id));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		modelo.Ativo.Should().BeTrue();
	}

	[Fact]
	public async Task Excluir_SemCaso_RemoveEAudita()
	{
		var modelo = Existente();

		var resultado = await Excluir().HandleAsync(_dono.Id, modelo.Id, Escritor(_dono.Id));

		resultado.IsSuccess.Should().BeTrue();
		_repositorio.Modelos.Should().BeEmpty();
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-modelo.excluir");
	}

	[Fact]
	public async Task Excluir_ComCaso_Recusa()
	{
		var modelo = Existente();
		_repositorio.ComCaso.Add(modelo.Id);

		var resultado = await Excluir().HandleAsync(_dono.Id, modelo.Id, Escritor(_dono.Id));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloTemCasos);
		resultado.Error.Description.Should().Be("Este modelo já tem casos. Desative-o em vez de excluir.");
		_repositorio.Modelos.Should().ContainSingle();
	}

	[Fact]
	public async Task Excluir_SemEscritaOuOutroSetor_ModeloNotFound()
	{
		var modelo = Existente();

		(await Excluir().HandleAsync(_dono.Id, modelo.Id, Leitor(_dono.Id))).Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		(await Excluir().HandleAsync(_apoio.Id, modelo.Id, Escritor(_apoio.Id))).Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		_repositorio.Modelos.Should().ContainSingle();
	}

	[Fact]
	public async Task SalvarEtapa_Nova_AdicionaNoFimComDependenciaPadrao()
	{
		var modelo = Existente(comEtapas: true);

		var resultado = await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_dono.Id), modelo.Id, nome: "Quarta"));

		resultado.IsSuccess.Should().BeTrue();
		modelo.Etapas.Should().HaveCount(4);
		var etapa = modelo.Etapas[3];
		etapa.Id.Should().Be(resultado.Value);
		etapa.Nome.Should().Be("Quarta");
		etapa.Dependencias.Should().Equal(modelo.Etapas[2].Id);
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-modelo.editar");
	}

	[Fact]
	public async Task SalvarEtapa_Existente_Edita()
	{
		var modelo = Existente(comEtapas: true);
		var alvo = modelo.Etapas[1];

		var resultado = await SalvarEtapa().HandleAsync(
			ComandoEtapa(Escritor(_dono.Id), modelo.Id, alvo.Id, "Renomeada", prazo: 9, dependencias: []));

		resultado.IsSuccess.Should().BeTrue();
		alvo.Nome.Should().Be("Renomeada");
		alvo.PrazoEmDias.Should().Be(9);
		alvo.Dependencias.Should().BeEmpty();
	}

	[Fact]
	public async Task SalvarEtapa_EtapaInexistente_EtapaNotFound()
	{
		var modelo = Existente(comEtapas: true);

		var resultado = await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_dono.Id), modelo.Id, Guid.NewGuid()));

		resultado.Error.Should().Be(IntranetErrors.Processos.EtapaNotFound);
	}

	[Fact]
	public async Task SalvarEtapa_SetorInativo_Recusa()
	{
		var modelo = Existente();
		var inativo = _setores.Com("Antigo", "antigo", ativo: false);

		var resultado = await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_dono.Id), modelo.Id, setorResponsavelId: inativo.Id));

		resultado.Error.Should().Be(IntranetErrors.Processos.SetorInvalido);
		modelo.Etapas.Should().BeEmpty();
	}

	[Fact]
	public async Task SalvarEtapa_SetorInexistente_Recusa()
	{
		var modelo = Existente();

		var resultado = await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_dono.Id), modelo.Id, setorResponsavelId: Guid.NewGuid()));

		resultado.Error.Should().Be(IntranetErrors.Processos.SetorInvalido);
	}

	[Fact]
	public async Task SalvarEtapa_DadosInvalidosNoDominio_ErroEspecificoComAMensagem()
	{
		var modelo = Existente();

		var resultado = await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_dono.Id), modelo.Id, prazo: 0));

		resultado.Error.Code.Should().Be(IntranetErrors.Processos.EtapaInvalida("x").Code);
		resultado.Error.Description.Should().Contain("prazo");
		modelo.Etapas.Should().BeEmpty();
		_repositorio.Gravacoes.Should().Be(0);
	}

	[Fact]
	public async Task SalvarEtapa_SemEscritaOuOutroSetor_ModeloNotFound()
	{
		var modelo = Existente();

		(await SalvarEtapa().HandleAsync(ComandoEtapa(Leitor(_dono.Id), modelo.Id))).Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		(await SalvarEtapa().HandleAsync(ComandoEtapa(Escritor(_apoio.Id), modelo.Id, setorId: _apoio.Id)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		modelo.Etapas.Should().BeEmpty();
	}

	[Fact]
	public async Task Mover_Descer_TrocaComASeguinteEDevolveAfetadas()
	{
		var modelo = Existente(comEtapas: true);

		var resultado = await Mover().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[0].Id, DirecaoDeMovimento.Descer, Escritor(_dono.Id));

		resultado.IsSuccess.Should().BeTrue();
		modelo.Etapas.Select(e => e.Nome).Should().Equal("Segunda", "Primeira", "Terceira");
		resultado.Value.Should().Equal("Segunda");
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-modelo.editar");
	}

	[Fact]
	public async Task Mover_Subir_TrocaComAAnterior()
	{
		var modelo = Existente(comEtapas: true);

		var resultado = await Mover().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[2].Id, DirecaoDeMovimento.Subir, Escritor(_dono.Id));

		resultado.IsSuccess.Should().BeTrue();
		modelo.Etapas.Select(e => e.Nome).Should().Equal("Primeira", "Terceira", "Segunda");
	}

	[Fact]
	public async Task Mover_PrimeiraParaCimaEUltimaParaBaixo_NaoFazNada()
	{
		var modelo = Existente(comEtapas: true);
		var quem = Escritor(_dono.Id);

		var cima = await Mover().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[0].Id, DirecaoDeMovimento.Subir, quem);
		var baixo = await Mover().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[2].Id, DirecaoDeMovimento.Descer, quem);

		cima.IsSuccess.Should().BeTrue();
		cima.Value.Should().BeEmpty();
		baixo.IsSuccess.Should().BeTrue();
		baixo.Value.Should().BeEmpty();
		modelo.Etapas.Select(e => e.Nome).Should().Equal("Primeira", "Segunda", "Terceira");
		_repositorio.Gravacoes.Should().Be(0);
		_trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task Mover_EtapaInexistenteOuSemEscrita_Recusa()
	{
		var modelo = Existente(comEtapas: true);

		(await Mover().HandleAsync(_dono.Id, modelo.Id, Guid.NewGuid(), DirecaoDeMovimento.Subir, Escritor(_dono.Id)))
			.Error.Should().Be(IntranetErrors.Processos.EtapaNotFound);
		(await Mover().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[1].Id, DirecaoDeMovimento.Subir, Leitor(_dono.Id)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
	}

	[Fact]
	public async Task ExcluirEtapa_DevolveNomesQuePerderamDependencia()
	{
		var modelo = Existente(comEtapas: true);

		var resultado = await ExcluirEtapa().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[1].Id, Escritor(_dono.Id));

		resultado.IsSuccess.Should().BeTrue();
		modelo.Etapas.Select(e => e.Nome).Should().Equal("Primeira", "Terceira");
		resultado.Value.Should().Equal("Terceira");
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-modelo.editar");
	}

	[Fact]
	public async Task ExcluirEtapa_InexistenteOuSemEscrita_Recusa()
	{
		var modelo = Existente(comEtapas: true);

		(await ExcluirEtapa().HandleAsync(_dono.Id, modelo.Id, Guid.NewGuid(), Escritor(_dono.Id)))
			.Error.Should().Be(IntranetErrors.Processos.EtapaNotFound);
		(await ExcluirEtapa().HandleAsync(_dono.Id, modelo.Id, modelo.Etapas[1].Id, Leitor(_dono.Id)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		modelo.Etapas.Should().HaveCount(3);
	}

	[Fact]
	public async Task Listar_EscritorVeInativos_LeitorSoAtivos()
	{
		Existente("Ativo");
		Existente("Inativo").Desativar();
		Existente("Outro setor", _apoio);

		var escritor = await Listar().HandleAsync(_dono.Id, Escritor(_dono.Id));
		var leitor = await Listar().HandleAsync(_dono.Id, Leitor(_dono.Id));

		escritor.Select(m => m.Nome).Should().Equal("Ativo", "Inativo");
		escritor.Should().OnlyContain(m => m.PodeEditar);
		leitor.Select(m => m.Nome).Should().Equal("Ativo");
		leitor.Should().OnlyContain(m => !m.PodeEditar);
	}

	[Fact]
	public async Task Obter_MontaDtoComNomeDoSetorEMarcaSetorRemovido()
	{
		var modelo = Existente(comEtapas: true);
		var removido = Guid.NewGuid();
		modelo.AdicionarEtapa(new DadosDaEtapa("Fantasma", removido, 1, null, [], null));

		var resultado = await Obter().HandleAsync(_dono.Id, modelo.Id, Escritor(_dono.Id));

		resultado.IsSuccess.Should().BeTrue();
		resultado.Value.Etapas.Should().HaveCount(4);
		resultado.Value.Etapas[0].NomeDoSetor.Should().Be("Financeiro");
		resultado.Value.Etapas[3].NomeDoSetor.Should().Be("(setor removido)");
		resultado.Value.Etapas[1].Dependencias.Should().Equal(modelo.Etapas[0].Id);
	}

	[Fact]
	public async Task Obter_InativoParaLeitor_OutroSetor_ModeloNotFound()
	{
		var inativo = Existente("Inativo");
		inativo.Desativar();
		var alheio = Existente("Alheio", _apoio);

		(await Obter().HandleAsync(_dono.Id, inativo.Id, Leitor(_dono.Id))).Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		(await Obter().HandleAsync(_dono.Id, inativo.Id, Escritor(_dono.Id))).IsSuccess.Should().BeTrue();
		(await Obter().HandleAsync(_dono.Id, alheio.Id, Escritor(_dono.Id, _apoio.Id))).Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
	}

	[Fact]
	public async Task PodeAbrirCaso_DependeDeAtivoEtapasEQuemPodeAbrir()
	{
		var semEtapas = Existente("Sem etapas");
		var comEtapas = Existente("Com etapas", comEtapas: true);
		var inativo = Existente("Inativo", comEtapas: true);
		inativo.Desativar();
		var aberto = Existente("Aberto", comEtapas: true);
		aberto.Editar("Aberto", null, QuemPodeAbrir.QualquerPessoa);
		var leitor = Leitor(_dono.Id);
		var escritor = Escritor(_dono.Id);

		async Task<bool> PodeAbrir(ModeloDeProcesso modelo, QuemAge quem) =>
			(await Obter().HandleAsync(_dono.Id, modelo.Id, quem)).Value.PodeAbrirCaso;

		(await PodeAbrir(semEtapas, escritor)).Should().BeFalse();
		(await PodeAbrir(inativo, escritor)).Should().BeFalse();
		(await PodeAbrir(comEtapas, escritor)).Should().BeTrue();
		(await PodeAbrir(comEtapas, leitor)).Should().BeFalse();
		(await PodeAbrir(aberto, leitor)).Should().BeTrue();
	}
}
