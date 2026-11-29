using Secco.Intranet.Application.Votacoes;

namespace Secco.Intranet.Web.Models.Votacoes;

/// <summary>Modelo da tela de resultado de quem organiza.</summary>
/// <param name="Resultado">Resultado completo da votação.</param>
/// <param name="Voltar">Página de onde a pessoa veio (a aba Avisos do setor); nulo volta ao Mural.</param>
public sealed record ResultadoDaVotacaoViewModel(ResultadoDaVotacaoDto Resultado, string? Voltar = null)
{
	/// <summary>
	/// Classe da barra de uma opção: a largura em passos de 10% (<c>sc-votacao__barra--40</c>), sem
	/// <c>style</c> embutido — a CSP não deixa. O percentual é de quem votou na opção sobre quem participou.
	/// </summary>
	/// <param name="votos">Votos da opção.</param>
	public string ClasseDaBarra(int votos)
	{
		var participantes = Resultado.Participantes;
		var percentual = participantes <= 0 ? 0 : Math.Clamp(votos * 100.0 / participantes, 0, 100);
		var passo = (int)(Math.Round(percentual / 10, MidpointRounding.AwayFromZero) * 10);

		return $"sc-votacao__barra--{passo}";
	}
}
