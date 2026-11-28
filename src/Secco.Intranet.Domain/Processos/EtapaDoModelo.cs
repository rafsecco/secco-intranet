using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Processos;

/// <summary>
/// Dados editáveis de uma etapa de modelo. <paramref name="Dependencias"/> nulo significa o padrão
/// (depender da etapa anterior, ou de nenhuma se for a primeira); lista vazia significa nenhuma dependência.
/// </summary>
public sealed record DadosDaEtapa(
	string Nome,
	Guid SetorResponsavelId,
	int PrazoEmDias,
	string? Instrucoes,
	IReadOnlyList<string> Itens,
	IReadOnlyList<Guid>? Dependencias);

/// <summary>
/// Etapa de um modelo de processo. Só o <see cref="ModeloDeProcesso"/> altera suas etapas.
/// </summary>
public sealed class EtapaDoModelo : BaseEntity
{
	/// <summary>Tamanho máximo do nome.</summary>
	public const int NomeMaximo = 120;

	/// <summary>Tamanho máximo das instruções.</summary>
	public const int InstrucoesMaxima = 4000;

	/// <summary>Quantidade máxima de itens do checklist.</summary>
	public const int MaximoDeItens = 20;

	/// <summary>Tamanho máximo de um item do checklist.</summary>
	public const int ItemMaximo = 200;

	/// <summary>Menor prazo, em dias.</summary>
	public const int PrazoMinimo = 1;

	/// <summary>Maior prazo, em dias.</summary>
	public const int PrazoMaximo = 365;

	private List<string> _itens = [];
	private List<Guid> _dependencias = [];

	private EtapaDoModelo()
	{
		// Construtor de rehidratação do EF Core
		Nome = string.Empty;
	}

	internal EtapaDoModelo(Guid modeloId, int ordem, string nome, Guid setorResponsavelId, int prazoEmDias,
		string? instrucoes, IEnumerable<string> itens, IEnumerable<Guid> dependencias)
	{
		ModeloId = modeloId;
		Ordem = ordem;
		Nome = nome;
		SetorResponsavelId = setorResponsavelId;
		PrazoEmDias = prazoEmDias;
		Instrucoes = instrucoes;
		_itens = [.. itens];
		_dependencias = [.. dependencias];
		CreatedAt = DateTimeOffset.UtcNow;
	}

	/// <summary>Modelo ao qual a etapa pertence.</summary>
	public Guid ModeloId { get; private set; }

	/// <summary>Posição da etapa no modelo, de 0 a n-1.</summary>
	public int Ordem { get; internal set; }

	/// <summary>Nome da etapa.</summary>
	public string Nome { get; private set; }

	/// <summary>Setor responsável por executar a etapa.</summary>
	public Guid SetorResponsavelId { get; private set; }

	/// <summary>Prazo em dias para concluir a etapa.</summary>
	public int PrazoEmDias { get; private set; }

	/// <summary>Instruções de execução. Opcional.</summary>
	public string? Instrucoes { get; private set; }

	/// <summary>Itens do checklist da etapa.</summary>
	public IReadOnlyList<string> Itens => _itens;

	/// <summary>Ids de etapas do mesmo modelo, anteriores a esta, que precisam terminar antes.</summary>
	public IReadOnlyList<Guid> Dependencias => _dependencias;

	/// <summary>Momento da criação.</summary>
	public DateTimeOffset CreatedAt { get; private set; }

	internal void Aplicar(string nome, Guid setorResponsavelId, int prazoEmDias, string? instrucoes,
		IEnumerable<string> itens, IEnumerable<Guid> dependencias)
	{
		Nome = nome;
		SetorResponsavelId = setorResponsavelId;
		PrazoEmDias = prazoEmDias;
		Instrucoes = instrucoes;
		_itens = [.. itens];
		_dependencias = [.. dependencias];
	}

	internal bool RetirarDependencias(Func<Guid, bool> deveRetirar) => _dependencias.RemoveAll(d => deveRetirar(d)) > 0;
}
