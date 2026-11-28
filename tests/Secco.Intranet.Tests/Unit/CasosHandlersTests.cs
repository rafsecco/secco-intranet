using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Casos de uso dos casos de processo: abrir, marcar, concluir, cancelar, comentar, consultar e o painel.</summary>
public class CasosHandlersTests
{
	// 12h em São Paulo (UTC-3) em 1º de março de 2027.
	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 15, 0, 0, TimeSpan.Zero);

	private readonly ModeloDeProcessoRepositorioFalso _modelos = new();
	private readonly CasoDeProcessoRepositorioFalso _casos = new();
	private readonly SetoresFalsos _setores = new();
	private readonly ArquivoStoreFalso _arquivos = new();
	private readonly AvisosDeProcessoFalsos _avisos = new();
	private readonly TrilhaDeAcessoFalsa _trilha = new();
	private readonly FakeTimeProvider _tempo = new(Agora);
	private readonly DocumentoOptions _opcoes = new();
	private readonly RelogioDeProcessos _relogio;
	private readonly Setor _rh;
	private readonly Setor _ti;
	private readonly Setor _financeiro;
	private readonly Guid _anaId = Guid.NewGuid();

	public CasosHandlersTests()
	{
		_relogio = new RelogioDeProcessos(_tempo, new ProcessosOptions());
		_rh = _setores.Com("Recursos Humanos", "rh");
		_ti = _setores.Com("Tecnologia", "ti");
		_financeiro = _setores.Com("Financeiro", "financeiro");
	}

	private AbrirCasoHandler Abrir(ILogger<AbrirCasoHandler>? logger = null) =>
		new(_modelos, _casos, _setores, _arquivos, _opcoes, _relogio, _avisos, _trilha, logger ?? new LoggerCapturador<AbrirCasoHandler>());

	private MarcarItemHandler Marcar() => new(_casos, _setores, _relogio);

	private ConcluirEtapaHandler Concluir(ILogger<ConcluirEtapaHandler>? logger = null) =>
		new(_casos, _setores, _arquivos, _opcoes, _relogio, _avisos, _trilha, logger ?? new LoggerCapturador<ConcluirEtapaHandler>());

	private CancelarCasoHandler Cancelar() => new(_casos, _relogio, _avisos, _trilha, new LoggerCapturador<CancelarCasoHandler>());

	private ComentarCasoHandler Comentar() => new(_casos, _arquivos, _opcoes, _relogio, _trilha, new LoggerCapturador<ComentarCasoHandler>());

	private ObterCasoHandler Obter() => new(_casos, _setores, _relogio);

	private ListarPainelDeProcessosHandler Painel() => new(_casos, _modelos, _setores, _relogio);

	private static QuemAge Escritor(Guid usuario, params Guid[] setores) =>
		new(usuario, "Pessoa Teste", setores.ToHashSet(), new HashSet<Guid>(), false);

	private static QuemAge Admin() => new(Guid.NewGuid(), "Admin Teste", new HashSet<Guid>(), new HashSet<Guid>(), true);

	private static QuemAge Qualquer() => Escritor(Guid.NewGuid());

	private static IReadOnlyList<AnexoEnviado> SemAnexos => [];

	private static AnexoEnviado Anexo(string nome = "nota.txt", string conteudo = "texto do anexo")
	{
		var bytes = Encoding.UTF8.GetBytes(conteudo);

		return new AnexoEnviado(nome, "application/x-qualquer", bytes.Length, new MemoryStream(bytes));
	}

	/// <summary>Modelo de duas etapas em fila: "Reunir documentos" (RH, 2 itens) e "Criar acessos" (TI, sem itens).</summary>
	private ModeloDeProcesso ModeloEmFila(QuemPodeAbrir quem = QuemPodeAbrir.SetorDono, bool ativo = true, int prazoDaPrimeira = 2)
	{
		var modelo = new ModeloDeProcesso(_rh.Id, "Admissão", "Entrada de pessoas", quem);
		modelo.AdicionarEtapa(new DadosDaEtapa("Reunir documentos", _rh.Id, prazoDaPrimeira, "**Siga** o roteiro", ["Contrato", "Documento"], null));
		modelo.AdicionarEtapa(new DadosDaEtapa("Criar acessos", _ti.Id, 3, null, [], null));

		if (ativo)
		{
			modelo.Ativar();
		}
		else
		{
			modelo.Desativar();
		}

		_modelos.Modelos.Add(modelo);

		return modelo;
	}

	private Dictionary<Guid, string> Nomes() => _setores.Setores.ToDictionary(s => s.Id, s => s.Nome);

	/// <summary>Caso já aberto (fora do handler), aberto pela pessoa informada.</summary>
	private CasoDeProcesso NovoCaso(ModeloDeProcesso modelo, Guid? abertoPor = null, string titulo = "Admissão de Fulano")
	{
		var caso = CasoDeProcesso.Abrir(
			modelo, Nomes(), titulo, "Descrição", new Autor(abertoPor ?? _anaId, "Ana Teste"), Agora, _relogio.CalcularVencimento);
		_casos.Casos.Add(caso);

		return caso;
	}

	private static void MarcarTudo(CasoDeProcesso caso, int ordem)
	{
		var etapa = caso.Etapas.Single(e => e.Ordem == ordem);

		for (var i = 0; i < etapa.Itens.Count; i++)
		{
			caso.MarcarItem(etapa.Id, i, true, new Autor(Guid.NewGuid(), "Quem Marcou"), Agora);
		}
	}

	// ---------- Abrir ----------

	[Fact]
	public async Task Abrir_SetorDonoEscreve_AbreAudita_EGravaOCaso()
	{
		var modelo = ModeloEmFila();
		var quem = Escritor(_anaId, _rh.Id);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "  Admissão de Fulano ", "Detalhes", SemAnexos, quem));

		resultado.IsSuccess.Should().BeTrue();
		var caso = _casos.Casos.Should().ContainSingle().Subject;
		caso.Id.Should().Be(resultado.Value);
		caso.Titulo.Should().Be("Admissão de Fulano");
		caso.AbertoPor.Should().Be(new Autor(_anaId, "Pessoa Teste"));
		caso.AbertoEm.Should().Be(Agora);
		caso.Etapas.Single(e => e.Ordem == 0).Estado.Should().Be(EstadoDaEtapa.Aberta);
		var registro = _trilha.Registros.Should().ContainSingle().Subject;
		registro.Verbo.Should().Be("processo-caso.abrir");
		registro.Recurso.Should().Be("processo-caso");
		registro.RecursoId.Should().Be(caso.Id.ToString());
		registro.Metadata.Should().NotContain("Admissão de Fulano");
	}

	[Fact]
	public async Task Abrir_QualquerPessoa_AceitaQualquerQuem()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, SemAnexos, Qualquer()));

		resultado.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Abrir_SetorDonoSemEscritaNele_ModeloNotFound()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.SetorDono);
		var leitor = new QuemAge(_anaId, "Leitora", new HashSet<Guid>(), new HashSet<Guid> { _rh.Id }, false);

		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, SemAnexos, leitor)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, SemAnexos, Escritor(_anaId, _ti.Id))))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		_casos.Casos.Should().BeEmpty();
	}

	[Fact]
	public async Task Abrir_ModeloInativoOuInexistente_ModeloNotFound()
	{
		var inativo = ModeloEmFila(ativo: false);
		var quem = Escritor(_anaId, _rh.Id);

		(await Abrir().HandleAsync(new AbrirCasoCommand(inativo.Id, "Caso", null, SemAnexos, quem)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
		(await Abrir().HandleAsync(new AbrirCasoCommand(Guid.NewGuid(), "Caso", null, SemAnexos, quem)))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);
	}

	[Fact]
	public async Task Abrir_ModeloSemEtapas_ModeloSemEtapas()
	{
		var vazio = new ModeloDeProcesso(_rh.Id, "Vazio", null, QuemPodeAbrir.QualquerPessoa);
		vazio.Ativar();
		_modelos.Modelos.Add(vazio);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(vazio.Id, "Caso", null, SemAnexos, Qualquer()));

		resultado.Error.Should().Be(IntranetErrors.Processos.ModeloSemEtapas);
	}

	[Fact]
	public async Task Abrir_SemTitulo_TituloRequired()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);

		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "   ", null, SemAnexos, Qualquer())))
			.Error.Should().Be(IntranetErrors.Processos.TituloRequired);
		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, new string('x', CasoDeProcesso.TituloMaximo + 1), null, SemAnexos, Qualquer())))
			.Error.Code.Should().Be(IntranetErrors.Processos.CasoInvalido("x").Code);
	}

	[Fact]
	public async Task Abrir_FilaEParalelo_AvisaAsEtapasAbertas()
	{
		var modelo = new ModeloDeProcesso(_rh.Id, "Paralelo", null, QuemPodeAbrir.QualquerPessoa);
		modelo.AdicionarEtapa(new DadosDaEtapa("Primeira", _rh.Id, 1, null, [], null));
		modelo.AdicionarEtapa(new DadosDaEtapa("Em paralelo", _ti.Id, 1, null, [], []));
		modelo.AdicionarEtapa(new DadosDaEtapa("Depois", _financeiro.Id, 1, null, [], null));
		modelo.Ativar();
		_modelos.Modelos.Add(modelo);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, SemAnexos, Qualquer()));

		resultado.IsSuccess.Should().BeTrue();
		var avisadas = _avisos.EtapasAbertas.Should().ContainSingle().Subject;
		avisadas.Select(e => e.Nome).Should().BeEquivalentTo("Primeira", "Em paralelo");
	}

	[Fact]
	public async Task Abrir_ComAnexo_GravaNaPastaDeProcessosELigaAoCasoSemEtapa()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, [Anexo("nota.txt")], Qualquer()));

		resultado.IsSuccess.Should().BeTrue();
		_arquivos.Gravados.Should().ContainSingle().Which.Pasta.Should().Be("processos/anexos");
		var anexo = _casos.Casos.Single().Anexos.Should().ContainSingle().Subject;
		anexo.EtapaId.Should().BeNull();
		anexo.NomeDoArquivo.Should().Be("nota.txt");
		anexo.TipoDeConteudo.Should().Be("text/plain");
		anexo.CaminhoRelativo.Should().Be(_arquivos.Gravados.Single().Caminho);
	}

	[Fact]
	public async Task Abrir_AnexoAcimaDoLimite_AnexoGrandeDemais_ENadaGravado()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);
		var grande = new AnexoEnviado("grande.txt", "text/plain", _opcoes.TamanhoMaximoBytes + 1, new MemoryStream([1, 2, 3]));

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, [Anexo(), grande], Qualquer()));

		resultado.Error.Code.Should().Be(IntranetErrors.Processos.AnexoGrandeDemais(1).Code);
		_arquivos.Gravados.Should().BeEmpty();
		_casos.Casos.Should().BeEmpty();
	}

	[Fact]
	public async Task Abrir_AnexoDeTipoNaoAceito_AnexoNaoAceito()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);

		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, [Anexo("falso.pdf", "isto não é um pdf")], Qualquer())))
			.Error.Should().Be(IntranetErrors.Processos.AnexoNaoAceito);
		(await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, [Anexo("programa.exe")], Qualquer())))
			.Error.Should().Be(IntranetErrors.Processos.AnexoNaoAceito);
		_arquivos.Gravados.Should().BeEmpty();
	}

	[Fact]
	public async Task Abrir_FalhaAoSalvar_RemoveOsArquivosEPropaga()
	{
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa);
		var falho = new CasoFalhoNoAdd(_casos);
		var handler = new AbrirCasoHandler(
			_modelos, falho, _setores, _arquivos, _opcoes, _relogio, _avisos, _trilha, new LoggerCapturador<AbrirCasoHandler>());

		var acao = async () => await handler.HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, [Anexo()], Qualquer()));

		await acao.Should().ThrowAsync<InvalidOperationException>();
		_arquivos.Removidos.Should().Equal(_arquivos.Gravados.Select(g => g.Caminho));
		_avisos.EtapasAbertas.Should().BeEmpty();
	}

	[Fact]
	public async Task Vencimento_UsaOFusoConfigurado()
	{
		// 01h UTC de 2 de março é 22h de 1º de março em São Paulo: três dias de prazo vencem em 4 de março, não em 5.
		_tempo.SetUtcNow(new DateTimeOffset(2027, 3, 2, 1, 0, 0, TimeSpan.Zero));
		var modelo = ModeloEmFila(QuemPodeAbrir.QualquerPessoa, prazoDaPrimeira: 3);

		var resultado = await Abrir().HandleAsync(new AbrirCasoCommand(modelo.Id, "Caso", null, SemAnexos, Qualquer()));

		resultado.IsSuccess.Should().BeTrue();
		var etapa = _casos.Casos.Single().Etapas.Single(e => e.Ordem == 0);
		etapa.VenceEm.Should().Be(new DateOnly(2027, 3, 4));
		etapa.AbertaEm!.Value.Offset.Should().Be(TimeSpan.Zero);
	}

	[Fact]
	public void RelogioDeProcessos_FusoDeOutroLugar_MudaODia()
	{
		var tokyo = new RelogioDeProcessos(_tempo, new ProcessosOptions { FusoHorario = "Asia/Tokyo" });

		// 15h UTC é meia-noite seguinte em Tóquio.
		tokyo.CalcularVencimento(Agora, 1).Should().Be(new DateOnly(2027, 3, 3));
		tokyo.Hoje().Should().Be(new DateOnly(2027, 3, 2));
		new ProcessosOptions().FusoHorario.Should().Be("America/Sao_Paulo");
		ProcessosOptions.SectionKey.Should().Be("Intranet:Processos");
	}

	// ---------- Marcar item ----------

	[Fact]
	public async Task Marcar_QuemEscreveNoSetorDaEtapa_MarcaEDesmarca()
	{
		var caso = NovoCaso(ModeloEmFila());
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);
		var quem = Escritor(Guid.NewGuid(), _rh.Id);

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 0, true, quem))).IsSuccess.Should().BeTrue();
		etapa.Itens[0].Marcado.Should().BeTrue();
		etapa.Itens[0].MarcadoPor!.Nome.Should().Be("Pessoa Teste");

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 0, false, quem))).IsSuccess.Should().BeTrue();
		etapa.Itens[0].Marcado.Should().BeFalse();
		_casos.Gravacoes.Should().Be(2);
	}

	[Fact]
	public async Task Marcar_QuemVeMasNaoEDoSetorDaEtapa_EtapaDeOutroSetor()
	{
		var caso = NovoCaso(ModeloEmFila());
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);
		var dosAcessos = Escritor(Guid.NewGuid(), _ti.Id);

		var resultado = await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 0, true, dosAcessos));

		resultado.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		etapa.Itens[0].Marcado.Should().BeFalse();
	}

	[Fact]
	public async Task Marcar_QuemNaoVeOCaso_CasoNotFound()
	{
		var caso = NovoCaso(ModeloEmFila());
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 0, true, Escritor(Guid.NewGuid(), _financeiro.Id))))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		(await Marcar().HandleAsync(new MarcarItemCommand(Guid.NewGuid(), etapa.Id, 0, true, Admin())))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
	}

	[Fact]
	public async Task Marcar_EtapaInexistente_EtapaDoCasoNotFound()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, Guid.NewGuid(), 0, true, Admin())))
			.Error.Should().Be(IntranetErrors.Processos.EtapaDoCasoNotFound);
	}

	[Fact]
	public async Task Marcar_EtapaQueAindaNaoAbriu_EtapaNaoAberta()
	{
		var caso = NovoCaso(ModeloEmFila());
		var segunda = caso.Etapas.Single(e => e.Ordem == 1);

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, segunda.Id, 0, true, Escritor(Guid.NewGuid(), _ti.Id))))
			.Error.Should().Be(IntranetErrors.Processos.EtapaNaoAberta);
	}

	[Fact]
	public async Task Marcar_CasoEncerrado_CasoEncerrado()
	{
		var caso = NovoCaso(ModeloEmFila());
		caso.Cancelar("Desistência", new Autor(_anaId, "Ana"), Agora);
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 0, true, Escritor(Guid.NewGuid(), _rh.Id))))
			.Error.Should().Be(IntranetErrors.Processos.CasoEncerrado);
	}

	[Fact]
	public async Task Marcar_IndiceInexistente_CasoInvalido()
	{
		var caso = NovoCaso(ModeloEmFila());
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);

		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, etapa.Id, 9, true, Escritor(Guid.NewGuid(), _rh.Id))))
			.Error.Code.Should().Be(IntranetErrors.Processos.CasoInvalido("x").Code);
	}

	[Fact]
	public async Task Desmarcar_ItemDeEtapaConcluida_Recusa()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		caso.ConcluirEtapa(primeira.Id, null, new Autor(_anaId, "Ana"), Agora, _relogio.CalcularVencimento);

		var resultado = await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, primeira.Id, 0, false, Escritor(Guid.NewGuid(), _rh.Id)));

		resultado.Error.Should().Be(IntranetErrors.Processos.EtapaNaoAberta);
		primeira.Itens[0].Marcado.Should().BeTrue();
	}

	// ---------- Concluir etapa ----------

	[Fact]
	public async Task Concluir_ItemDesmarcado_ItensPendentes()
	{
		var caso = NovoCaso(ModeloEmFila());
		var etapa = caso.Etapas.Single(e => e.Ordem == 0);

		var resultado = await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, etapa.Id, null, SemAnexos, Escritor(Guid.NewGuid(), _rh.Id)));

		resultado.Error.Should().Be(IntranetErrors.Processos.ItensPendentes);
		etapa.Estado.Should().Be(EstadoDaEtapa.Aberta);
	}

	[Fact]
	public async Task Concluir_AbreASeguinte_EAvisa()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		var quem = Escritor(Guid.NewGuid(), _rh.Id);

		var resultado = await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, "  Tudo certo  ", SemAnexos, quem));

		resultado.IsSuccess.Should().BeTrue();
		primeira.Estado.Should().Be(EstadoDaEtapa.Concluida);
		primeira.ComentarioDaConclusao.Should().Be("Tudo certo");
		primeira.ConcluidaPor!.Nome.Should().Be("Pessoa Teste");
		caso.Etapas.Single(e => e.Ordem == 1).Estado.Should().Be(EstadoDaEtapa.Aberta);
		_avisos.EtapasAbertas.Should().ContainSingle().Which.Select(e => e.Nome).Should().Equal("Criar acessos");
		_avisos.CasosTerminados.Should().BeEmpty();
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-caso.concluir-etapa");
		_casos.Travas.Should().Be(1);
	}

	[Fact]
	public async Task Concluir_Ultima_AvisaQuemAbriu()
	{
		var caso = NovoCaso(ModeloEmFila());
		MarcarTudo(caso, 0);
		caso.ConcluirEtapa(caso.Etapas.Single(e => e.Ordem == 0).Id, null, new Autor(Guid.NewGuid(), "Outro"), Agora, _relogio.CalcularVencimento);
		var ultima = caso.Etapas.Single(e => e.Ordem == 1);

		var resultado = await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, ultima.Id, null, SemAnexos, Escritor(Guid.NewGuid(), _ti.Id)));

		resultado.IsSuccess.Should().BeTrue();
		caso.Estado.Should().Be(EstadoDoCaso.Concluido);
		var avisado = _avisos.CasosTerminados.Should().ContainSingle().Subject;
		avisado.AbertoPor.UsuarioId.Should().Be(_anaId);
		_avisos.EtapasAbertas.Should().BeEmpty();
	}

	[Fact]
	public async Task Concluir_ComAnexo_LigaOArquivoAEtapa()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);

		var resultado = await Concluir().HandleAsync(
			new ConcluirEtapaCommand(caso.Id, primeira.Id, null, [Anexo("contrato.txt")], Escritor(Guid.NewGuid(), _rh.Id)));

		resultado.IsSuccess.Should().BeTrue();
		caso.Anexos.Should().ContainSingle().Which.EtapaId.Should().Be(primeira.Id);
		_arquivos.Removidos.Should().BeEmpty();
	}

	[Fact]
	public async Task Concluir_ConcluindoAUltimaComAnexo_AnexoEntraNoCaso()
	{
		var caso = NovoCaso(ModeloEmFila());
		MarcarTudo(caso, 0);
		caso.ConcluirEtapa(caso.Etapas.Single(e => e.Ordem == 0).Id, null, new Autor(Guid.NewGuid(), "Outro"), Agora, _relogio.CalcularVencimento);
		var ultima = caso.Etapas.Single(e => e.Ordem == 1);

		var resultado = await Concluir().HandleAsync(
			new ConcluirEtapaCommand(caso.Id, ultima.Id, null, [Anexo()], Escritor(Guid.NewGuid(), _ti.Id)));

		resultado.IsSuccess.Should().BeTrue();
		caso.Estado.Should().Be(EstadoDoCaso.Concluido);
		caso.Anexos.Should().ContainSingle().Which.EtapaId.Should().Be(ultima.Id);
	}

	[Fact]
	public async Task Concluir_RegraRecusa_RemoveOsArquivosGravados()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		var gravacoesAntes = _casos.Gravacoes;

		// Comentário acima do limite: o domínio recusa depois de os arquivos já estarem no armazenamento.
		var resultado = await Concluir().HandleAsync(new ConcluirEtapaCommand(
			caso.Id, primeira.Id, new string('x', CasoDeProcesso.ComentarioMaximo + 1), [Anexo("a.txt"), Anexo("b.txt")], Escritor(Guid.NewGuid(), _rh.Id)));

		resultado.Error.Code.Should().Be(IntranetErrors.Processos.CasoInvalido("x").Code);
		_arquivos.Gravados.Should().HaveCount(2);
		_arquivos.Removidos.Should().BeEquivalentTo(_arquivos.Gravados.Select(g => g.Caminho));
		_casos.Gravacoes.Should().Be(gravacoesAntes);
		_avisos.EtapasAbertas.Should().BeEmpty();
		_trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task Concluir_QuemNaoPodeAgir_RemoveOsArquivosGravados()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);

		var resultado = await Concluir().HandleAsync(
			new ConcluirEtapaCommand(caso.Id, primeira.Id, null, [Anexo()], Escritor(Guid.NewGuid(), _ti.Id)));

		resultado.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		_arquivos.Removidos.Should().HaveCount(1);
		caso.Anexos.Should().BeEmpty();
	}

	[Fact]
	public async Task Concluir_FalhaAoSalvar_RemoveOsArquivosEPropaga()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		_casos.FalhaAoGravar = new InvalidOperationException("banco fora do ar");

		var acao = async () => await Concluir().HandleAsync(
			new ConcluirEtapaCommand(caso.Id, primeira.Id, null, [Anexo()], Escritor(Guid.NewGuid(), _rh.Id)));

		await acao.Should().ThrowAsync<InvalidOperationException>();
		_arquivos.Removidos.Should().HaveCount(1);
		_avisos.EtapasAbertas.Should().BeEmpty();
		_trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task AvisoFalha_NaoDesfazAConclusao()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		_avisos.Falhar = true;
		var log = new LoggerCapturador<ConcluirEtapaHandler>();

		var resultado = await Concluir(log).HandleAsync(
			new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Escritor(Guid.NewGuid(), _rh.Id)));

		resultado.IsSuccess.Should().BeTrue();
		primeira.Estado.Should().Be(EstadoDaEtapa.Concluida);
		_trilha.Registros.Should().ContainSingle();
		log.Entradas.Should().ContainSingle(e => e.Nivel == LogLevel.Warning && e.Excecao is InvalidOperationException);
	}

	[Fact]
	public async Task Concluir_OutroSetorQueVe_EtapaDeOutroSetor_EAdministradorConclui()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);

		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Escritor(Guid.NewGuid(), _ti.Id))))
			.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Admin())))
			.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task SetorResponsavelInativo_SoAdministradorConclui()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		_rh.Desativar();
		var doSetor = Escritor(Guid.NewGuid(), _rh.Id);

		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, doSetor)))
			.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		(await Marcar().HandleAsync(new MarcarItemCommand(caso.Id, primeira.Id, 0, false, doSetor)))
			.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Admin())))
			.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task SetorResponsavelRemovido_SoAdministradorConclui()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		_setores.Setores.Remove(_rh);

		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Escritor(Guid.NewGuid(), _rh.Id))))
			.Error.Should().Be(IntranetErrors.Processos.EtapaDeOutroSetor);
		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, Admin())))
			.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Concluir_EtapaJaConcluida_EtapaNaoAberta_ECasoEncerrado()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		MarcarTudo(caso, 0);
		var quem = Escritor(Guid.NewGuid(), _rh.Id);

		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, quem))).IsSuccess.Should().BeTrue();
		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, quem)))
			.Error.Should().Be(IntranetErrors.Processos.EtapaNaoAberta);

		caso.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora);
		(await Concluir().HandleAsync(new ConcluirEtapaCommand(caso.Id, primeira.Id, null, SemAnexos, quem)))
			.Error.Should().Be(IntranetErrors.Processos.CasoEncerrado);
	}

	// ---------- Cancelar ----------

	[Fact]
	public async Task Cancelar_QuemAbriu_CancelaAvisaEAudita()
	{
		var caso = NovoCaso(ModeloEmFila());

		var resultado = await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "  Pedido por engano ", Escritor(_anaId)));

		resultado.IsSuccess.Should().BeTrue();
		caso.Estado.Should().Be(EstadoDoCaso.Cancelado);
		caso.MotivoDoCancelamento.Should().Be("Pedido por engano");
		_avisos.CasosTerminados.Should().ContainSingle();
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-caso.cancelar");
	}

	[Fact]
	public async Task Cancelar_QuemEscreveNoSetorDono_Cancela()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "Motivo", Escritor(Guid.NewGuid(), _rh.Id)))).IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Cancelar_QuemSoVePorUmaEtapa_CancelamentoNaoPermitido()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "Motivo", Escritor(Guid.NewGuid(), _ti.Id))))
			.Error.Should().Be(IntranetErrors.Processos.CancelamentoNaoPermitido);
		caso.Estado.Should().Be(EstadoDoCaso.EmAndamento);
	}

	[Fact]
	public async Task Cancelar_QuemNaoVe_CasoNotFound()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "Motivo", Escritor(Guid.NewGuid(), _financeiro.Id))))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
	}

	[Fact]
	public async Task Cancelar_SemMotivo_MotivoRequired()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "  ", Escritor(_anaId))))
			.Error.Should().Be(IntranetErrors.Processos.MotivoRequired);
		caso.Estado.Should().Be(EstadoDoCaso.EmAndamento);
	}

	[Fact]
	public async Task Cancelar_CasoEncerrado_CasoEncerrado()
	{
		var caso = NovoCaso(ModeloEmFila());
		caso.Cancelar("Antes", new Autor(_anaId, "Ana"), Agora);

		(await Cancelar().HandleAsync(new CancelarCasoCommand(caso.Id, "Outra vez", Escritor(_anaId))))
			.Error.Should().Be(IntranetErrors.Processos.CasoEncerrado);
	}

	// ---------- Comentar ----------

	[Fact]
	public async Task Comentar_QuemVe_GravaComAnexoLigadoAoCaso()
	{
		var caso = NovoCaso(ModeloEmFila());

		var resultado = await Comentar().HandleAsync(
			new ComentarCasoCommand(caso.Id, " Faltou o RG ", [Anexo("rg.txt")], Escritor(Guid.NewGuid(), _ti.Id)));

		resultado.IsSuccess.Should().BeTrue();
		caso.Comentarios.Should().ContainSingle().Which.Texto.Should().Be("Faltou o RG");
		caso.Anexos.Should().ContainSingle().Which.EtapaId.Should().BeNull();
		_trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("processo-caso.comentar");
	}

	[Fact]
	public async Task Comentar_Recusas_NaoGravamEApagamOsArquivos()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Comentar().HandleAsync(new ComentarCasoCommand(caso.Id, " ", [Anexo()], Escritor(_anaId))))
			.Error.Should().Be(IntranetErrors.Processos.ComentarioRequired);
		(await Comentar().HandleAsync(new ComentarCasoCommand(caso.Id, "Oi", [Anexo()], Escritor(Guid.NewGuid(), _financeiro.Id))))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		_arquivos.Removidos.Should().HaveCount(1);

		caso.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora);
		(await Comentar().HandleAsync(new ComentarCasoCommand(caso.Id, "Oi", [Anexo()], Escritor(_anaId))))
			.Error.Should().Be(IntranetErrors.Processos.CasoEncerrado);
		_arquivos.Removidos.Should().HaveCount(2);
		caso.Comentarios.Should().BeEmpty();
		caso.Anexos.Should().BeEmpty();
	}

	// ---------- Obter ----------

	[Fact]
	public async Task Obter_QuemNaoVe_CasoNotFound()
	{
		var caso = NovoCaso(ModeloEmFila());

		(await Obter().HandleAsync(caso.Id, Escritor(Guid.NewGuid(), _financeiro.Id))).Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		(await Obter().HandleAsync(Guid.NewGuid(), Admin())).Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
	}

	[Fact]
	public async Task Obter_QuemAbriuSemSetor_Ve_ESemPodeAgir()
	{
		var caso = NovoCaso(ModeloEmFila());

		var resultado = await Obter().HandleAsync(caso.Id, Escritor(_anaId));

		resultado.IsSuccess.Should().BeTrue();
		var dto = resultado.Value;
		dto.Titulo.Should().Be("Admissão de Fulano");
		dto.AbertoPorNome.Should().Be("Ana Teste");
		dto.Etapas.Should().OnlyContain(e => !e.PodeAgir);
		dto.PodeCancelar.Should().BeTrue();
		dto.PodeComentar.Should().BeTrue();
	}

	[Fact]
	public async Task Obter_PodeAgirSoNaEtapaAbertaDoMeuSetor_EInstrucoesVaoCruas()
	{
		var caso = NovoCaso(ModeloEmFila());

		var doRh = (await Obter().HandleAsync(caso.Id, Escritor(Guid.NewGuid(), _rh.Id))).Value;
		var daTi = (await Obter().HandleAsync(caso.Id, Escritor(Guid.NewGuid(), _ti.Id))).Value;
		var admin = (await Obter().HandleAsync(caso.Id, Admin())).Value;

		doRh.Etapas.Single(e => e.Ordem == 0).PodeAgir.Should().BeTrue();
		doRh.Etapas.Single(e => e.Ordem == 0).Instrucoes.Should().Be("**Siga** o roteiro");
		doRh.Etapas.Single(e => e.Ordem == 1).PodeAgir.Should().BeFalse();
		daTi.Etapas.Should().OnlyContain(e => !e.PodeAgir);
		daTi.PodeCancelar.Should().BeFalse();
		daTi.PodeComentar.Should().BeTrue();
		doRh.PodeCancelar.Should().BeTrue();
		admin.Etapas.Single(e => e.Ordem == 0).PodeAgir.Should().BeTrue();
		admin.Etapas.Single(e => e.Ordem == 1).PodeAgir.Should().BeFalse();
	}

	[Fact]
	public async Task Obter_SetorInativo_SoAdministradorPodeAgir()
	{
		var caso = NovoCaso(ModeloEmFila());
		_rh.Desativar();

		var doRh = (await Obter().HandleAsync(caso.Id, Escritor(Guid.NewGuid(), _rh.Id))).Value;
		var admin = (await Obter().HandleAsync(caso.Id, Admin())).Value;

		doRh.Etapas.Should().OnlyContain(e => !e.PodeAgir);
		admin.Etapas.Single(e => e.Ordem == 0).PodeAgir.Should().BeTrue();
	}

	[Fact]
	public async Task Obter_EtapaVencida_MarcaAtrasada_ECasoEncerradoNaoPodeNada()
	{
		var caso = NovoCaso(ModeloEmFila(prazoDaPrimeira: 1));
		_tempo.SetUtcNow(Agora.AddDays(3));

		var atrasado = (await Obter().HandleAsync(caso.Id, Admin())).Value;
		atrasado.Etapas.Single(e => e.Ordem == 0).Atrasada.Should().BeTrue();
		atrasado.Etapas.Single(e => e.Ordem == 1).Atrasada.Should().BeFalse();

		caso.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora);
		var encerrado = (await Obter().HandleAsync(caso.Id, Escritor(_anaId))).Value;
		encerrado.PodeCancelar.Should().BeFalse();
		encerrado.PodeComentar.Should().BeFalse();
		encerrado.MotivoDoCancelamento.Should().Be("Fim");
		encerrado.Etapas.Should().OnlyContain(e => !e.PodeAgir && !e.Atrasada);
	}

	[Fact]
	public async Task Obter_TrazComentariosEAnexosPorEtapa()
	{
		var caso = NovoCaso(ModeloEmFila());
		var primeira = caso.Etapas.Single(e => e.Ordem == 0);
		var autor = new Autor(Guid.NewGuid(), "Beto");
		caso.Comentar("Primeiro", autor, Agora);
		caso.Anexar(new AnexoDoCaso(primeira.Id, "da-etapa.txt", "text/plain", 5, "c1", "k1", autor, Agora));
		caso.Anexar(new AnexoDoCaso(null, "do-caso.txt", "text/plain", 6, "c2", "k2", autor, Agora));

		var dto = (await Obter().HandleAsync(caso.Id, Admin())).Value;

		dto.Comentarios.Should().ContainSingle().Which.AutorNome.Should().Be("Beto");
		dto.Anexos.Should().ContainSingle().Which.NomeDoArquivo.Should().Be("do-caso.txt");
		dto.Etapas.Single(e => e.Ordem == 0).Anexos.Should().ContainSingle().Which.NomeDoArquivo.Should().Be("da-etapa.txt");
	}

	// ---------- Baixar anexo ----------

	[Fact]
	public async Task Baixar_QuemVe_EscreveOConteudoEDevolveOsMetadados()
	{
		var caso = NovoCaso(ModeloEmFila());
		var anexo = new AnexoDoCaso(null, "nota.txt", "text/plain", 8, "caminho/1", "chave-1", new Autor(_anaId, "Ana"), Agora);
		caso.Anexar(anexo);
		var loja = new LojaDeLeitura();
		using var destino = new MemoryStream();

		var resultado = await new BaixarAnexoHandler(_casos, loja)
			.HandleAsync(caso.Id, anexo.Id, Escritor(Guid.NewGuid(), _ti.Id), destino);

		resultado.IsSuccess.Should().BeTrue();
		resultado.Value.NomeDoArquivo.Should().Be("nota.txt");
		resultado.Value.TipoDeConteudo.Should().Be("text/plain");
		resultado.Value.Tamanho.Should().Be(8);
		Encoding.UTF8.GetString(destino.ToArray()).Should().Be("chave-1|caminho/1");
	}

	[Fact]
	public async Task Baixar_QuemNaoVe_CasoNotFound_SemEscrever()
	{
		var caso = NovoCaso(ModeloEmFila());
		var anexo = new AnexoDoCaso(null, "nota.txt", "text/plain", 8, "caminho/1", "chave-1", new Autor(_anaId, "Ana"), Agora);
		caso.Anexar(anexo);
		var loja = new LojaDeLeitura();
		using var destino = new MemoryStream();
		var handler = new BaixarAnexoHandler(_casos, loja);

		(await handler.HandleAsync(caso.Id, anexo.Id, Escritor(Guid.NewGuid(), _financeiro.Id), destino))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		(await handler.HandleAsync(Guid.NewGuid(), anexo.Id, Admin(), destino))
			.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		(await handler.HandleAsync(caso.Id, Guid.NewGuid(), Admin(), destino))
			.Error.Should().Be(IntranetErrors.Processos.AnexoNotFound);
		destino.Length.Should().Be(0);
		loja.Leituras.Should().Be(0);
	}

	// ---------- Painel e pendências ----------

	[Fact]
	public async Task Painel_ComOsMeusSetores_AtrasadasPrimeiroDepoisVencimentoDepoisTitulo()
	{
		NovoCaso(ModeloEmFila(prazoDaPrimeira: 5), titulo: "Zeta");
		NovoCaso(ModeloEmFila(prazoDaPrimeira: 3), titulo: "Beta");
		NovoCaso(ModeloEmFila(prazoDaPrimeira: 3), titulo: "Alfa");
		NovoCaso(ModeloEmFila(prazoDaPrimeira: 1), titulo: "Omega");
		_tempo.SetUtcNow(Agora.AddDays(2));

		var painel = await Painel().HandleAsync(Escritor(Guid.NewGuid(), _rh.Id));

		painel.ComOsMeusSetores.Select(p => p.TituloDoCaso).Should().Equal("Omega", "Alfa", "Beta", "Zeta");
		painel.ComOsMeusSetores[0].Atrasada.Should().BeTrue();
		painel.ComOsMeusSetores.Skip(1).Should().OnlyContain(p => !p.Atrasada);
	}

	[Fact]
	public async Task Painel_AdministradorSoVeOsPendentesDosProprioSetores()
	{
		NovoCaso(ModeloEmFila());
		var proprio = new QuemAge(Guid.NewGuid(), "Admin", new HashSet<Guid> { _ti.Id }, new HashSet<Guid>(), true);

		var painel = await Painel().HandleAsync(proprio);

		// A etapa aberta é do RH; o administrador só tem escrita (de fato) na TI.
		painel.ComOsMeusSetores.Should().BeEmpty();
		(await new ContarPendenciasHandler(_casos).HandleAsync(proprio)).Should().Be(0);
		(await new ContarPendenciasHandler(_casos).HandleAsync(Admin())).Should().Be(0);
	}

	[Fact]
	public async Task Contar_ContaOMesmoConjuntoDaLista()
	{
		NovoCaso(ModeloEmFila());
		NovoCaso(ModeloEmFila());
		var cancelado = NovoCaso(ModeloEmFila());
		cancelado.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora);
		var doRh = Escritor(Guid.NewGuid(), _rh.Id);

		(await new ContarPendenciasHandler(_casos).HandleAsync(doRh)).Should().Be(2);
		(await Painel().HandleAsync(doRh)).ComOsMeusSetores.Should().HaveCount(2);
		(await new ContarPendenciasHandler(_casos).HandleAsync(Escritor(Guid.NewGuid(), _ti.Id))).Should().Be(0);
	}

	[Fact]
	public async Task Painel_QueEuAbri_EmAndamentoETerminadosHaAte30Dias()
	{
		var andamento = NovoCaso(ModeloEmFila());
		var recente = NovoCaso(ModeloEmFila());
		recente.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora.AddDays(-5));
		var antigo = NovoCaso(ModeloEmFila());
		antigo.Cancelar("Fim", new Autor(_anaId, "Ana"), Agora.AddDays(-40));
		NovoCaso(ModeloEmFila(), abertoPor: Guid.NewGuid());
		MarcarTudo(andamento, 0);
		andamento.ConcluirEtapa(andamento.Etapas.Single(e => e.Ordem == 0).Id, null, new Autor(_anaId, "Ana"), Agora, _relogio.CalcularVencimento);

		var painel = await Painel().HandleAsync(Escritor(_anaId));

		painel.QueEuAbri.Select(c => c.Id).Should().BeEquivalentTo([andamento.Id, recente.Id]);
		var resumo = painel.QueEuAbri.Single(c => c.Id == andamento.Id);
		resumo.TotalDeEtapas.Should().Be(2);
		resumo.EtapasConcluidas.Should().Be(1);
		resumo.EtapasAbertas.Should().Equal("Criar acessos");
		painel.QueEuAbri.Single(c => c.Id == recente.Id).Estado.Should().Be(EstadoDoCaso.Cancelado);
	}

	[Fact]
	public async Task Painel_ParaAbrir_SoModelosAtivosComEtapasQueAPessoaPodeAbrir_PorSetorENome()
	{
		var rhFechado = ModeloEmFila(QuemPodeAbrir.SetorDono);
		var rhLivre = new ModeloDeProcesso(_rh.Id, "Acesso livre", null, QuemPodeAbrir.QualquerPessoa);
		rhLivre.AdicionarEtapa(new DadosDaEtapa("Única", _rh.Id, 1, null, [], null));
		rhLivre.Ativar();
		_modelos.Modelos.Add(rhLivre);
		var tiLivre = new ModeloDeProcesso(_ti.Id, "Chamado", "Pedido à TI", QuemPodeAbrir.QualquerPessoa);
		tiLivre.AdicionarEtapa(new DadosDaEtapa("Atender", _ti.Id, 1, null, [], null));
		tiLivre.Ativar();
		_modelos.Modelos.Add(tiLivre);
		var tiFechado = new ModeloDeProcesso(_ti.Id, "Interno da TI", null, QuemPodeAbrir.SetorDono);
		tiFechado.AdicionarEtapa(new DadosDaEtapa("Única", _ti.Id, 1, null, [], null));
		tiFechado.Ativar();
		_modelos.Modelos.Add(tiFechado);
		ModeloEmFila(QuemPodeAbrir.QualquerPessoa, ativo: false);
		var semEtapas = new ModeloDeProcesso(_rh.Id, "Sem etapas", null, QuemPodeAbrir.QualquerPessoa);
		semEtapas.Ativar();
		_modelos.Modelos.Add(semEtapas);

		var doRh = (await Painel().HandleAsync(Escritor(Guid.NewGuid(), _rh.Id))).ParaAbrir;
		var qualquer = (await Painel().HandleAsync(Qualquer())).ParaAbrir;

		doRh.Select(m => (m.NomeDoSetor, m.Nome)).Should().Equal(
			("Recursos Humanos", "Acesso livre"),
			("Recursos Humanos", "Admissão"),
			("Tecnologia", "Chamado"));
		doRh.Select(m => m.ModeloId).Should().Contain(rhFechado.Id);
		qualquer.Select(m => m.Nome).Should().Equal("Acesso livre", "Chamado");
		qualquer[1].TotalDeEtapas.Should().Be(1);
		qualquer[1].Descricao.Should().Be("Pedido à TI");
	}

	/// <summary>Repositório que falha ao adicionar, para provar a limpeza dos arquivos.</summary>
	private sealed class CasoFalhoNoAdd(CasoDeProcessoRepositorioFalso interno) : ICasoDeProcessoRepository
	{
		public Task AddAsync(CasoDeProcesso caso, CancellationToken ct = default) => throw new InvalidOperationException("banco fora do ar");

		public Task<T> ComCasoTravadoAsync<T>(Guid casoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default) =>
			interno.ComCasoTravadoAsync(casoId, acao, ct);

		public Task<CasoDeProcesso?> GetAsync(Guid id, CancellationToken ct = default) => interno.GetAsync(id, ct);

		public Task<IReadOnlyList<EtapaPendente>> ListarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default) =>
			interno.ListarEtapasAbertasDosSetoresAsync(setores, ct);

		public Task<int> ContarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default) =>
			interno.ContarEtapasAbertasDosSetoresAsync(setores, ct);

		public Task<IReadOnlyList<CasoDeProcesso>> ListarAbertosPorAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct = default) =>
			interno.ListarAbertosPorAsync(usuarioId, agora, ct);

		public Task<IReadOnlyList<CasoDeProcesso>> ListarComEtapaVencidaSemAvisoAsync(DateOnly hoje, int limite, CancellationToken ct = default) =>
			interno.ListarComEtapaVencidaSemAvisoAsync(hoje, limite, ct);

		public Task<bool> TentarGravarAsync(CasoDeProcesso caso, CancellationToken ct = default) => interno.TentarGravarAsync(caso, ct);

		public Task<CasoDeProcesso?> RecarregarAsync(Guid id, CancellationToken ct = default) => interno.RecarregarAsync(id, ct);

		public Task SaveChangesAsync(CancellationToken ct = default) => interno.SaveChangesAsync(ct);
	}

	/// <summary>Armazenamento que "decifra" escrevendo chave e caminho, e conta as leituras.</summary>
	private sealed class LojaDeLeitura : IArquivoStore
	{
		public int Leituras { get; private set; }

		public Task<ArquivoGravado> GravarAsync(Stream conteudo, CancellationToken cancellationToken = default) => throw new NotSupportedException();

		public Task<ArquivoGravado> GravarAsync(Stream conteudo, string pastaLogica, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();

		public async Task EscreverEmAsync(string caminhoRelativo, string chaveEmbrulhada, Stream destino, CancellationToken cancellationToken = default)
		{
			Leituras++;
			await destino.WriteAsync(Encoding.UTF8.GetBytes($"{chaveEmbrulhada}|{caminhoRelativo}"), cancellationToken);
		}

		public Task RemoverAsync(string caminhoRelativo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
	}
}
