using Secco.Intranet.Application.Processos;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Tests.Support;

/// <summary>Repositório de <see cref="CasoDeProcesso"/> em memória, para os testes de handler.</summary>
public sealed class CasoDeProcessoRepositorioFalso : ICasoDeProcessoRepository
{
	/// <summary>Casos existentes — os testes montam o cenário mexendo aqui direto.</summary>
	public List<CasoDeProcesso> Casos { get; } = [];

	/// <summary>Quantas vezes uma gravação foi pedida.</summary>
	public int Gravacoes { get; private set; }

	/// <summary>Quantas vezes a trava foi tomada.</summary>
	public int Travas { get; private set; }

	/// <summary>Quando informada, é lançada por <see cref="SaveChangesAsync"/>.</summary>
	public Exception? FalhaAoGravar { get; set; }

	public async Task<T> ComCasoTravadoAsync<T>(Guid casoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default)
	{
		Travas++;

		return await acao(ct);
	}

	public Task AddAsync(CasoDeProcesso caso, CancellationToken ct = default)
	{
		Casos.Add(caso);
		Gravacoes++;

		return Task.CompletedTask;
	}

	public Task<CasoDeProcesso?> GetAsync(Guid id, CancellationToken ct = default) =>
		Task.FromResult(Casos.FirstOrDefault(caso => caso.Id == id));

	public Task<IReadOnlyList<EtapaPendente>> ListarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyList<EtapaPendente>>([.. Abertas(setores)
			.OrderBy(par => par.Etapa.VenceEm)
			.Select(par => new EtapaPendente(
				par.Caso.Id, par.Caso.Titulo, par.Etapa.Id, par.Etapa.Nome, par.Etapa.SetorResponsavelId, par.Etapa.NomeDoSetor, par.Etapa.VenceEm!.Value))]);

	public Task<int> ContarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default) =>
		Task.FromResult(Abertas(setores).Count());

	public Task<IReadOnlyList<CasoDeProcesso>> ListarAbertosPorAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyList<CasoDeProcesso>>([.. Casos
			.Where(caso => caso.AbertoPor.UsuarioId == usuarioId
				&& (caso.Estado == EstadoDoCaso.EmAndamento || caso.TerminadoEm >= agora.AddDays(-30)))
			.OrderByDescending(caso => caso.AbertoEm)]);

	public Task<IReadOnlyList<CasoDeProcesso>> ListarComEtapaVencidaSemAvisoAsync(DateOnly hoje, int limite, CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyList<CasoDeProcesso>>([.. Casos
			.Where(caso => caso.Estado == EstadoDoCaso.EmAndamento
				&& caso.Etapas.Any(etapa => etapa.Atrasada(hoje) && !etapa.AvisoDeAtrasoEnviado))
			.Take(limite)]);

	public Task<bool> TentarGravarAsync(CasoDeProcesso caso, CancellationToken ct = default) => Task.FromResult(true);

	public Task<CasoDeProcesso?> RecarregarAsync(Guid id, CancellationToken ct = default) => GetAsync(id, ct);

	public Task SaveChangesAsync(CancellationToken ct = default)
	{
		if (FalhaAoGravar is not null)
		{
			throw FalhaAoGravar;
		}

		Gravacoes++;

		return Task.CompletedTask;
	}

	private IEnumerable<(CasoDeProcesso Caso, EtapaDoCaso Etapa)> Abertas(IReadOnlySet<Guid> setores) =>
		Casos
			.Where(caso => caso.Estado == EstadoDoCaso.EmAndamento)
			.SelectMany(caso => caso.Etapas.Select(etapa => (Caso: caso, Etapa: etapa)))
			.Where(par => par.Etapa.Estado == EstadoDaEtapa.Aberta && setores.Contains(par.Etapa.SetorResponsavelId));
}

/// <summary>Avisos de processo que guardam o que receberam e podem falhar de propósito.</summary>
public sealed class AvisosDeProcessoFalsos : IAvisosDeProcesso
{
	/// <summary>Etapas avisadas como abertas, por chamada.</summary>
	public List<IReadOnlyList<EtapaDoCaso>> EtapasAbertas { get; } = [];

	/// <summary>Casos avisados como terminados.</summary>
	public List<CasoDeProcesso> CasosTerminados { get; } = [];

	/// <summary>Etapas avisadas como atrasadas.</summary>
	public List<(CasoDeProcesso Caso, EtapaDoCaso Etapa)> EtapasAtrasadas { get; } = [];

	/// <summary>Quando verdadeiro, todo aviso lança.</summary>
	public bool Falhar { get; set; }

	public Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default)
	{
		EtapasAbertas.Add(etapas);

		return Falhar ? throw new InvalidOperationException("Aviso fora do ar.") : Task.CompletedTask;
	}

	public Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default)
	{
		CasosTerminados.Add(caso);

		return Falhar ? throw new InvalidOperationException("Aviso fora do ar.") : Task.CompletedTask;
	}

	public Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default)
	{
		EtapasAtrasadas.Add((caso, etapa));

		return Falhar ? throw new InvalidOperationException("Aviso fora do ar.") : Task.CompletedTask;
	}
}
