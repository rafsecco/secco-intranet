using System.ComponentModel.DataAnnotations;

namespace Secco.Intranet.Web.Models;

/// <summary>
/// Dados do formulário de edição de setor (ADR-0002 regra 2: a view nunca recebe entidade de
/// domínio). O slug aparece na tela mas não é editável — é a base das Roles do SecureGate
/// (ADR-0001), e trocá-lo romperia o vínculo de todos os usuários do setor.
/// </summary>
public sealed class SetorEditViewModel
{
	/// <summary>Identificador do setor.</summary>
	public Guid Id { get; set; }

	/// <summary>Slug, exibido apenas para conferência.</summary>
	public string? Slug { get; set; }

	/// <summary>Se o setor é fixo do sistema — nesse caso não pode ser desativado.</summary>
	public bool Fixo { get; set; }

	/// <summary>Nome de exibição do setor.</summary>
	[Required(ErrorMessage = "O nome é obrigatório.")]
	[StringLength(256)]
	public string? Nome { get; set; }

	/// <summary>
	/// Classe do Bootstrap Icons exibida no menu, como <c>bi-cash-coin</c>. Em branco usa o
	/// ícone padrão.
	/// </summary>
	[StringLength(128)]
	public string? Icone { get; set; }

	/// <summary>Situação do setor.</summary>
	public bool Ativo { get; set; } = true;

	/// <summary>Recurso Avisos ligado (item ativo na árvore do setor).</summary>
	public bool HabilitarAvisos { get; set; }

	/// <summary>Recurso Documentos ligado.</summary>
	public bool HabilitarDocumentos { get; set; }

	/// <summary>Recurso Links ligado.</summary>
	public bool HabilitarLinks { get; set; }

	/// <summary>Recurso Processos ligado.</summary>
	public bool HabilitarProcessos { get; set; }

	/// <summary>Recurso Vencimentos ligado.</summary>
	public bool HabilitarVencimentos { get; set; }

	/// <summary>Os recursos marcados no formulário.</summary>
	public IReadOnlySet<Secco.Intranet.Domain.Menu.TipoDeItemMenu> RecursosLigados()
	{
		var ligados = new HashSet<Secco.Intranet.Domain.Menu.TipoDeItemMenu>();

		if (HabilitarAvisos) { ligados.Add(Secco.Intranet.Domain.Menu.TipoDeItemMenu.Avisos); }
		if (HabilitarDocumentos) { ligados.Add(Secco.Intranet.Domain.Menu.TipoDeItemMenu.Documentos); }
		if (HabilitarLinks) { ligados.Add(Secco.Intranet.Domain.Menu.TipoDeItemMenu.Links); }
		if (HabilitarProcessos) { ligados.Add(Secco.Intranet.Domain.Menu.TipoDeItemMenu.Processos); }
		if (HabilitarVencimentos) { ligados.Add(Secco.Intranet.Domain.Menu.TipoDeItemMenu.Vencimentos); }

		return ligados;
	}
}
