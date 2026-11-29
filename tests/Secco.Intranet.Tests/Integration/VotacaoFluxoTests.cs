using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>Votar, trocar o voto, encerrar e ver o resultado sobre o banco real do host completo.</summary>
public class VotacaoFluxoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private static Eleitor Pessoa(string nome) => new(Guid.NewGuid(), nome, [], ModoAberto: true);

	private static Organizador Administrador => new(new HashSet<string>(), true);

	private async Task<(Guid PublicacaoId, IReadOnlyList<Guid> Opcoes)> PublicarVotacaoAsync(bool secreta)
	{
		var slug = $"vot-{Guid.NewGuid():N}"[..20];

		await using var escopo = NovoEscopo();
		var setor = await escopo.ServiceProvider
			.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug));
		setor.IsSuccess.Should().BeTrue();

		var publicada = await escopo.ServiceProvider
			.GetRequiredService<PublicarPublicacaoHandler>()
			.HandleAsync(new PublicarPublicacaoCommand(
				slug, "Qual dia?", "Corpo.", TipoPublicacao.Votacao, Visibilidade.Empresa, PrioridadePublicacao.Normal,
				DateTimeOffset.UtcNow.AddMinutes(-2), null, "teste",
				Votacao: new DadosDaVotacao(["Segunda", "Terça", "Quarta"], secreta, false, DateTimeOffset.UtcNow.AddDays(3))));

		publicada.IsSuccess.Should().BeTrue(publicada.IsFailure ? publicada.Error.Description : string.Empty);

		var opcoes = await escopo.ServiceProvider.GetRequiredService<ObterResultadoDaVotacaoHandler>()
			.HandleAsync(publicada.Value.Publicacao.Id, Administrador);

		return (publicada.Value.Publicacao.Id, opcoes.Value.Opcoes.Select(o => o.Id).ToList());
	}

	private async Task<TResult> ComEscopoAsync<TResult>(Func<IServiceProvider, Task<TResult>> acao)
	{
		await using var escopo = NovoEscopo();

		return await acao(escopo.ServiceProvider);
	}

	private Task<Secco.SharedKernel.Results.Result> VotarAsync(Guid publicacaoId, Eleitor eleitor, params Guid[] opcoes) =>
		ComEscopoAsync(sp => sp.GetRequiredService<VotarHandler>()
			.HandleAsync(new VotarCommand(publicacaoId, opcoes.ToHashSet(), eleitor)));

	[Fact]
	public async Task AbertaDePontaAPonta_VotarTrocarEncerrar()
	{
		var (publicacaoId, opcoes) = await PublicarVotacaoAsync(secreta: false);
		var ana = Pessoa("Ana Teste");
		var beto = Pessoa("Beto Teste");

		(await VotarAsync(publicacaoId, ana, opcoes[0])).IsSuccess.Should().BeTrue();
		(await VotarAsync(publicacaoId, beto, opcoes[0])).IsSuccess.Should().BeTrue();
		(await VotarAsync(publicacaoId, ana, opcoes[1])).IsSuccess.Should().BeTrue("a votação aberta aceita trocar o voto");

		var meio = (await ComEscopoAsync(sp => sp.GetRequiredService<ObterResultadoDaVotacaoHandler>()
			.HandleAsync(publicacaoId, Administrador))).Value;

		meio.Participantes.Should().Be(2);
		meio.Opcoes.Select(o => o.Votos).Should().Equal(1, 1, 0);
		meio.Opcoes[0].QuemVotou.Should().Equal("Beto Teste");
		meio.Opcoes[1].QuemVotou.Should().Equal("Ana Teste");
		meio.Encerrada.Should().BeFalse();

		var muralAna = (await ComEscopoAsync(sp => sp.GetRequiredService<MontarVotacoesDoMuralHandler>()
			.HandleAsync([publicacaoId], ana)))[publicacaoId];

		muralAna.JaVotou.Should().BeTrue();
		muralAna.MinhasOpcoes.Should().BeEquivalentTo([opcoes[1]]);
		muralAna.Opcoes.Select(o => o.Votos).Should().Equal(1, 1, 0);

		(await ComEscopoAsync(sp => sp.GetRequiredService<EncerrarVotacaoHandler>()
			.HandleAsync(publicacaoId, Administrador))).IsSuccess.Should().BeTrue();

		var depois = await VotarAsync(publicacaoId, Pessoa("Carla Teste"), opcoes[2]);

		depois.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("A votação está encerrada."));

		var fim = (await ComEscopoAsync(sp => sp.GetRequiredService<ObterResultadoDaVotacaoHandler>()
			.HandleAsync(publicacaoId, Administrador))).Value;

		fim.Encerrada.Should().BeTrue();
		fim.Participantes.Should().Be(2);
	}

	[Fact]
	public async Task SecretaDePontaAPonta_VotarDeNovoRecusa()
	{
		var (publicacaoId, opcoes) = await PublicarVotacaoAsync(secreta: true);
		var ana = Pessoa("Ana Teste");

		(await VotarAsync(publicacaoId, ana, opcoes[2])).IsSuccess.Should().BeTrue();
		var denovo = await VotarAsync(publicacaoId, ana, opcoes[0]);

		denovo.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("Você já votou."));

		var resultado = (await ComEscopoAsync(sp => sp.GetRequiredService<ObterResultadoDaVotacaoHandler>()
			.HandleAsync(publicacaoId, Administrador))).Value;

		resultado.Participantes.Should().Be(1);
		resultado.Opcoes.Select(o => o.Votos).Should().Equal(0, 0, 1);
		resultado.Opcoes.Should().OnlyContain(o => o.QuemVotou == null);

		var mural = (await ComEscopoAsync(sp => sp.GetRequiredService<MontarVotacoesDoMuralHandler>()
			.HandleAsync([publicacaoId], ana)))[publicacaoId];

		mural.JaVotou.Should().BeTrue();
		mural.MinhasOpcoes.Should().BeEmpty();
		mural.Opcoes.Should().OnlyContain(o => o.Votos == null);
	}
}
