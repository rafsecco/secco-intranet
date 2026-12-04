namespace Secco.Intranet.Web.PreVisualizacao;

/// <summary>
/// A pré-visualização em vigor na requisição atual, guardada em <c>HttpContext.Features</c> pelo
/// <see cref="PreVisualizacaoMiddleware"/>.
/// </summary>
/// <param name="AlvoId">Conta cujos perfis estão sendo vistos.</param>
/// <param name="RotuloDoAlvo">Nome da conta-alvo.</param>
/// <param name="Perfis">Perfis da conta-alvo.</param>
/// <param name="AvisoDaConta">Aviso sobre a conta-alvo, quando houver.</param>
/// <param name="ExpiraEm">Instante em que a pré-visualização vence.</param>
public sealed record PreVisualizacaoAtiva(
	Guid AlvoId,
	string RotuloDoAlvo,
	IReadOnlyList<string> Perfis,
	string? AvisoDaConta,
	DateTimeOffset ExpiraEm);
