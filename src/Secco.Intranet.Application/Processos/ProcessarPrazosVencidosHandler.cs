using Microsoft.Extensions.Logging;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Varredura das etapas abertas que passaram do vencimento: cada uma avisa uma vez. O aviso só sai
/// depois de gravada a marca, e a falha de um caso não impede os demais.
/// </summary>
/// <param name="casos">Repositório dos casos.</param>
/// <param name="relogio">Relógio dos processos.</param>
/// <param name="avisos">Avisos do motor.</param>
/// <param name="logger">Log.</param>
public sealed partial class ProcessarPrazosVencidosHandler(
	ICasoDeProcessoRepository casos,
	RelogioDeProcessos relogio,
	IAvisosDeProcesso avisos,
	ILogger<ProcessarPrazosVencidosHandler> logger)
{
	/// <summary>Quantos casos uma varredura trata no máximo.</summary>
	public const int TamanhoDoLote = 50;

	/// <summary>Executa a varredura no tenant atual.</summary>
	/// <param name="ct">Token de cancelamento.</param>
	/// <returns>Quantas etapas foram avisadas.</returns>
	public async Task<int> HandleAsync(CancellationToken ct = default)
	{
		var hoje = relogio.Hoje();
		var candidatos = await casos.ListarComEtapaVencidaSemAvisoAsync(hoje, TamanhoDoLote, ct).ConfigureAwait(false);
		var avisadas = 0;

		foreach (var id in candidatos.Select(caso => caso.Id).ToList())
		{
			try
			{
				avisadas += await ProcessarCasoAsync(id, hoje, ct).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception exception)
			{
				LogFalhaNoCaso(logger, exception, id);
			}
		}

		return avisadas;
	}

	private async Task<int> ProcessarCasoAsync(Guid id, DateOnly hoje, CancellationToken ct)
	{
		var (caso, etapas) = await casos.ComCasoTravadoAsync<(CasoDeProcesso? Caso, IReadOnlyList<EtapaDoCaso> Etapas)>(
			id,
			async token =>
			{
				// Relê sob a trava: o caso pode ter sido concluído ou avisado por outra instância.
				var atual = await casos.RecarregarAsync(id, token).ConfigureAwait(false);

				if (atual is not { Estado: EstadoDoCaso.EmAndamento })
				{
					return (atual, []);
				}

				var vencidas = atual.Etapas.Where(etapa => etapa.Atrasada(hoje) && !etapa.AvisoDeAtrasoEnviado).ToList();

				foreach (var etapa in vencidas)
				{
					atual.RegistrarAvisoDeAtraso(etapa.Id);
				}

				if (vencidas.Count > 0)
				{
					await casos.SaveChangesAsync(token).ConfigureAwait(false);
				}

				return (atual, vencidas);
			},
			ct).ConfigureAwait(false);

		foreach (var etapa in etapas)
		{
			await avisos.EtapaAtrasadaAsync(caso!, etapa, ct).ConfigureAwait(false);
		}

		return etapas.Count;
	}

	[LoggerMessage(EventId = 1, Level = LogLevel.Error,
		Message = "Falha ao processar os prazos do caso de processo {CasoId}; os demais seguem.")]
	private static partial void LogFalhaNoCaso(ILogger logger, Exception exception, Guid casoId);
}
