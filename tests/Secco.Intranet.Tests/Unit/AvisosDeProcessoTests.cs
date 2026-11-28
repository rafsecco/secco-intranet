using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Avisos no sino do motor de processos: quem recebe, o texto e a tolerância a falha do notificador.</summary>
public class AvisosDeProcessoTests
{
	// 12h em São Paulo (UTC-3) em 1º de março de 2027.
	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 15, 0, 0, TimeSpan.Zero);

	private readonly PessoasDoSetorFalsas _pessoas = new();
	private readonly NotificadorFalso _notificador = new();
	private readonly LoggerCapturador<AvisosDeProcesso> _log = new();
	private readonly RelogioDeProcessos _relogio = new(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(Agora), new ProcessosOptions());
	private readonly Setor _rh = new("Recursos Humanos", "rh");
	private readonly Setor _ti = new("Tecnologia", "ti");
	private readonly Guid _anaId = Guid.NewGuid();

	private sealed class PessoasDoSetorFalsas : IPessoasComEscritaNoSetor
	{
		public Dictionary<Guid, IReadOnlyList<DestinoDaMensagem>> PorSetor { get; } = [];

		public List<Guid> Pedidos { get; } = [];

		public bool Falhar { get; set; }

		public Task<IReadOnlyList<DestinoDaMensagem>> ListarAsync(Guid setorId, CancellationToken ct = default)
		{
			Pedidos.Add(setorId);

			return Falhar
				? throw new InvalidOperationException("Diretório fora do ar.")
				: Task.FromResult(PorSetor.TryGetValue(setorId, out var lista) ? lista : []);
		}
	}

	private sealed class NotificadorFalso : INotificadorDeMensagens
	{
		public List<MensagemParaEnviar> Enviadas { get; } = [];

		public Exception? Falha { get; set; }

		public Task EnviarLoteAsync(MensagemParaEnviar mensagem, CancellationToken cancellationToken = default)
		{
			Enviadas.Add(mensagem);

			return Falha is null ? Task.CompletedTask : throw Falha;
		}
	}

	private AvisosDeProcesso Avisos() => new(_pessoas, _notificador, _log);

	private CasoDeProcesso NovoCaso(string titulo = "Admissão de Fulano")
	{
		var modelo = new ModeloDeProcesso(_rh.Id, "Admissão", null, QuemPodeAbrir.SetorDono);
		modelo.AdicionarEtapa(new DadosDaEtapa("Reunir documentos", _rh.Id, 2, null, [], null));
		modelo.AdicionarEtapa(new DadosDaEtapa("Criar acessos", _ti.Id, 3, null, [], null));
		modelo.Ativar();
		var nomes = new Dictionary<Guid, string> { [_rh.Id] = _rh.Nome, [_ti.Id] = _ti.Nome };

		return CasoDeProcesso.Abrir(modelo, nomes, titulo, null, new Autor(_anaId, "Ana Teste"), Agora, _relogio.CalcularVencimento);
	}

	private static DestinoDaMensagem Destino(Guid id) => new(id, null);

	[Fact]
	public async Task EtapaAberta_AvisaQuemEscreveNoSetor_SemQuemSoLe()
	{
		var escritor1 = Guid.NewGuid();
		var escritor2 = Guid.NewGuid();
		_pessoas.PorSetor[_rh.Id] = [Destino(escritor1), Destino(escritor2)];
		_pessoas.PorSetor[_ti.Id] = [Destino(Guid.NewGuid())];
		var caso = NovoCaso();

		await Avisos().EtapasAbertasAsync(caso, [caso.Etapas[0]]);

		_pessoas.Pedidos.Should().Equal(_rh.Id);
		var mensagem = _notificador.Enviadas.Should().ContainSingle().Subject;
		mensagem.Destinos.Select(d => d.UsuarioId).Should().BeEquivalentTo([escritor1, escritor2]);
		mensagem.Destinos.Should().OnlyContain(d => d.Email == null);
		mensagem.Canais.Should().Equal("in_app");
		mensagem.Origem.Should().Be("processos");
		mensagem.Tipo.Should().Be("processo");
		mensagem.Link.Should().Be($"/processos/casos/{caso.Id}");
		mensagem.ProgramadaPara.Should().BeNull();
	}

	[Fact]
	public async Task EtapaAberta_VariasEtapas_UmaMensagemPorEtapaParaOSetorDela()
	{
		var daRh = Guid.NewGuid();
		var daTi = Guid.NewGuid();
		_pessoas.PorSetor[_rh.Id] = [Destino(daRh)];
		_pessoas.PorSetor[_ti.Id] = [Destino(daTi)];
		var caso = NovoCaso();

		await Avisos().EtapasAbertasAsync(caso, caso.Etapas);

		_notificador.Enviadas.Should().HaveCount(2);
		_notificador.Enviadas.Single(m => m.Titulo == "Etapa aberta: Reunir documentos").Destinos.Single().UsuarioId.Should().Be(daRh);
		_notificador.Enviadas.Single(m => m.Titulo == "Etapa aberta: Criar acessos").Destinos.Single().UsuarioId.Should().Be(daTi);
	}

	[Fact]
	public async Task EtapaAberta_SetorSemEscritor_NaoEnvia()
	{
		var caso = NovoCaso();

		await Avisos().EtapasAbertasAsync(caso, [caso.Etapas[0]]);

		_notificador.Enviadas.Should().BeEmpty();
	}

	[Fact]
	public async Task CasoConcluido_AvisaSoQuemAbriu()
	{
		_pessoas.PorSetor[_rh.Id] = [Destino(Guid.NewGuid())];
		var caso = NovoCaso();
		Concluir(caso);

		await Avisos().CasoTerminadoAsync(caso);

		var mensagem = _notificador.Enviadas.Should().ContainSingle().Subject;
		mensagem.Destinos.Should().ContainSingle().Which.UsuarioId.Should().Be(_anaId);
		_pessoas.Pedidos.Should().BeEmpty();
	}

	[Fact]
	public async Task Textos_SeguemATabela()
	{
		var escritor = Guid.NewGuid();
		_pessoas.PorSetor[_rh.Id] = [Destino(escritor)];
		var caso = NovoCaso();
		var etapa = caso.Etapas[0];
		var avisos = Avisos();

		await avisos.EtapasAbertasAsync(caso, [etapa]);
		await avisos.EtapaAtrasadaAsync(caso, etapa);
		Concluir(caso);
		await avisos.CasoTerminadoAsync(caso);

		var cancelado = NovoCaso("Admissão de Beltrano");
		cancelado.Cancelar("Candidato desistiu", new Autor(_anaId, "Ana Teste"), Agora);
		await avisos.CasoTerminadoAsync(cancelado);

		_notificador.Enviadas.Select(m => (m.Titulo, m.Resumo)).Should().Equal(
			("Etapa aberta: Reunir documentos", "Admissão de Fulano — prazo até 03/03/2027"),
			("Etapa atrasada: Reunir documentos", "Admissão de Fulano — venceu em 03/03/2027"),
			("Processo concluído: Admissão de Fulano", "Admissão"),
			("Processo cancelado: Admissão de Beltrano", "Candidato desistiu"));
	}

	[Fact]
	public async Task NotificadorFalha_SoRegistraLog()
	{
		_pessoas.PorSetor[_rh.Id] = [Destino(Guid.NewGuid())];
		_notificador.Falha = new NotificacaoIndisponivelException();
		var caso = NovoCaso();
		var avisos = Avisos();

		await avisos.EtapasAbertasAsync(caso, [caso.Etapas[0]]);
		await avisos.EtapaAtrasadaAsync(caso, caso.Etapas[0]);
		await avisos.CasoTerminadoAsync(caso);

		_log.Entradas.Should().HaveCount(3).And.OnlyContain(e => e.Nivel == LogLevel.Warning && e.Excecao != null);
	}

	[Fact]
	public async Task DiretorioFalha_SoRegistraLog()
	{
		_pessoas.Falhar = true;
		var caso = NovoCaso();

		await Avisos().EtapaAtrasadaAsync(caso, caso.Etapas[0]);

		_notificador.Enviadas.Should().BeEmpty();
		_log.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Warning);
	}

	private void Concluir(CasoDeProcesso caso)
	{
		var quem = new Autor(Guid.NewGuid(), "Quem Concluiu");

		foreach (var etapa in caso.Etapas.OrderBy(e => e.Ordem).ToList())
		{
			caso.ConcluirEtapa(etapa.Id, null, quem, Agora, _relogio.CalcularVencimento);
		}
	}
}
