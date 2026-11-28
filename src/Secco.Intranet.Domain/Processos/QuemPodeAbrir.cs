namespace Secco.Intranet.Domain.Processos;

/// <summary>Quem pode abrir uma instância de um modelo de processo.</summary>
public enum QuemPodeAbrir
{
	/// <summary>Somente quem pertence ao setor dono do modelo.</summary>
	SetorDono = 0,

	/// <summary>Qualquer pessoa autenticada.</summary>
	QualquerPessoa = 1
}
