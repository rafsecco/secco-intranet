using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Processos;

/// <summary>Etapa de um caso de processo, copiada do modelo no momento da abertura.</summary>
public sealed class EtapaDoCaso : BaseEntity
{
	private readonly List<ItemDaEtapa> _itens = [];
	private readonly List<Guid> _dependencias = [];

	private EtapaDoCaso()
	{
		// Construtor de rehidratação do EF Core
		Nome = string.Empty;
		NomeDoSetor = string.Empty;
	}

	internal EtapaDoCaso(Guid casoId, EtapaDoModelo origem, string nomeDoSetor)
	{
		CasoId = casoId;
		Ordem = origem.Ordem;
		Nome = origem.Nome;
		SetorResponsavelId = origem.SetorResponsavelId;
		NomeDoSetor = nomeDoSetor;
		PrazoEmDias = origem.PrazoEmDias;
		Instrucoes = origem.Instrucoes;
		for (var i = 0; i < origem.Itens.Count; i++)
		{
			_itens.Add(new ItemDaEtapa(Id, i, origem.Itens[i]));
		}
	}

	/// <summary>Caso a que a etapa pertence.</summary>
	public Guid CasoId { get; internal set; }

	/// <summary>Posição da etapa no caso, de 0 a n-1.</summary>
	public int Ordem { get; private set; }

	/// <summary>Nome da etapa.</summary>
	public string Nome { get; private set; }

	/// <summary>Setor responsável.</summary>
	public Guid SetorResponsavelId { get; private set; }

	/// <summary>Nome do setor quando o caso foi aberto.</summary>
	public string NomeDoSetor { get; private set; }

	/// <summary>Prazo em dias a partir da abertura da etapa.</summary>
	public int PrazoEmDias { get; private set; }

	/// <summary>Instruções de execução.</summary>
	public string? Instrucoes { get; private set; }

	/// <summary>Ids de etapas deste caso que precisam terminar antes.</summary>
	public IReadOnlyList<Guid> Dependencias => _dependencias;

	/// <summary>Situação da etapa.</summary>
	public EstadoDaEtapa Estado { get; private set; }

	/// <summary>Quando a etapa foi liberada.</summary>
	public DateTimeOffset? AbertaEm { get; private set; }

	/// <summary>Último dia do prazo, calculado na abertura.</summary>
	public DateOnly? VenceEm { get; private set; }

	/// <summary>Quem concluiu.</summary>
	public Autor? ConcluidaPor { get; private set; }

	/// <summary>Quando foi concluída.</summary>
	public DateTimeOffset? ConcluidaEm { get; private set; }

	/// <summary>Comentário feito ao concluir.</summary>
	public string? ComentarioDaConclusao { get; private set; }

	/// <summary>Indica se o aviso de atraso já foi enviado.</summary>
	public bool AvisoDeAtrasoEnviado { get; private set; }

	/// <summary>Itens do checklist.</summary>
	public IReadOnlyList<ItemDaEtapa> Itens => _itens;

	/// <summary>Indica se a etapa está aberta e passou do dia do vencimento.</summary>
	public bool Atrasada(DateOnly hoje) => Estado == EstadoDaEtapa.Aberta && VenceEm is { } vence && hoje > vence;

	internal void DefinirDependencias(IEnumerable<Guid> dependencias)
	{
		_dependencias.Clear();
		_dependencias.AddRange(dependencias);
	}

	internal void Abrir(DateTimeOffset agora, Func<DateTimeOffset, int, DateOnly> calcularVencimento)
	{
		Estado = EstadoDaEtapa.Aberta;
		AbertaEm = agora;
		VenceEm = calcularVencimento(agora, PrazoEmDias);
	}

	internal void Concluir(string? comentario, Autor quem, DateTimeOffset agora)
	{
		Estado = EstadoDaEtapa.Concluida;
		ConcluidaPor = quem;
		ConcluidaEm = agora;
		ComentarioDaConclusao = comentario;
	}

	internal void RegistrarAvisoDeAtraso() => AvisoDeAtrasoEnviado = true;

	internal void Cancelar() => Estado = EstadoDaEtapa.Cancelada;
}
