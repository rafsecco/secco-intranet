using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Domain.Votacoes;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Persistência da votação contra o banco de verdade: o agregado volta como foi gravado e, na votação
/// secreta, nenhuma tabela liga a pessoa à opção.
/// </summary>
public class VotacaoPersistenciaTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private async Task<Setor> CriarSetorAsync()
	{
		var sufixo = Guid.NewGuid().ToString("N")[..12];
		var setor = new Setor($"Setor {sufixo}", $"setor-{sufixo}");

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<ISetorRepository>().AddAsync(setor);

		return setor;
	}

	private async Task<Publicacao> GravarPublicacaoAsync(Visibilidade visibilidade = Visibilidade.Empresa, IReadOnlyCollection<Guid>? setoresDoPublico = null)
	{
		var dono = await CriarSetorAsync();
		var publicacao = new Publicacao(
			dono.Id, "Aviso de teste", "Corpo", TipoPublicacao.Aviso, visibilidade,
			PrioridadePublicacao.Normal, Agora.AddDays(-1), null, "Maria Teste", setoresDoPublico);

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<IPublicacaoRepository>().AddAsync(publicacao);

		return publicacao;
	}

	private async Task<Votacao> GravarVotacaoAsync(bool secreta, bool multipla = false)
	{
		var publicacao = await GravarPublicacaoAsync();
		var votacao = new Votacao(publicacao.Id, ["Sim", "Não", "Talvez"], secreta, multipla, Agora.AddDays(7), Agora);

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>().AddAsync(votacao);

		return votacao;
	}

	/// <summary>Vota no molde da aplicação: carrega, vota e grava com a votação travada.</summary>
	private async Task VotarAsync(Votacao votacao, Guid usuarioId, string nome, params string[] textos)
	{
		await using var escopo = NovoEscopo();
		var repositorio = escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>();

		await repositorio.ComVotacaoTravadaAsync(votacao.Id, async ct =>
		{
			var atual = await repositorio.GetPorPublicacaoAsync(votacao.PublicacaoId, ct);
			var escolhidas = atual!.Opcoes.Where(o => textos.Contains(o.Texto)).Select(o => o.Id).ToHashSet();
			var participacao = await repositorio.ParticipacaoAsync(atual.Id, usuarioId, ct);
			var anterior = participacao is null ? null : await repositorio.VotoAbertoAsync(atual.Id, usuarioId, ct);

			var resultado = atual.Votar(usuarioId, nome, escolhidas, participacao, anterior, Agora.AddHours(1));

			if (resultado.ParticipacaoNova is not null)
			{
				repositorio.Adicionar(resultado.ParticipacaoNova);
			}

			if (resultado.VotoRemovido is not null)
			{
				repositorio.Remover(resultado.VotoRemovido);
			}

			if (resultado.VotoNovo is not null)
			{
				repositorio.Adicionar(resultado.VotoNovo);
			}

			await repositorio.SaveChangesAsync(ct);

			return true;
		});
	}

	[Fact]
	public async Task Publicacao_ComSetoresDoPublico_LeDeVolta()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var gravada = await GravarPublicacaoAsync(Visibilidade.SetoresEscolhidos, [a.Id, b.Id]);

		await using var escopo = NovoEscopo();
		var lida = await escopo.ServiceProvider.GetRequiredService<IPublicacaoRepository>().GetByIdAsync(gravada.Id);

		lida.Should().NotBeNull();
		lida.Publicacao.Visibilidade.Should().Be(Visibilidade.SetoresEscolhidos);
		lida.Publicacao.SetoresDoPublico.Select(s => s.SetorId).Should().BeEquivalentTo([a.Id, b.Id]);
	}

	[Fact]
	public async Task Votacao_ComOpcoesParticipacaoEVotoAberto_LeDeVolta()
	{
		var votacao = await GravarVotacaoAsync(secreta: false, multipla: true);
		var usuario = Guid.NewGuid();

		await VotarAsync(votacao, usuario, "Maria Teste", "Sim", "Talvez");

		await using var escopo = NovoEscopo();
		var repositorio = escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>();

		var lida = await repositorio.GetPorPublicacaoAsync(votacao.PublicacaoId);
		lida.Should().NotBeNull();
		lida.Opcoes.Select(o => o.Texto).Should().Equal("Sim", "Não", "Talvez");
		lida.Opcoes.Select(o => o.Votos).Should().Equal(1, 0, 1);
		lida.Participantes.Should().Be(1);
		lida.Versao.Should().Be(2);
		lida.MultiplaEscolha.Should().BeTrue();
		lida.Secreta.Should().BeFalse();

		(await repositorio.ParticipacaoAsync(lida.Id, usuario)).Should().NotBeNull();
		(await repositorio.VotacoesEmQueParticipouAsync(usuario, [lida.Id, Guid.NewGuid()])).Should().BeEquivalentTo([lida.Id]);

		var voto = await repositorio.VotoAbertoAsync(lida.Id, usuario);
		voto.Should().NotBeNull();
		voto.Nome.Should().Be("Maria Teste");
		voto.Opcoes.Should().BeEquivalentTo(lida.Opcoes.Where(o => o.Texto != "Não").Select(o => o.Id));
		(await repositorio.VotosAbertosAsync(lida.Id)).Should().ContainSingle();

		var porPublicacao = await repositorio.ListarPorPublicacoesAsync([votacao.PublicacaoId]);
		porPublicacao[votacao.PublicacaoId].Opcoes.Should().HaveCount(3);
	}

	[Fact]
	public async Task Secreta_NenhumaTabelaLigaPessoaAOpcao()
	{
		var votacao = await GravarVotacaoAsync(secreta: true);

		await VotarAsync(votacao, Guid.NewGuid(), "Maria Teste", "Sim");
		await VotarAsync(votacao, Guid.NewGuid(), "João Teste", "Não");

		await using var escopo = NovoEscopo();
		var contexto = escopo.ServiceProvider.GetRequiredService<IntranetDbContext>();

		// O esquema: a participação não referencia opção e a opção não referencia usuário.
		var participacao = contexto.Model.FindEntityType(typeof(ParticipacaoNaVotacao))!;
		participacao.GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
			[nameof(ParticipacaoNaVotacao.Id), nameof(ParticipacaoNaVotacao.VotacaoId), nameof(ParticipacaoNaVotacao.UsuarioId), nameof(ParticipacaoNaVotacao.Em)]);
		participacao.GetForeignKeys().Select(fk => fk.PrincipalEntityType.ClrType).Should().OnlyContain(t => t == typeof(Votacao));

		var opcao = contexto.Model.FindEntityType(typeof(OpcaoDaVotacao))!;
		opcao.GetProperties().Select(p => p.Name).Should().NotContain(nome => nome.Contains("Usuario"));
		opcao.GetForeignKeys().Select(fk => fk.PrincipalEntityType.ClrType).Should().OnlyContain(t => t == typeof(Votacao));

		// Os dados: houve participações, os contadores subiram, e não há voto nominal nenhum.
		(await contexto.ParticipacoesNasVotacoes.CountAsync(p => p.VotacaoId == votacao.Id)).Should().Be(2);
		(await contexto.OpcoesDasVotacoes.Where(o => o.VotacaoId == votacao.Id).SumAsync(o => o.Votos)).Should().Be(2);
		(await contexto.VotosAbertos.CountAsync(v => v.VotacaoId == votacao.Id)).Should().Be(0);
	}
}
