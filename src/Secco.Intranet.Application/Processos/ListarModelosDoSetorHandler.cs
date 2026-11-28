using Secco.Intranet.Application.Setores;

namespace Secco.Intranet.Application.Processos;

/// <summary>Lista os modelos de um setor; quem só lê não vê os desativados.</summary>
public sealed class ListarModelosDoSetorHandler(IModeloDeProcessoRepository repository, ISetorRepository setores)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="setorId">Setor dono dos modelos.</param>
	/// <param name="quem">Quem está consultando.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<IReadOnlyList<ModeloDto>> HandleAsync(Guid setorId, QuemAge quem, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);

		var modelos = await repository.ListarDoSetorAsync(setorId, cancellationToken).ConfigureAwait(false);
		var visiveis = quem.Escreve(setorId) ? modelos : [.. modelos.Where(modelo => modelo.Ativo)];

		return await ApoioDeModelos.MontarTodosAsync(visiveis, setores, quem, cancellationToken).ConfigureAwait(false);
	}
}
