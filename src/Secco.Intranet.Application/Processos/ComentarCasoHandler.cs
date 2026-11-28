using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Comenta um caso em andamento, com anexos opcionais ligados ao caso. Os arquivos vão para o armazenamento antes
/// da trava do caso; se a regra recusar ou a gravação falhar, são apagados.
/// </summary>
public sealed class ComentarCasoHandler(
	ICasoDeProcessoRepository casos,
	IArquivoStore arquivos,
	DocumentoOptions opcoesDeArquivo,
	RelogioDeProcessos relogio,
	ITrilhaDeAuditoria trilha,
	ILogger<ComentarCasoHandler> logger)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de comentário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(ComentarCasoCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Quem);

		if (string.IsNullOrWhiteSpace(command.Texto))
		{
			return Result.Failure(IntranetErrors.Processos.ComentarioRequired);
		}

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
				.ComCasoTravadoAsync(command.CasoId, token => ComentarAsync(command, gravados, token), cancellationToken)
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

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoCasoComentar,
					RecursosDeAuditoria.ProcessoCaso,
					desfecho.Caso!.Id.ToString(),
					ApoioDeCasos.Metadata(desfecho.Caso, ("anexos", gravados.Count))),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}

	private async Task<Desfecho> ComentarAsync(ComentarCasoCommand command, IReadOnlyList<AnexoGravado> gravados, CancellationToken ct)
	{
		var caso = await casos.GetAsync(command.CasoId, ct).ConfigureAwait(false);

		if (caso is null || !ApoioDeCasos.PodeVer(caso, command.Quem))
		{
			return new Desfecho(IntranetErrors.Processos.CasoNotFound, null);
		}

		if (caso.Estado != EstadoDoCaso.EmAndamento)
		{
			return new Desfecho(IntranetErrors.Processos.CasoEncerrado, null);
		}

		var autor = ApoioDeCasos.AutorDe(command.Quem);
		var agora = relogio.Agora();

		try
		{
			// O comentário confere o texto antes de mudar qualquer coisa; só depois entram os anexos.
			caso.Comentar(command.Texto!, autor, agora);
			ApoioDeCasos.Anexar(caso, gravados, null, autor, agora);
		}
		catch (DomainInvariantException ex)
		{
			return new Desfecho(IntranetErrors.Processos.CasoInvalido(ex.Message), null);
		}

		await casos.SaveChangesAsync(ct).ConfigureAwait(false);

		return new Desfecho(null, caso);
	}

	private sealed record Desfecho(Error? Erro, CasoDeProcesso? Caso);
}
