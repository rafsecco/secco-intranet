using Secco.Intranet.Application.Documentos;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Entrega o conteúdo decifrado de um anexo no fluxo de destino, só a quem pode ver o caso. Os arquivos não têm
/// endereço público: a regra de visibilidade é avaliada a cada download.
/// </summary>
public sealed class BaixarAnexoHandler(ICasoDeProcessoRepository casos, IArquivoStore arquivos)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="casoId">Caso do anexo.</param>
	/// <param name="anexoId">Anexo pedido.</param>
	/// <param name="quem">Quem baixa.</param>
	/// <param name="destino">Fluxo que recebe o conteúdo (normalmente o corpo da resposta).</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	/// <returns>Os metadados do anexo; o conteúdo só é escrito quando a pessoa pode ver o caso.</returns>
	public async Task<Result<AnexoDto>> HandleAsync(
		Guid casoId, Guid anexoId, QuemAge quem, Stream destino, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);
		ArgumentNullException.ThrowIfNull(destino);

		var caso = await casos.GetAsync(casoId, cancellationToken).ConfigureAwait(false);

		if (caso is null || !ApoioDeCasos.PodeVer(caso, quem))
		{
			return IntranetErrors.Processos.CasoNotFound;
		}

		var anexo = caso.Anexos.FirstOrDefault(a => a.Id == anexoId);

		if (anexo is null)
		{
			return IntranetErrors.Processos.AnexoNotFound;
		}

		await arquivos
			.EscreverEmAsync(anexo.CaminhoRelativo, anexo.ChaveEmbrulhada, destino, cancellationToken)
			.ConfigureAwait(false);

		return ApoioDeCasos.MontarAnexo(anexo);
	}
}
