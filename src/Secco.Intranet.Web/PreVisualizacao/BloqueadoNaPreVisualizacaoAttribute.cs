namespace Secco.Intranet.Web.PreVisualizacao;

/// <summary>
/// Marca a action (ou o controller) que não pode rodar durante a pré-visualização, mesmo sendo
/// <c>GET</c>: o <see cref="SomenteLeituraNaPreVisualizacaoFilter"/> a recusa. Serve para o que entrega
/// arquivo e, por isso, deixaria o <c>intranet-admin</c> baixar o que o alvo poderia ver.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class BloqueadoNaPreVisualizacaoAttribute : Attribute;
