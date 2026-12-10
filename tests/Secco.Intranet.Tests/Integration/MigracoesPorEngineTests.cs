using System.Data.Common;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Infrastructure;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.SDK.Testing;
using Testcontainers.PostgreSql;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Migrations de cada engine suportado (ADR-0018) contra um banco real: aplicam do zero e o
/// snapshot acompanha o modelo. Usa o mesmo configurador de provider do produto, então o
/// assembly de migrations escolhido é o de produção.
/// </summary>
[Collection(BancosDeMigracaoColecao.Nome)]
public class MigracoesPorEngineTests(BancosDeMigracaoFixture bancos)
{
	public static TheoryData<IntranetDatabaseProvider> Engines => new()
	{
		IntranetDatabaseProvider.SqlServer,
		IntranetDatabaseProvider.PostgreSql,
	};

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task Migrate_BancoVazio_AplicaTodasAsMigrationsSemSobrarPendente(IntranetDatabaseProvider provider)
	{
		await using var contexto = await bancos.CriarContextoAsync(provider);

		await contexto.Database.MigrateAsync();

		contexto.Database.GetMigrations().Should().NotBeEmpty("o assembly do engine precisa conter as migrations");
		(await contexto.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
		(await contexto.Database.GetAppliedMigrationsAsync()).Should().BeEquivalentTo(contexto.Database.GetMigrations());
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task HasPendingModelChanges_ModeloAtual_SnapshotEmDia(IntranetDatabaseProvider provider)
	{
		await using var contexto = await bancos.CriarContextoAsync(provider);

		contexto.Database.HasPendingModelChanges().Should().BeFalse(
			"o snapshot do engine {0} está defasado: falta gerar uma migration", provider);
	}
}

/// <summary>
/// As classes que testam migration e concorrência direto no engine formam uma coleção e dividem os mesmos
/// servidores. O SQL Server é o do processo de teste, o mesmo das <see cref="IntranetWebFactory"/> (ou a
/// instância de <c>SECCO_TEST_SQLSERVER</c>), e o Postgres é um container da coleção. Cada teste reserva
/// um banco novo, então dividir o servidor não divide estado. As classes da coleção rodam em série entre si.
/// </summary>
[CollectionDefinition(Nome)]
public sealed class BancosDeMigracaoColecao : ICollectionFixture<BancosDeMigracaoFixture>
{
	public const string Nome = "Bancos de migração";
}

/// <summary>Um banco novo por pedido, nos servidores compartilhados pelas classes da <see cref="BancosDeMigracaoColecao"/>.</summary>
public sealed class BancosDeMigracaoFixture : IAsyncLifetime
{
	private readonly ServidorSqlDoProcesso _sqlServer = new();
	private readonly Lazy<Task> _sqlServerIniciado;
	private readonly Lazy<Task<PostgreSqlContainer>> _postgres = new(IniciarPostgresAsync);

	public BancosDeMigracaoFixture() => _sqlServerIniciado = new(_sqlServer.InitializeAsync);

	public Task InitializeAsync() => Task.CompletedTask;

	public async Task<IntranetDbContext> CriarContextoAsync(IntranetDatabaseProvider provider) =>
		(await CriarFabricaDeContextosAsync(provider))();

	/// <summary>
	/// Reserva um banco novo e devolve a fábrica de contextos que apontam para ele — para os testes
	/// que precisam de várias conexões ao mesmo banco (concorrência). O banco ainda está vazio.
	/// </summary>
	public async Task<Func<IntranetDbContext>> CriarFabricaDeContextosAsync(IntranetDatabaseProvider provider)
	{
		// Banco novo por teste: "do zero" não pode depender da ordem de execução.
		var nome = $"migracao_{Guid.NewGuid():N}";

		var conexao = provider switch
		{
			IntranetDatabaseProvider.SqlServer => await ConexaoSqlServerAsync(nome),
			IntranetDatabaseProvider.PostgreSql => await ConexaoPostgresAsync(nome),
			_ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Engine sem servidor de teste."),
		};

		return () => new IntranetDbContext(IntranetDatabaseProviderConfigurator.CreateOptions(provider, conexao));
	}

	public async Task DisposeAsync()
	{
		// Derruba os databases migracao_* que entregou (best-effort, a limpeza do próprio SDK). O servidor
		// não para: é do processo, ou externo.
		await ((IAsyncLifetime)_sqlServer).DisposeAsync();

		if (_postgres.IsValueCreated)
		{
			await (await _postgres.Value).DisposeAsync();
		}
	}

	private async Task<string> ConexaoSqlServerAsync(string nome)
	{
		await _sqlServerIniciado.Value;

		// O SDK acrescenta o sufixo da instância ao nome e registra o banco para derrubá-lo no dispose.
		return _sqlServer.GetConnectionStringFor(nome);
	}

	private async Task<string> ConexaoPostgresAsync(string nome)
	{
		var container = await _postgres.Value;
		var builder = new DbConnectionStringBuilder { ConnectionString = container.GetConnectionString() };
		builder["Database"] = nome;

		return builder.ConnectionString;
	}

	private static async Task<PostgreSqlContainer> IniciarPostgresAsync()
	{
		var container = new PostgreSqlBuilder("postgres:17-alpine").Build();
		await container.StartAsync();

		return container;
	}

	/// <summary>
	/// Só a parte de SQL Server de uma <see cref="SeccoApiFactory{TProgram}"/>: o host nunca é construído,
	/// então audience e migration não são usados. É a porta pública do <c>Secco.SDK.Testing</c> 0.2.1 para o
	/// servidor do processo (ADR-0063 da plataforma) e para o <c>SECCO_TEST_SQLSERVER</c>: o tipo que
	/// expõe o servidor é <c>internal</c>. Ver a ADR-0021; a API pública foi pedida em secco-platform#56.
	/// </summary>
	private sealed class ServidorSqlDoProcesso : SeccoApiFactory<Program>
	{
		protected override string Audience => "secco-intranet";

		protected override Task MigrateAsync(IServiceProvider services) => Task.CompletedTask;
	}
}
