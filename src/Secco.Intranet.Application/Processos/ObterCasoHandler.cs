using Secco.Intranet.Application.Setores;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Monta a página de um caso. Quem não pode ver o caso recebe o mesmo "não encontrado" de um caso inexistente.</summary>
public sealed class ObterCasoHandler(ICasoDeProcessoRepository casos, ISetorRepository setores, RelogioDeProcessos relogio)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="id">Caso consultado.</param>
	/// <param name="quem">Quem consulta.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<CasoDto>> HandleAsync(Guid id, QuemAge quem, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);

		var caso = await casos.GetAsync(id, cancellationToken).ConfigureAwait(false);

		if (caso is null || !ApoioDeCasos.PodeVer(caso, quem))
		{
			return IntranetErrors.Processos.CasoNotFound;
		}

		return await ApoioDeCasos.MontarAsync(caso, quem, setores, relogio.Hoje(), cancellationToken).ConfigureAwait(false);
	}
}
