using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Domain.Votacoes;
using Secco.Intranet.Infrastructure;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.Intranet.Infrastructure.Repositories;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// A trava da votação nos dois engines (ADR-0018): votos simultâneos se serializam, a mesma pessoa
/// entra uma vez só e pessoas diferentes contam todas.
/// </summary>
[Collection(BancosDeMigracaoColecao.Nome)]
public class VotacaoConcorrenciaTests(BancosDeMigracaoFixture bancos)
{
	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

	public static TheoryData<IntranetDatabaseProvider> Engines => new()
	{
		IntranetDatabaseProvider.SqlServer,
		IntranetDatabaseProvider.PostgreSql,
	};

	/// <summary>Banco migrado com uma publicação e uma votação secreta de duas opções.</summary>
	private async Task<(Func<IntranetDbContext> Contexto, Votacao Votacao)> PrepararAsync(IntranetDatabaseProvider provider)
	{
		var fabrica = await bancos.CriarFabricaDeContextosAsync(provider);

		await using var contexto = fabrica();
		await contexto.Database.MigrateAsync();

		var setor = new Setor("Setor Teste", "setor-teste");
		contexto.Setores.Add(setor);

		var publicacao = new Publicacao(
			setor.Id, "Aviso de teste", null, TipoPublicacao.Aviso, Visibilidade.Empresa,
			PrioridadePublicacao.Normal, Agora.AddDays(-1), null, "Maria Teste");
		contexto.Publicacoes.Add(publicacao);

		var votacao = new Votacao(publicacao.Id, ["Sim", "Não"], true, false, Agora.AddDays(7), Agora);
		contexto.Votacoes.Add(votacao);
		await contexto.SaveChangesAsync();

		return (fabrica, votacao);
	}

	/// <summary>Vota no molde da aplicação, com a votação travada. Devolve a recusa do domínio, se houve.</summary>
	private static async Task<string?> VotarAsync(Func<IntranetDbContext> fabrica, Votacao votacao, Guid usuarioId)
	{
		await using var contexto = fabrica();
		var repositorio = new VotacaoRepository(contexto);

		return await repositorio.ComVotacaoTravadaAsync<string?>(votacao.Id, async ct =>
		{
			var atual = await repositorio.GetPorPublicacaoAsync(votacao.PublicacaoId, ct);
			var participacao = await repositorio.ParticipacaoAsync(atual!.Id, usuarioId, ct);

			ResultadoDoVoto resultado;
			try
			{
				resultado = atual.Votar(usuarioId, "Pessoa Teste", new HashSet<Guid> { atual.Opcoes[0].Id }, participacao, null, Agora.AddHours(1));
			}
			catch (DomainInvariantException ex)
			{
				return ex.Message;
			}

			if (resultado.ParticipacaoNova is not null)
			{
				repositorio.Adicionar(resultado.ParticipacaoNova);
			}

			await repositorio.SaveChangesAsync(ct);

			return null;
		});
	}

	private static async Task<(Votacao Votacao, int Participacoes)> LerAsync(Func<IntranetDbContext> fabrica, Votacao votacao)
	{
		await using var contexto = fabrica();
		var lida = await new VotacaoRepository(contexto).GetPorPublicacaoAsync(votacao.PublicacaoId)
			?? throw new InvalidOperationException("Votação sumiu.");

		return (lida, await contexto.ParticipacoesNasVotacoes.CountAsync(p => p.VotacaoId == votacao.Id));
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task MesmaPessoa_DoisVotosSimultaneos_SoUmEntra(IntranetDatabaseProvider provider)
	{
		var (fabrica, votacao) = await PrepararAsync(provider);
		var usuario = Guid.NewGuid();

		var recusas = await Task.WhenAll(
			Task.Run(() => VotarAsync(fabrica, votacao, usuario)),
			Task.Run(() => VotarAsync(fabrica, votacao, usuario)));

		recusas.Count(r => r is null).Should().Be(1);
		recusas.Single(r => r is not null).Should().Be("Você já votou.");

		var (lida, participacoes) = await LerAsync(fabrica, votacao);
		lida.Opcoes[0].Votos.Should().Be(1);
		lida.Participantes.Should().Be(1);
		participacoes.Should().Be(1);
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task PessoasDiferentes_VotosSimultaneos_TodosContam(IntranetDatabaseProvider provider)
	{
		var (fabrica, votacao) = await PrepararAsync(provider);

		var recusas = await Task.WhenAll(Enumerable.Range(0, 10)
			.Select(_ => Task.Run(() => VotarAsync(fabrica, votacao, Guid.NewGuid()))));

		recusas.Should().OnlyContain(r => r == null);

		var (lida, participacoes) = await LerAsync(fabrica, votacao);
		lida.Opcoes[0].Votos.Should().Be(10);
		lida.Participantes.Should().Be(10);
		lida.Versao.Should().Be(11);
		participacoes.Should().Be(10);
	}
}
