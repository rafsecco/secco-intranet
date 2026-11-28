using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Varredura das etapas vencidas: avisa uma vez, grava antes de avisar e isola a falha de cada caso.</summary>
public class ProcessarPrazosVencidosHandlerTests
{
	// 12h em São Paulo (UTC-3) em 1º de março de 2027.
	private static readonly DateTimeOffset Abertura = new(2027, 3, 1, 15, 0, 0, TimeSpan.Zero);

	private readonly CasoDeProcessoRepositorioFalso _casos = new();
	private readonly AvisosDeProcessoFalsos _avisos = new();
	private readonly FakeTimeProvider _tempo = new(Abertura);
	private readonly LoggerCapturador<ProcessarPrazosVencidosHandler> _log = new();
	private readonly RelogioDeProcessos _relogio;
	private readonly Setor _rh = new("Recursos Humanos", "rh");

	public ProcessarPrazosVencidosHandlerTests()
	{
		_relogio = new RelogioDeProcessos(_tempo, new ProcessosOptions());
	}

	private ProcessarPrazosVencidosHandler Handler(IAvisosDeProcesso? avisos = null) =>
		new(_casos, _relogio, avisos ?? _avisos, _log);

	private CasoDeProcesso NovoCaso(string titulo, int prazoEmDias)
	{
		var modelo = new ModeloDeProcesso(_rh.Id, "Admissão", null, QuemPodeAbrir.SetorDono);
		modelo.AdicionarEtapa(new DadosDaEtapa("Reunir documentos", _rh.Id, prazoEmDias, null, [], null));
		modelo.Ativar();
		var caso = CasoDeProcesso.Abrir(
			modelo, new Dictionary<Guid, string> { [_rh.Id] = _rh.Nome }, titulo, null, new Autor(Guid.NewGuid(), "Ana Teste"), Abertura, _relogio.CalcularVencimento);
		_casos.Casos.Add(caso);

		return caso;
	}

	private sealed class AvisosQueFalhamNoPrimeiro : IAvisosDeProcesso
	{
		public List<string> Avisados { get; } = [];

		public Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default) => Task.CompletedTask;

		public Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default) => Task.CompletedTask;

		public Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default)
		{
			if (Avisados.Count == 0)
			{
				Avisados.Add(caso.Titulo);

				throw new InvalidOperationException("Aviso fora do ar.");
			}

			Avisados.Add(caso.Titulo);

			return Task.CompletedTask;
		}
	}

	[Fact]
	public async Task EtapaVencida_AvisaUmaVez_EGravaAMarca()
	{
		var vencido = NovoCaso("Vencido", 1);
		var emDia = NovoCaso("Em dia", 5);
		_tempo.SetUtcNow(Abertura.AddDays(2));

		var primeira = await Handler().HandleAsync();
		var segunda = await Handler().HandleAsync();

		primeira.Should().Be(1);
		segunda.Should().Be(0);
		_avisos.EtapasAtrasadas.Should().ContainSingle().Which.Caso.Should().BeSameAs(vencido);
		vencido.Etapas.Single().AvisoDeAtrasoEnviado.Should().BeTrue();
		emDia.Etapas.Single().AvisoDeAtrasoEnviado.Should().BeFalse();
		_casos.Travas.Should().Be(1);
	}

	[Fact]
	public async Task VencimentoHoje_AindaNaoEstaAtrasado()
	{
		NovoCaso("No último dia", 1);
		_tempo.SetUtcNow(Abertura.AddDays(1));

		var avisadas = await Handler().HandleAsync();

		avisadas.Should().Be(0);
		_avisos.EtapasAtrasadas.Should().BeEmpty();
	}

	[Fact]
	public async Task CasoCancelado_NaoAvisa()
	{
		var caso = NovoCaso("Cancelado", 1);
		caso.Cancelar("Desistiu", new Autor(Guid.NewGuid(), "Ana Teste"), Abertura);
		_tempo.SetUtcNow(Abertura.AddDays(3));

		var avisadas = await Handler().HandleAsync();

		avisadas.Should().Be(0);
		_avisos.EtapasAtrasadas.Should().BeEmpty();
	}

	[Fact]
	public async Task FalhaNoAviso_NaoImpedeOsOutrosCasos()
	{
		NovoCaso("Primeiro", 1);
		NovoCaso("Segundo", 1);
		_tempo.SetUtcNow(Abertura.AddDays(3));
		var avisos = new AvisosQueFalhamNoPrimeiro();

		var avisadas = await Handler(avisos).HandleAsync();

		avisos.Avisados.Should().HaveCount(2);
		avisadas.Should().Be(1);
		_log.Entradas.Should().ContainSingle(e => e.Nivel == Microsoft.Extensions.Logging.LogLevel.Error);
	}

	[Fact]
	public async Task FalhaAoGravar_NaoAvisa()
	{
		NovoCaso("Vencido", 1);
		_tempo.SetUtcNow(Abertura.AddDays(3));
		_casos.FalhaAoGravar = new InvalidOperationException("Banco fora do ar.");

		var avisadas = await Handler().HandleAsync();

		avisadas.Should().Be(0);
		_avisos.EtapasAtrasadas.Should().BeEmpty();
		_log.Entradas.Should().ContainSingle(e => e.Nivel == Microsoft.Extensions.Logging.LogLevel.Error);
	}

	[Fact]
	public async Task LoteDe50_TrataNoMaximo50CasosPorVarredura()
	{
		for (var i = 0; i < 52; i++)
		{
			NovoCaso($"Caso {i}", 1);
		}

		_tempo.SetUtcNow(Abertura.AddDays(3));

		var primeira = await Handler().HandleAsync();
		var segunda = await Handler().HandleAsync();

		primeira.Should().Be(50);
		segunda.Should().Be(2);
	}
}
