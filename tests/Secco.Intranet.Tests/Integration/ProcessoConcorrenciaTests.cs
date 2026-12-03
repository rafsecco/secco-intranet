using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Infrastructure;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.Intranet.Infrastructure.Repositories;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// A trava do caso nos dois engines (ADR-0018): conclusões simultâneas se serializam, só uma passa
/// e a etapa que depende de várias abre uma única vez.
/// </summary>
[Collection(BancosDeMigracaoColecao.Nome)]
public class ProcessoConcorrenciaTests(BancosDeMigracaoFixture bancos)
{
	private const int Tarefas = 6;

	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

	private static readonly Autor Maria = new(Guid.NewGuid(), "Maria Teste");

	public static TheoryData<IntranetDatabaseProvider> Engines => new()
	{
		IntranetDatabaseProvider.SqlServer,
		IntranetDatabaseProvider.PostgreSql,
	};

	private static DateOnly Vencimento(DateTimeOffset aberta, int prazo) =>
		DateOnly.FromDateTime(aberta.UtcDateTime).AddDays(prazo);

	/// <summary>Banco migrado com um caso gravado; <paramref name="montar"/> monta o modelo a partir do setor.</summary>
	private async Task<(Func<IntranetDbContext> Contexto, CasoDeProcesso Caso)> PrepararAsync(
		IntranetDatabaseProvider provider, Action<ModeloDeProcesso, Guid> montar, Action<CasoDeProcesso>? antes = null)
	{
		var fabrica = await bancos.CriarFabricaDeContextosAsync(provider);

		await using var contexto = fabrica();
		await contexto.Database.MigrateAsync();

		var setor = new Setor("Setor Teste", "setor-teste");
		contexto.Setores.Add(setor);

		var modelo = new ModeloDeProcesso(setor.Id, "Modelo Teste", null, QuemPodeAbrir.SetorDono);
		montar(modelo, setor.Id);
		contexto.Add(modelo);

		var caso = CasoDeProcesso.Abrir(
			modelo, new Dictionary<Guid, string> { [setor.Id] = setor.Nome }, "Caso Teste", null, Maria, Agora, Vencimento);
		antes?.Invoke(caso);
		contexto.Add(caso);
		await contexto.SaveChangesAsync();

		return (fabrica, caso);
	}

	/// <summary>Conclui a etapa no mesmo molde da aplicação: carrega e grava com o caso travado. Devolve o que a conclusão abriu.</summary>
	private static async Task<IReadOnlyList<Guid>?> TentarConcluirAsync(Func<IntranetDbContext> fabrica, Guid casoId, int ordem)
	{
		await using var contexto = fabrica();
		var repositorio = new CasoDeProcessoRepository(contexto);

		return await repositorio.ComCasoTravadoAsync<IReadOnlyList<Guid>?>(casoId, async ct =>
		{
			var caso = await repositorio.GetAsync(casoId, ct);
			var etapa = caso!.Etapas.Single(e => e.Ordem == ordem);

			IReadOnlyList<EtapaDoCaso> abriram;
			try
			{
				abriram = caso.ConcluirEtapa(etapa.Id, null, Maria, Agora.AddHours(1), Vencimento);
			}
			catch (DomainInvariantException)
			{
				return null;
			}

			await repositorio.SaveChangesAsync(ct);

			return abriram.Select(e => e.Id).ToList();
		});
	}

	private static async Task<CasoDeProcesso> LerAsync(Func<IntranetDbContext> fabrica, Guid casoId)
	{
		await using var contexto = fabrica();

		return await new CasoDeProcessoRepository(contexto).GetAsync(casoId) ?? throw new InvalidOperationException("Caso sumiu.");
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task DuasConclusoesSimultaneas_SoUmaEntra(IntranetDatabaseProvider provider)
	{
		var (fabrica, caso) = await PrepararAsync(provider, (modelo, setorId) =>
			modelo.AdicionarEtapa(new DadosDaEtapa("Única", setorId, 3, null, [], null)));

		var resultados = await Task.WhenAll(Enumerable.Range(0, Tarefas)
			.Select(_ => Task.Run(() => TentarConcluirAsync(fabrica, caso.Id, 0))));

		resultados.Count(abriram => abriram is not null).Should().Be(1);

		var lido = await LerAsync(fabrica, caso.Id);
		lido.Estado.Should().Be(EstadoDoCaso.Concluido);
		lido.Etapas.Should().ContainSingle().Which.Estado.Should().Be(EstadoDaEtapa.Concluida);
		lido.Versao.Should().Be(1);
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task ConcluirASegundaEAQuartaAoMesmoTempo_AQuintaAbreUmaVez(IntranetDatabaseProvider provider)
	{
		var (fabrica, caso) = await PrepararAsync(
			provider,
			(modelo, setorId) =>
			{
				var primeira = modelo.AdicionarEtapa(new DadosDaEtapa("Primeira", setorId, 3, null, [], null));
				var segunda = modelo.AdicionarEtapa(new DadosDaEtapa("Segunda", setorId, 3, null, [], [primeira.Id]));
				modelo.AdicionarEtapa(new DadosDaEtapa("Terceira", setorId, 3, null, [], [primeira.Id]));
				var quarta = modelo.AdicionarEtapa(new DadosDaEtapa("Quarta", setorId, 3, null, [], [primeira.Id]));
				modelo.AdicionarEtapa(new DadosDaEtapa("Quinta", setorId, 3, null, [], [segunda.Id, quarta.Id]));
			},
			// A primeira já foi concluída: a segunda, a terceira e a quarta estão abertas.
			caso => caso.ConcluirEtapa(caso.Etapas[0].Id, null, Maria, Agora, Vencimento));

		var quinta = caso.Etapas.Single(e => e.Ordem == 4).Id;

		var resultados = await Task.WhenAll(
			Task.Run(() => TentarConcluirAsync(fabrica, caso.Id, 1)),
			Task.Run(() => TentarConcluirAsync(fabrica, caso.Id, 3)));

		resultados.Should().OnlyContain(abriram => abriram != null);
		resultados.Count(abriram => abriram!.Contains(quinta)).Should().Be(1);

		var lido = await LerAsync(fabrica, caso.Id);
		lido.Etapas.Single(e => e.Ordem == 4).Estado.Should().Be(EstadoDaEtapa.Aberta);
		lido.Etapas.Single(e => e.Ordem == 1).Estado.Should().Be(EstadoDaEtapa.Concluida);
		lido.Etapas.Single(e => e.Ordem == 2).Estado.Should().Be(EstadoDaEtapa.Aberta);
		lido.Etapas.Single(e => e.Ordem == 3).Estado.Should().Be(EstadoDaEtapa.Concluida);
		lido.Estado.Should().Be(EstadoDoCaso.EmAndamento);
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task AcaoQueLanca_NadaFicaGravado(IntranetDatabaseProvider provider)
	{
		var (fabrica, caso) = await PrepararAsync(provider, (modelo, setorId) =>
			modelo.AdicionarEtapa(new DadosDaEtapa("Única", setorId, 3, null, [], null)));

		await using (var contexto = fabrica())
		{
			var repositorio = new CasoDeProcessoRepository(contexto);

			var tentar = async () => await repositorio.ComCasoTravadoAsync<bool>(caso.Id, async ct =>
			{
				var carregado = await repositorio.GetAsync(caso.Id, ct);
				carregado!.Comentar("Vai sumir", Maria, Agora);
				await repositorio.SaveChangesAsync(ct);

				throw new InvalidOperationException("falha depois de gravar");
			});

			await tentar.Should().ThrowAsync<InvalidOperationException>().WithMessage("falha depois de gravar");
		}

		(await LerAsync(fabrica, caso.Id)).Comentarios.Should().BeEmpty();

		// A trava foi solta com o rollback: o mesmo caso aceita a conclusão logo em seguida.
		(await TentarConcluirAsync(fabrica, caso.Id, 0)).Should().NotBeNull();
	}

	[Theory]
	[MemberData(nameof(Engines))]
	public async Task TentarGravar_CasoAlteradoPorOutroContexto_DevolveFalsoERecarrega(IntranetDatabaseProvider provider)
	{
		var (fabrica, caso) = await PrepararAsync(provider, (modelo, setorId) =>
			modelo.AdicionarEtapa(new DadosDaEtapa("Única", setorId, 3, null, [], null)));

		await using var contextoA = fabrica();
		var repositorioA = new CasoDeProcessoRepository(contextoA);
		var emA = await repositorioA.GetAsync(caso.Id);

		await using (var contextoB = fabrica())
		{
			var repositorioB = new CasoDeProcessoRepository(contextoB);
			var emB = await repositorioB.GetAsync(caso.Id);
			emB!.Comentar("Primeiro", Maria, Agora);
			await repositorioB.SaveChangesAsync();
		}

		emA!.Comentar("Segundo", Maria, Agora);

		(await repositorioA.TentarGravarAsync(emA)).Should().BeFalse();

		var recarregado = await repositorioA.RecarregarAsync(caso.Id);
		recarregado.Should().NotBeNull();
		recarregado.Comentarios.Select(c => c.Texto).Should().Equal("Primeiro");
		recarregado.Versao.Should().Be(1);

		(await repositorioA.TentarGravarAsync(recarregado)).Should().BeTrue();
	}
}
