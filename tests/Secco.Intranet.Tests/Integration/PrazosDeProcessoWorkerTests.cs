using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Infrastructure.Processos;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Worker dos prazos de processo: percorre os tenants do catálogo, avisa cada etapa vencida uma vez e
/// isola a falha de um tenant. Os ciclos são chamados direto (<c>ExecutarUmCicloAsync</c>); nenhum
/// teste espera o timer.
/// </summary>
public class PrazosDeProcessoWorkerTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	// 12h em São Paulo (UTC-3) em 1º de março de 2027; os casos são abertos nesta data.
	private static readonly DateTimeOffset Abertura = new(2027, 3, 1, 15, 0, 0, TimeSpan.Zero);

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private sealed class Coletor
	{
		public List<(Guid? Tenant, MensagemParaEnviar Mensagem)> Enviadas { get; } = [];

		public HashSet<Guid> TenantsQueFalham { get; } = [];

		public Dictionary<Guid, Guid> EscritorPorTenant { get; } = [];
	}

	private sealed class NotificadorDoTeste(Coletor coletor, ITenantContext tenant) : INotificadorDeMensagens
	{
		public Task EnviarLoteAsync(MensagemParaEnviar mensagem, CancellationToken cancellationToken = default)
		{
			lock (coletor)
			{
				coletor.Enviadas.Add((tenant.TenantId, mensagem));
			}

			return Task.CompletedTask;
		}
	}

	private sealed class PessoasDoTeste(Coletor coletor, ITenantContext tenant) : IPessoasComEscritaNoSetor
	{
		public Task<IReadOnlyList<DestinoDaMensagem>> ListarAsync(Guid setorId, CancellationToken ct = default)
		{
			return Task.FromResult<IReadOnlyList<DestinoDaMensagem>>(
				[new DestinoDaMensagem(coletor.EscritorPorTenant[tenant.TenantId!.Value], null)]);
		}
	}

	private sealed class LogDoTeste : ILogger<PrazosDeProcessoWorker>
	{
		public List<(LogLevel Nivel, string Mensagem)> Registros { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			Registros.Add((logLevel, formatter(state, exception)));
	}

	private WebApplicationFactory<Program> ComDoubles(Coletor coletor, DateTimeOffset agora, string? fuso = null) =>
		factory.WithWebHostBuilder(builder =>
		{
			if (fuso is not null)
			{
				builder.UseSetting("Intranet:Processos:FusoHorario", fuso);
			}

			builder.ConfigureServices(services =>
			{
				services.AddSingleton(coletor);
				services.AddSingleton<TimeProvider>(new FakeTimeProvider(agora));
				services.AddScoped<INotificadorDeMensagens, NotificadorDoTeste>();
				services.AddScoped<IPessoasComEscritaNoSetor, PessoasDoTeste>();
				services.AddScoped(sp => coletor.TenantsQueFalham.Contains(sp.GetRequiredService<ITenantContext>().TenantId!.Value)
					? throw new InvalidOperationException("Falha simulada do tenant.")
					: ActivatorUtilities.CreateInstance<ProcessarPrazosVencidosHandler>(sp));
			});
		});

	private static PrazosDeProcessoWorker NovoWorker(
		IServiceProvider servicos, ProcessosOptions opcoes, ILogger<PrazosDeProcessoWorker>? log = null) =>
		new(
			servicos.GetRequiredService<IServiceScopeFactory>(),
			servicos.GetRequiredService<ITenantCatalog>(),
			opcoes,
			log ?? new LogDoTeste());

	/// <summary>Cria no tenant um setor e um caso aberto em <see cref="Abertura"/> com prazo de 1 dia; devolve o título.</summary>
	private static async Task<string> CriarCasoAsync(IServiceProvider servicos, Guid tenantId, string marca)
	{
		await using var escopo = servicos.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(tenantId);

		var slug = $"pz-{Guid.NewGuid():N}"[..16];
		var setor = (await escopo.ServiceProvider.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug))).Value;
		var modelo = new ModeloDeProcesso(setor.Id, $"Modelo {marca}", null, QuemPodeAbrir.SetorDono);
		modelo.AdicionarEtapa(new DadosDaEtapa("Reunir documentos", setor.Id, 1, null, [], null));
		modelo.Ativar();
		await escopo.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>().AddAsync(modelo);
		var titulo = $"Caso {marca}";
		var relogio = escopo.ServiceProvider.GetRequiredService<RelogioDeProcessos>();
		var caso = CasoDeProcesso.Abrir(
			modelo, new Dictionary<Guid, string> { [setor.Id] = setor.Nome }, titulo, null, new Autor(Guid.NewGuid(), "Ana Teste"),
			Abertura, relogio.CalcularVencimento);
		await escopo.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>().AddAsync(caso);

		return titulo;
	}

	[Fact]
	public async Task Worker_EtapaVencida_AvisaUmaVez_EOutroTenantSegue()
	{
		var coletor = new Coletor();
		coletor.EscritorPorTenant[factory.TenantAlfa] = Guid.NewGuid();
		coletor.EscritorPorTenant[factory.TenantBeta] = Guid.NewGuid();
		var marca = Guid.NewGuid().ToString("N");
		await using var app = ComDoubles(coletor, Abertura.AddDays(3));
		var tituloAlfa = await CriarCasoAsync(app.Services, factory.TenantAlfa, $"alfa-{marca}");
		var tituloBeta = await CriarCasoAsync(app.Services, factory.TenantBeta, $"beta-{marca}");
		var log = new LogDoTeste();
		var worker = NovoWorker(app.Services, new ProcessosOptions(), log);

		// O primeiro ciclo falha no tenant Alfa; o Beta segue e avisa.
		coletor.TenantsQueFalham.Add(factory.TenantAlfa);
		await worker.ExecutarUmCicloAsync(CancellationToken.None);

		coletor.Enviadas.Should().NotContain(e => e.Mensagem.Resumo.Contains(tituloAlfa));
		var daBeta = coletor.Enviadas.Where(e => e.Mensagem.Resumo.Contains(tituloBeta)).ToList();
		daBeta.Should().ContainSingle().Which.Mensagem.Titulo.Should().Be("Etapa atrasada: Reunir documentos");
		log.Registros.Should().Contain(r => r.Nivel == LogLevel.Error);

		// Segundo ciclo: o Alfa se recupera e avisa uma vez; o Beta não repete.
		coletor.TenantsQueFalham.Clear();
		await worker.ExecutarUmCicloAsync(CancellationToken.None);
		await worker.ExecutarUmCicloAsync(CancellationToken.None);

		coletor.Enviadas.Count(e => e.Mensagem.Resumo.Contains(tituloAlfa)).Should().Be(1);
		coletor.Enviadas.Count(e => e.Mensagem.Resumo.Contains(tituloBeta)).Should().Be(1);
	}

	[Fact]
	public async Task Worker_EtapaVencida_AvisaOsDoisTenants()
	{
		var coletor = new Coletor();
		coletor.EscritorPorTenant[factory.TenantAlfa] = Guid.NewGuid();
		coletor.EscritorPorTenant[factory.TenantBeta] = Guid.NewGuid();
		var marca = Guid.NewGuid().ToString("N");
		await using var app = ComDoubles(coletor, Abertura.AddDays(3));
		var tituloAlfa = await CriarCasoAsync(app.Services, factory.TenantAlfa, $"alfa-{marca}");
		var tituloBeta = await CriarCasoAsync(app.Services, factory.TenantBeta, $"beta-{marca}");

		await NovoWorker(app.Services, new ProcessosOptions()).ExecutarUmCicloAsync(CancellationToken.None);
		await NovoWorker(app.Services, new ProcessosOptions()).ExecutarUmCicloAsync(CancellationToken.None);

		var deAlfa = coletor.Enviadas.Where(e => e.Mensagem.Resumo.Contains(tituloAlfa)).ToList();
		var deBeta = coletor.Enviadas.Where(e => e.Mensagem.Resumo.Contains(tituloBeta)).ToList();
		deAlfa.Should().ContainSingle().Which.Tenant.Should().Be(factory.TenantAlfa);
		deBeta.Should().ContainSingle().Which.Tenant.Should().Be(factory.TenantBeta);
		deAlfa[0].Mensagem.Destinos.Single().UsuarioId.Should().Be(coletor.EscritorPorTenant[factory.TenantAlfa]);
	}

	[Fact]
	public async Task IntervaloInvalido_NaoRoda()
	{
		var coletor = new Coletor();
		await using var app = ComDoubles(coletor, Abertura.AddDays(3));
		var log = new LogDoTeste();
		using var worker = NovoWorker(app.Services, new ProcessosOptions { IntervaloEmMinutos = 0 }, log);
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		await worker.StartAsync(cts.Token);
		await worker.ExecuteTask!;

		coletor.Enviadas.Should().BeEmpty();
		log.Registros.Should().Contain(r => r.Nivel == LogLevel.Warning);
	}

	[Fact]
	public async Task FusoInvalido_NaoRoda()
	{
		var coletor = new Coletor();
		await using var app = ComDoubles(coletor, Abertura.AddDays(3), fuso: "Nao/Existe");
		var log = new LogDoTeste();
		using var worker = NovoWorker(app.Services, new ProcessosOptions { FusoHorario = "Nao/Existe" }, log);
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

		await worker.StartAsync(cts.Token);
		await worker.ExecuteTask!;

		coletor.Enviadas.Should().BeEmpty();
		log.Registros.Should().Contain(r => r.Nivel == LogLevel.Error);
	}

	[Fact]
	public void WorkerRegistrado_MesmoSemHub()
	{
		factory.Services.GetServices<IHostedService>().Should().ContainSingle(h => h is PrazosDeProcessoWorker);
	}
}
