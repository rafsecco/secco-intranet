namespace Secco.Intranet.Domain.Processos;

/// <summary>Situação de um caso de processo.</summary>
public enum EstadoDoCaso
{
	/// <summary>Há etapas por executar.</summary>
	EmAndamento = 0,

	/// <summary>Todas as etapas foram concluídas.</summary>
	Concluido = 1,

	/// <summary>Encerrado antes do fim, com motivo.</summary>
	Cancelado = 2
}
