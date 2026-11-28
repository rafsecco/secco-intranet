namespace Secco.Intranet.Domain.Processos;

/// <summary>Situação de uma etapa de um caso.</summary>
public enum EstadoDaEtapa
{
	/// <summary>Espera as dependências terminarem.</summary>
	Aguardando = 0,

	/// <summary>Liberada para o setor responsável executar.</summary>
	Aberta = 1,

	/// <summary>Concluída pelo setor responsável.</summary>
	Concluida = 2,

	/// <summary>Encerrada por cancelamento do caso.</summary>
	Cancelada = 3
}
