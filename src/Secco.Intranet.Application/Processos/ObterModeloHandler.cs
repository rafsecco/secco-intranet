using Secco.Intranet.Application.Setores;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Obtém um modelo de processo com as etapas; o desativado só aparece para quem escreve no setor.</summary>
public sealed class ObterModeloHandler(IModeloDeProcessoRepository repository, ISetorRepository setores)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="modeloId">Modelo a obter.</param>
	/// <param name="quem">Quem está consultando.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<ModeloDto>> HandleAsync(Guid setorId, Guid modeloId, QuemAge quem, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);

		var modelo = await repository.GetAsync(modeloId, cancellationToken).ConfigureAwait(false);

		if (modelo is null || modelo.SetorId != setorId || (!modelo.Ativo && !quem.Escreve(setorId)))
		{
			return IntranetErrors.Processos.ModeloNotFound;
		}

		return await ApoioDeModelos.MontarDtoAsync(modelo, setores, quem, cancellationToken).ConfigureAwait(false);
	}
}
