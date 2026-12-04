using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Domain.Acesso;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

public class PreVisualizacaoRepositoryTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private static readonly DateTimeOffset Agora = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private (AsyncServiceScope Escopo, IPreVisualizacaoRepository Repositorio) Criar()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);
		return (escopo, escopo.ServiceProvider.GetRequiredService<IPreVisualizacaoRepository>());
	}

	private static string NovoQuemVe() => $"sub-{Guid.NewGuid():N}";

	private static PreVisualizacao Nova(string quemVe, Guid alvoId) =>
		PreVisualizacao.Iniciar(quemVe, alvoId, "Alvo", ["tenant-member"], "aviso", Agora);

	[Fact]
	public async Task SubstituirAsync_SegundoInicioDoMesmoQuemVe_FicaSoONovo()
	{
		var (escopo, repositorio) = Criar();
		await using var _ = escopo;
		var quemVe = NovoQuemVe();
		var segundoAlvo = Guid.NewGuid();

		await repositorio.SubstituirAsync(Nova(quemVe, Guid.NewGuid()));
		await repositorio.SubstituirAsync(Nova(quemVe, segundoAlvo));

		var atual = await repositorio.ObterDeAsync(quemVe);
		atual.Should().NotBeNull();
		atual!.AlvoId.Should().Be(segundoAlvo);
		atual.ExpiraEm.Should().Be(Agora.AddMinutes(30));
		atual.ListaDePerfis().Should().Equal("tenant-member");
		atual.AvisoDaConta.Should().Be("aviso");
	}

	[Fact]
	public async Task RemoverDeAsync_SoRemoveODeQuemVe()
	{
		var (escopo, repositorio) = Criar();
		await using var _ = escopo;
		var a = NovoQuemVe();
		var b = NovoQuemVe();
		var alvoDeA = Guid.NewGuid();
		await repositorio.SubstituirAsync(Nova(a, alvoDeA));
		await repositorio.SubstituirAsync(Nova(b, Guid.NewGuid()));

		var removida = await repositorio.RemoverDeAsync(a);

		removida.Should().NotBeNull();
		removida!.AlvoId.Should().Be(alvoDeA);
		(await repositorio.ObterDeAsync(a)).Should().BeNull();
		(await repositorio.ObterDeAsync(b)).Should().NotBeNull();
	}

	[Fact]
	public async Task RemoverDeAsync_SemLinha_Null()
	{
		var (escopo, repositorio) = Criar();
		await using var _ = escopo;

		(await repositorio.RemoverDeAsync(NovoQuemVe())).Should().BeNull();
	}
}
