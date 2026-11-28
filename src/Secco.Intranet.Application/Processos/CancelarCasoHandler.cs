using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Cancela um caso em andamento. Só quem abriu o caso ou escreve no setor dono do processo cancela.</summary>
public sealed class CancelarCasoHandler(
	ICasoDeProcessoRepository casos,
	RelogioDeProcessos relogio,
	IAvisosDeProcesso avisos,
	ITrilhaDeAuditoria trilha,
	ILogger<CancelarCasoHandler> logger)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de cancelamento.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(CancelarCasoCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Quem);

		if (string.IsNullOrWhiteSpace(command.Motivo))
		{
			return Result.Failure(IntranetErrors.Processos.MotivoRequired);
		}

		var desfecho = await casos
			.ComCasoTravadoAsync(command.CasoId, token => CancelarAsync(command, token), cancellationToken)
			.ConfigureAwait(false);

		if (desfecho.Erro is not null)
		{
			return Result.Failure(desfecho.Erro);
		}

		var caso = desfecho.Caso!;

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoCasoCancelar, RecursosDeAuditoria.ProcessoCaso, caso.Id.ToString(), ApoioDeCasos.Metadata(caso)),
				cancellationToken)
			.ConfigureAwait(false);

		await ApoioDeCasos
			.AvisarAsync(() => avisos.CasoTerminadoAsync(caso, cancellationToken), logger, "caso cancelado")
			.ConfigureAwait(false);

		return Result.Success();
	}

	private async Task<Desfecho> CancelarAsync(CancelarCasoCommand command, CancellationToken ct)
	{
		var caso = await casos.GetAsync(command.CasoId, ct).ConfigureAwait(false);

		if (caso is null || !ApoioDeCasos.PodeVer(caso, command.Quem))
		{
			return new Desfecho(IntranetErrors.Processos.CasoNotFound, null);
		}

		if (!ApoioDeCasos.Abriu(caso, command.Quem) && !command.Quem.Escreve(caso.SetorDonoId))
		{
			return new Desfecho(IntranetErrors.Processos.CancelamentoNaoPermitido, null);
		}

		if (caso.Estado != EstadoDoCaso.EmAndamento)
		{
			return new Desfecho(IntranetErrors.Processos.CasoEncerrado, null);
		}

		try
		{
			caso.Cancelar(command.Motivo!, ApoioDeCasos.AutorDe(command.Quem), relogio.Agora());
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
