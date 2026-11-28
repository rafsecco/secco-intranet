namespace Secco.Intranet.Application.Processos;

/// <summary>Conta as etapas abertas dos setores em que a pessoa escreve: o mesmo conjunto da lista "Com os meus setores".</summary>
public sealed class ContarPendenciasHandler(ICasoDeProcessoRepository casos)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="quem">Quem consulta.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public Task<int> HandleAsync(QuemAge quem, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);

		return casos.ContarEtapasAbertasDosSetoresAsync(quem.SetoresComEscrita, cancellationToken);
	}
}
