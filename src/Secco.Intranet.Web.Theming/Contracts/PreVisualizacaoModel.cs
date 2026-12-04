namespace Secco.Intranet.Web.Theming.Contracts;

/// <summary>
/// Faixa que avisa que a intranet está sendo vista pelos perfis de outra conta ("acessar como").
/// O core decide o que a faixa diz; o tema decide como ela parece (ADR-0004).
/// </summary>
/// <param name="RotuloDoAlvo">Nome da conta cujos perfis estão sendo vistos.</param>
/// <param name="Perfis">Perfis da conta-alvo.</param>
/// <param name="AvisoDaConta">Aviso sobre a conta-alvo (por exemplo, desativada), quando houver.</param>
/// <param name="ExpiraAs">Hora em que a pré-visualização vence, já formatada (<c>HH:mm</c>) no fuso da instalação.</param>
/// <param name="AcaoDeSaida">Endereço que recebe o <c>POST</c> (com token antifalsificação) que encerra o modo.</param>
public sealed record PreVisualizacaoModel(
	string RotuloDoAlvo,
	IReadOnlyList<string> Perfis,
	string? AvisoDaConta,
	string ExpiraAs,
	string AcaoDeSaida);
