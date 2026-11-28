using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Avisos que os casos de uso disparam depois de gravar. A falha de um aviso nunca desfaz o que foi
/// gravado: quem chama registra em log e segue.
/// </summary>
public interface IAvisosDeProcesso
{
	/// <summary>Etapas que acabaram de abrir (na abertura do caso ou pela conclusão de outra etapa).</summary>
	/// <param name="caso">Caso a que as etapas pertencem.</param>
	/// <param name="etapas">Etapas abertas.</param>
	/// <param name="ct">Token de cancelamento.</param>
	Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default);

	/// <summary>O caso terminou: foi concluído ou cancelado.</summary>
	/// <param name="caso">Caso encerrado.</param>
	/// <param name="ct">Token de cancelamento.</param>
	Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default);

	/// <summary>A etapa passou do vencimento.</summary>
	/// <param name="caso">Caso da etapa.</param>
	/// <param name="etapa">Etapa atrasada.</param>
	/// <param name="ct">Token de cancelamento.</param>
	Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default);
}

/// <summary>Implementação que não avisa ninguém; vale até a Web registrar a de verdade.</summary>
internal sealed class AvisosDeProcessoNulos : IAvisosDeProcesso
{
	public Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default) =>
		Task.CompletedTask;

	public Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default) => Task.CompletedTask;

	public Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default) => Task.CompletedTask;
}
