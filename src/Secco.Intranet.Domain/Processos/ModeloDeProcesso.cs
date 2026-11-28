using Secco.SharedKernel.Entities;
using Secco.SharedKernel.Exceptions;

namespace Secco.Intranet.Domain.Processos;

/// <summary>
/// Modelo de processo de um setor: uma sequência ordenada de etapas, cada uma com responsável,
/// prazo, checklist e dependências de etapas anteriores.
/// </summary>
public sealed class ModeloDeProcesso : BaseEntity
{
	/// <summary>Tamanho máximo do nome.</summary>
	public const int NomeMaximo = 120;

	/// <summary>Tamanho máximo da descrição.</summary>
	public const int DescricaoMaxima = 1000;

	/// <summary>Quantidade máxima de etapas.</summary>
	public const int MaximoDeEtapas = 30;

	private readonly List<EtapaDoModelo> _etapas = [];

	private ModeloDeProcesso()
	{
		// Construtor de rehidratação do EF Core
		Nome = string.Empty;
	}

	/// <summary>Cria um modelo ativo, sem etapas.</summary>
	/// <param name="setorId">Setor dono do modelo.</param>
	/// <param name="nome">Nome do modelo. Obrigatório.</param>
	/// <param name="descricao">Descrição. Opcional.</param>
	/// <param name="quemPodeAbrir">Quem pode abrir instâncias.</param>
	/// <exception cref="DomainInvariantException">Nome vazio ou longo demais, ou descrição acima do limite.</exception>
	public ModeloDeProcesso(Guid setorId, string nome, string? descricao, QuemPodeAbrir quemPodeAbrir)
	{
		ValidarCadastro(nome, descricao);

		SetorId = setorId;
		Nome = nome.Trim();
		Descricao = descricao;
		QuemPodeAbrir = quemPodeAbrir;
		Ativo = true;
		CreatedAt = DateTimeOffset.UtcNow;
	}

	/// <summary>Setor dono do modelo.</summary>
	public Guid SetorId { get; private set; }

	/// <summary>Nome do modelo.</summary>
	public string Nome { get; private set; }

	/// <summary>Descrição do modelo.</summary>
	public string? Descricao { get; private set; }

	/// <summary>Quem pode abrir instâncias do modelo.</summary>
	public QuemPodeAbrir QuemPodeAbrir { get; private set; }

	/// <summary>Indica se o modelo aceita novas instâncias.</summary>
	public bool Ativo { get; private set; }

	/// <summary>Momento da criação.</summary>
	public DateTimeOffset CreatedAt { get; private set; }

	/// <summary>Etapas na ordem de execução (<see cref="EtapaDoModelo.Ordem"/> de 0 a n-1).</summary>
	public IReadOnlyList<EtapaDoModelo> Etapas => _etapas;

	/// <summary>Altera os dados cadastrais.</summary>
	/// <exception cref="DomainInvariantException">Mesmas regras do construtor.</exception>
	public void Editar(string nome, string? descricao, QuemPodeAbrir quemPodeAbrir)
	{
		ValidarCadastro(nome, descricao);

		Nome = nome.Trim();
		Descricao = descricao;
		QuemPodeAbrir = quemPodeAbrir;
	}

	/// <summary>Volta a aceitar novas instâncias.</summary>
	public void Ativar() => Ativo = true;

	/// <summary>Deixa de aceitar novas instâncias.</summary>
	public void Desativar() => Ativo = false;

	/// <summary>Adiciona uma etapa ao fim do modelo.</summary>
	/// <exception cref="DomainInvariantException">Dados inválidos ou limite de etapas atingido.</exception>
	public EtapaDoModelo AdicionarEtapa(DadosDaEtapa dados)
	{
		if (_etapas.Count >= MaximoDeEtapas)
		{
			throw new DomainInvariantException($"Um modelo aceita até {MaximoDeEtapas} etapas.");
		}

		var ordem = _etapas.Count;
		var (itens, dependencias) = Validar(dados, ordem, ordem > 0 ? _etapas[ordem - 1].Id : null);

		var etapa = new EtapaDoModelo(Id, ordem, dados.Nome.Trim(), dados.SetorResponsavelId, dados.PrazoEmDias,
			dados.Instrucoes, itens, dependencias);
		_etapas.Add(etapa);
		return etapa;
	}

	/// <summary>Altera os dados de uma etapa, mantendo a posição.</summary>
	/// <exception cref="DomainInvariantException">Etapa inexistente ou dados inválidos.</exception>
	public void EditarEtapa(Guid etapaId, DadosDaEtapa dados)
	{
		var etapa = Localizar(etapaId);
		var (itens, dependencias) = Validar(dados, etapa.Ordem, etapa.Ordem > 0 ? _etapas[etapa.Ordem - 1].Id : null);

		etapa.Aplicar(dados.Nome.Trim(), dados.SetorResponsavelId, dados.PrazoEmDias, dados.Instrucoes, itens, dependencias);
	}

	/// <summary>Move uma etapa para outra posição e renumera as demais.</summary>
	/// <param name="etapaId">Etapa a mover.</param>
	/// <param name="novaOrdem">Nova posição, de 0 a n-1.</param>
	/// <returns>Nomes das etapas que perderam alguma dependência, sem repetição e na ordem das etapas.</returns>
	/// <exception cref="DomainInvariantException">Etapa inexistente ou posição fora do intervalo.</exception>
	public IReadOnlyList<string> MoverEtapa(Guid etapaId, int novaOrdem)
	{
		var etapa = Localizar(etapaId);
		if (novaOrdem < 0 || novaOrdem >= _etapas.Count)
		{
			throw new DomainInvariantException("A nova posição da etapa está fora do intervalo do modelo.");
		}

		_etapas.Remove(etapa);
		_etapas.Insert(novaOrdem, etapa);
		return RenumerarERetirarDependenciasInvalidas();
	}

	/// <summary>Exclui uma etapa e renumera as demais.</summary>
	/// <returns>Nomes das etapas que perderam a dependência da excluída (ou outra inválida), na ordem das etapas.</returns>
	/// <exception cref="DomainInvariantException">Etapa inexistente.</exception>
	public IReadOnlyList<string> ExcluirEtapa(Guid etapaId)
	{
		var etapa = Localizar(etapaId);
		_etapas.Remove(etapa);
		return RenumerarERetirarDependenciasInvalidas();
	}

	private IReadOnlyList<string> RenumerarERetirarDependenciasInvalidas()
	{
		var afetadas = new List<string>();
		for (var i = 0; i < _etapas.Count; i++)
		{
			_etapas[i].Ordem = i;
		}

		for (var i = 0; i < _etapas.Count; i++)
		{
			var anteriores = _etapas.Take(i).Select(e => e.Id).ToHashSet();
			if (_etapas[i].RetirarDependencias(d => !anteriores.Contains(d)) && !afetadas.Contains(_etapas[i].Nome))
			{
				afetadas.Add(_etapas[i].Nome);
			}
		}

		return afetadas;
	}

	private EtapaDoModelo Localizar(Guid etapaId) =>
		_etapas.FirstOrDefault(e => e.Id == etapaId)
		?? throw new DomainInvariantException("A etapa não pertence a este modelo.");

	private (List<string> Itens, List<Guid> Dependencias) Validar(DadosDaEtapa dados, int ordem, Guid? etapaAnterior)
	{
		if (string.IsNullOrWhiteSpace(dados.Nome))
		{
			throw new DomainInvariantException("Uma etapa exige nome não vazio.");
		}

		if (dados.Nome.Trim().Length > EtapaDoModelo.NomeMaximo)
		{
			throw new DomainInvariantException($"O nome da etapa aceita até {EtapaDoModelo.NomeMaximo} caracteres.");
		}

		if (dados.PrazoEmDias is < EtapaDoModelo.PrazoMinimo or > EtapaDoModelo.PrazoMaximo)
		{
			throw new DomainInvariantException(
				$"O prazo da etapa deve ficar entre {EtapaDoModelo.PrazoMinimo} e {EtapaDoModelo.PrazoMaximo} dias.");
		}

		if (dados.Instrucoes is { Length: > EtapaDoModelo.InstrucoesMaxima })
		{
			throw new DomainInvariantException($"As instruções da etapa aceitam até {EtapaDoModelo.InstrucoesMaxima} caracteres.");
		}

		if (dados.Itens.Count > EtapaDoModelo.MaximoDeItens)
		{
			throw new DomainInvariantException($"Uma etapa aceita até {EtapaDoModelo.MaximoDeItens} itens.");
		}

		var itens = new List<string>(dados.Itens.Count);
		foreach (var item in dados.Itens)
		{
			var texto = item?.Trim();
			if (string.IsNullOrEmpty(texto))
			{
				throw new DomainInvariantException("Os itens da etapa não podem ser vazios.");
			}

			if (texto.Length > EtapaDoModelo.ItemMaximo)
			{
				throw new DomainInvariantException($"Cada item da etapa aceita até {EtapaDoModelo.ItemMaximo} caracteres.");
			}

			itens.Add(texto);
		}

		List<Guid> dependencias;
		if (dados.Dependencias is null)
		{
			dependencias = etapaAnterior is { } anterior ? [anterior] : [];
		}
		else
		{
			var anteriores = _etapas.Take(ordem).Select(e => e.Id).ToHashSet();
			dependencias = [.. dados.Dependencias];
			if (dependencias.Distinct().Count() != dependencias.Count)
			{
				throw new DomainInvariantException("Uma etapa não pode repetir a mesma dependência.");
			}

			if (dependencias.Any(d => !anteriores.Contains(d)))
			{
				throw new DomainInvariantException("Uma etapa só pode depender de etapas anteriores do mesmo modelo.");
			}
		}

		return (itens, dependencias);
	}

	private static void ValidarCadastro(string nome, string? descricao)
	{
		if (string.IsNullOrWhiteSpace(nome))
		{
			throw new DomainInvariantException("Um modelo de processo exige nome não vazio.");
		}

		if (nome.Trim().Length > NomeMaximo)
		{
			throw new DomainInvariantException($"O nome do modelo aceita até {NomeMaximo} caracteres.");
		}

		if (descricao is { Length: > DescricaoMaxima })
		{
			throw new DomainInvariantException($"A descrição do modelo aceita até {DescricaoMaxima} caracteres.");
		}
	}
}
