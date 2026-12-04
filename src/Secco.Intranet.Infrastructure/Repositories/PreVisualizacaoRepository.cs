using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Infrastructure.Contexts;

namespace Secco.Intranet.Infrastructure.Repositories;

/// <summary>Persistência da pré-visualização por perfis no banco do tenant atual.</summary>
internal sealed class PreVisualizacaoRepository(IntranetDbContext context) : IPreVisualizacaoRepository
{
	public async Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default) =>
		await context.PreVisualizacoes
			.AsNoTracking()
			.FirstOrDefaultAsync(previa => previa.QuemVe == quemVe, cancellationToken)
			.ConfigureAwait(false);

	public async Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default)
	{
		var existentes = await context.PreVisualizacoes
			.Where(previa => previa.QuemVe == nova.QuemVe)
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		context.PreVisualizacoes.RemoveRange(existentes);
		context.PreVisualizacoes.Add(nova);

		// Um único SaveChanges: uma transação só para apagar e gravar.
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
	}

	public async Task<PreVisualizacao?> RemoverDeAsync(string quemVe, CancellationToken cancellationToken = default)
	{
		var existente = await context.PreVisualizacoes
			.FirstOrDefaultAsync(previa => previa.QuemVe == quemVe, cancellationToken)
			.ConfigureAwait(false);
		if (existente is null)
		{
			return null;
		}

		context.PreVisualizacoes.Remove(existente);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return existente;
	}
}
