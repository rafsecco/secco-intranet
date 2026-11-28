using System.Globalization;
using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Avisos no sino (canal in-app) do motor de processos. A falha do notificador nunca sobe: o que foi
/// gravado fica gravado e o aviso perdido só vira log.
/// </summary>
/// <param name="pessoas">Quem escreve no setor da etapa.</param>
/// <param name="notificador">Porta de envio.</param>
/// <param name="logger">Log.</param>
public sealed partial class AvisosDeProcesso(
	IPessoasComEscritaNoSetor pessoas,
	INotificadorDeMensagens notificador,
	ILogger<AvisosDeProcesso> logger) : IAvisosDeProcesso
{
	/// <summary>Valor do campo de origem das mensagens.</summary>
	public const string Origem = "processos";

	/// <summary>Valor do campo de tipo das mensagens.</summary>
	public const string Tipo = "processo";

	// Formato fixo em pt-BR até o projeto de i18n trazer o FormatoDeDatas (hoje um tipo da Web).
	private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

	/// <inheritdoc />
	public async Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(caso);
		ArgumentNullException.ThrowIfNull(etapas);

		foreach (var etapa in etapas)
		{
			await EnviarParaOSetorAsync(
				caso, etapa, $"Etapa aberta: {etapa.Nome}", $"{caso.Titulo} — prazo até {Data(etapa.VenceEm)}", ct).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public async Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(caso);
		ArgumentNullException.ThrowIfNull(etapa);

		await EnviarParaOSetorAsync(
			caso, etapa, $"Etapa atrasada: {etapa.Nome}", $"{caso.Titulo} — venceu em {Data(etapa.VenceEm)}", ct).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(caso);

		var cancelado = caso.Estado == EstadoDoCaso.Cancelado;
		var titulo = cancelado ? $"Processo cancelado: {caso.Titulo}" : $"Processo concluído: {caso.Titulo}";
		var resumo = cancelado ? caso.MotivoDoCancelamento ?? string.Empty : caso.NomeDoModelo;

		await EnviarAsync(caso, titulo, resumo, [new DestinoDaMensagem(caso.AbertoPor.UsuarioId, null)], ct).ConfigureAwait(false);
	}

	private static string Data(DateOnly? data) => data?.ToString("dd/MM/yyyy", Cultura) ?? string.Empty;

	private async Task EnviarParaOSetorAsync(
		CasoDeProcesso caso, EtapaDoCaso etapa, string titulo, string resumo, CancellationToken ct)
	{
		IReadOnlyList<DestinoDaMensagem> destinos;

		try
		{
			destinos = await pessoas.ListarAsync(etapa.SetorResponsavelId, ct).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			LogFalhaAoListar(logger, exception, caso.Id, etapa.Id);

			return;
		}

		await EnviarAsync(caso, titulo, resumo, destinos, ct).ConfigureAwait(false);
	}

	private async Task EnviarAsync(
		CasoDeProcesso caso, string titulo, string resumo, IReadOnlyList<DestinoDaMensagem> destinos, CancellationToken ct)
	{
		if (destinos.Count == 0)
		{
			return;
		}

		try
		{
			await notificador
				.EnviarLoteAsync(
					new MensagemParaEnviar(
						titulo, resumo, $"/processos/casos/{caso.Id}", [CanaisDaPrioridade.InApp], Origem, Tipo, destinos, null),
					ct)
				.ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			LogFalhaAoEnviar(logger, exception, caso.Id);
		}
	}

	[LoggerMessage(EventId = 1, Level = LogLevel.Warning,
		Message = "Falha ao avisar o caso de processo {CasoId}; o que foi gravado segue valendo.")]
	private static partial void LogFalhaAoEnviar(ILogger logger, Exception exception, Guid casoId);

	[LoggerMessage(EventId = 2, Level = LogLevel.Warning,
		Message = "Falha ao listar quem avisar da etapa {EtapaId} do caso de processo {CasoId}.")]
	private static partial void LogFalhaAoListar(ILogger logger, Exception exception, Guid casoId, Guid etapaId);
}
