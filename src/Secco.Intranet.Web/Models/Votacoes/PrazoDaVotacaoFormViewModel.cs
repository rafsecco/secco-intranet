namespace Secco.Intranet.Web.Models.Votacoes;

/// <summary>Formulário de mudança de prazo da votação.</summary>
public sealed class PrazoDaVotacaoFormViewModel
{
	/// <summary>Novo prazo, no formato de data e hora da instalação; vazio tira o prazo.</summary>
	public DateTime? EncerraEm { get; set; }
}
