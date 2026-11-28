using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>Persistência dos casos de processo e consultas das pendências por setor.</summary>
public interface ICasoDeProcessoRepository
{
	/// <summary>
	/// Abre uma transação, trava a linha do caso, roda <paramref name="acao"/> e confirma.
	/// Reverte tudo se a ação lançar. Serializa as gravações concorrentes no mesmo caso.
	/// </summary>
	Task<T> ComCasoTravadoAsync<T>(Guid casoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default);

	/// <summary>Adiciona e grava um caso novo.</summary>
	Task AddAsync(CasoDeProcesso caso, CancellationToken ct = default);

	/// <summary>Obtém o caso completo (etapas, itens, comentários e anexos), rastreado para edição.</summary>
	Task<CasoDeProcesso?> GetAsync(Guid id, CancellationToken ct = default);

	/// <summary>Etapas abertas de casos em andamento cujo setor responsável está em <paramref name="setores"/>, pelo vencimento.</summary>
	Task<IReadOnlyList<EtapaPendente>> ListarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default);

	/// <summary>Quantidade de etapas abertas de casos em andamento nos setores informados.</summary>
	Task<int> ContarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default);

	/// <summary>
	/// Casos abertos pela pessoa: os em andamento e os concluídos ou cancelados há no máximo 30 dias
	/// em relação a <paramref name="agora"/>, do mais recente para o mais antigo.
	/// </summary>
	Task<IReadOnlyList<CasoDeProcesso>> ListarAbertosPorAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct = default);

	/// <summary>Casos em andamento com etapa aberta vencida e ainda sem aviso de atraso, rastreados.</summary>
	Task<IReadOnlyList<CasoDeProcesso>> ListarComEtapaVencidaSemAvisoAsync(DateOnly hoje, int limite, CancellationToken ct = default);

	/// <summary>Grava uma alteração sem lançar em conflito de concorrência: devolve <c>false</c> se o caso mudou ou sumiu.</summary>
	Task<bool> TentarGravarAsync(CasoDeProcesso caso, CancellationToken ct = default);

	/// <summary>Descarta o caso rastreado e o lê de novo do banco; <c>null</c> se foi apagado.</summary>
	Task<CasoDeProcesso?> RecarregarAsync(Guid id, CancellationToken ct = default);

	/// <summary>Grava as alterações pendentes.</summary>
	Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Uma etapa aberta à espera de ação, com o contexto do caso para a lista de pendências.</summary>
public sealed record EtapaPendente(
	Guid CasoId,
	string TituloDoCaso,
	Guid EtapaId,
	string NomeDaEtapa,
	Guid SetorId,
	string NomeDoSetor,
	DateOnly VenceEm);
