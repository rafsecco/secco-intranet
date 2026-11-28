using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Conclui uma etapa aberta, com comentário e anexos opcionais. Os arquivos vão para o armazenamento antes da
/// trava do caso; se a regra recusar ou a gravação falhar, são apagados. Os avisos saem só depois de gravar.
/// </summary>
public sealed class ConcluirEtapaHandler(
	ICasoDeProcessoRepository casos,
	ISetorRepository setores,
	IArquivoStore arquivos,
	DocumentoOptions opcoesDeArquivo,
	RelogioDeProcessos relogio,
	IAvisosDeProcesso avisos,
	ITrilhaDeAuditoria trilha,
	ILogger<ConcluirEtapaHandler> logger)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de conclusão.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(ConcluirEtapaCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Quem);

		var preparados = await ApoioDeCasos.PrepararAnexosAsync(command.Anexos, opcoesDeArquivo, cancellationToken).ConfigureAwait(false);

		if (preparados.IsFailure)
		{
			return Result.Failure(preparados.Error);
		}

		var gravados = await ApoioDeCasos.GravarAsync(preparados.Value, arquivos, logger, cancellationToken).ConfigureAwait(false);

		Desfecho desfecho;

		try
		{
			desfecho = await casos
				.ComCasoTravadoAsync(command.CasoId, token => ConcluirAsync(command, gravados, token), cancellationToken)
				.ConfigureAwait(false);
		}
		catch
		{
			await ApoioDeCasos.RemoverAsync(gravados, arquivos, logger).ConfigureAwait(false);

			throw;
		}

		if (desfecho.Erro is not null)
		{
			await ApoioDeCasos.RemoverAsync(gravados, arquivos, logger).ConfigureAwait(false);

			return Result.Failure(desfecho.Erro);
		}

		var caso = desfecho.Caso!;

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoCasoConcluirEtapa,
					RecursosDeAuditoria.ProcessoCaso,
					caso.Id.ToString(),
					ApoioDeCasos.Metadata(caso, ("etapaId", command.EtapaId), ("anexos", gravados.Count), ("casoConcluido", caso.Estado == EstadoDoCaso.Concluido))),
				cancellationToken)
			.ConfigureAwait(false);

		if (desfecho.Abriram.Count > 0)
		{
			await ApoioDeCasos
				.AvisarAsync(() => avisos.EtapasAbertasAsync(caso, desfecho.Abriram, cancellationToken), logger, "etapas abertas")
				.ConfigureAwait(false);
		}

		if (caso.Estado == EstadoDoCaso.Concluido)
		{
			await ApoioDeCasos
				.AvisarAsync(() => avisos.CasoTerminadoAsync(caso, cancellationToken), logger, "caso concluído")
				.ConfigureAwait(false);
		}

		return Result.Success();
	}

	private async Task<Desfecho> ConcluirAsync(ConcluirEtapaCommand command, IReadOnlyList<AnexoGravado> gravados, CancellationToken ct)
	{
		var caso = await casos.GetAsync(command.CasoId, ct).ConfigureAwait(false);
		var (etapa, erro) = await ApoioDeCasos
			.LocalizarEtapaParaAgirAsync(caso, command.EtapaId, command.Quem, setores, ct)
			.ConfigureAwait(false);

		if (erro is not null)
		{
			return new Desfecho(erro, null, []);
		}

		if (etapa!.Itens.Any(item => !item.Marcado))
		{
			return new Desfecho(IntranetErrors.Processos.ItensPendentes, null, []);
		}

		if (command.Comentario is { Length: > CasoDeProcesso.ComentarioMaximo })
		{
			return new Desfecho(
				IntranetErrors.Processos.CasoInvalido($"O comentário da conclusão aceita até {CasoDeProcesso.ComentarioMaximo} caracteres."),
				null,
				[]);
		}

		var autor = ApoioDeCasos.AutorDe(command.Quem);
		var agora = relogio.Agora();

		IReadOnlyList<EtapaDoCaso> abriram;

		try
		{
			// Os anexos entram antes: concluída a última etapa, o caso deixa de aceitar anexo.
			ApoioDeCasos.Anexar(caso!, gravados, etapa.Id, autor, agora);
			abriram = caso!.ConcluirEtapa(etapa.Id, command.Comentario, autor, agora, relogio.CalcularVencimento);
		}
		catch (DomainInvariantException ex)
		{
			// Descarta o que já foi aplicado no objeto rastreado: nada disso pode ser gravado.
			await casos.RecarregarAsync(caso!.Id, ct).ConfigureAwait(false);

			return new Desfecho(IntranetErrors.Processos.CasoInvalido(ex.Message), null, []);
		}

		await casos.SaveChangesAsync(ct).ConfigureAwait(false);

		return new Desfecho(null, caso, abriram);
	}

	private sealed record Desfecho(Error? Erro, CasoDeProcesso? Caso, IReadOnlyList<EtapaDoCaso> Abriram);
}
