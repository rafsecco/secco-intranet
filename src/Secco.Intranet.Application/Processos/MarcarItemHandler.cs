using Secco.Intranet.Application.Setores;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Marca ou desmarca um item do checklist de uma etapa aberta.</summary>
public sealed class MarcarItemHandler(ICasoDeProcessoRepository casos, ISetorRepository setores, RelogioDeProcessos relogio)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(MarcarItemCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Quem);

		return await casos
			.ComCasoTravadoAsync(command.CasoId, token => MarcarAsync(command, token), cancellationToken)
			.ConfigureAwait(false);
	}

	private async Task<Result> MarcarAsync(MarcarItemCommand command, CancellationToken ct)
	{
		var caso = await casos.GetAsync(command.CasoId, ct).ConfigureAwait(false);
		var (etapa, erro) = await ApoioDeCasos
			.LocalizarEtapaParaAgirAsync(caso, command.EtapaId, command.Quem, setores, ct)
			.ConfigureAwait(false);

		if (erro is not null)
		{
			return Result.Failure(erro);
		}

		try
		{
			caso!.MarcarItem(etapa!.Id, command.Indice, command.Marcado, ApoioDeCasos.AutorDe(command.Quem), relogio.Agora());
		}
		catch (DomainInvariantException ex)
		{
			return Result.Failure(IntranetErrors.Processos.CasoInvalido(ex.Message));
		}

		await casos.SaveChangesAsync(ct).ConfigureAwait(false);

		return Result.Success();
	}
}
