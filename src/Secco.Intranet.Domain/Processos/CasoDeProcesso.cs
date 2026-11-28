using Secco.SharedKernel.Entities;
using Secco.SharedKernel.Exceptions;

namespace Secco.Intranet.Domain.Processos;

/// <summary>
/// Instância de um modelo de processo em execução. Copia as etapas do modelo na abertura, de modo que
/// alterações posteriores do modelo não afetam o caso.
/// </summary>
public sealed class CasoDeProcesso : BaseEntity
{
	/// <summary>Tamanho máximo do título.</summary>
	public const int TituloMaximo = 200;

	/// <summary>Tamanho máximo da descrição.</summary>
	public const int DescricaoMaxima = 4000;

	/// <summary>Tamanho máximo de um comentário (inclusive o da conclusão de etapa).</summary>
	public const int ComentarioMaximo = 4000;

	/// <summary>Tamanho máximo do motivo do cancelamento.</summary>
	public const int MotivoMaximo = 1000;

	private readonly List<EtapaDoCaso> _etapas = [];
	private readonly List<ComentarioDoCaso> _comentarios = [];
	private readonly List<AnexoDoCaso> _anexos = [];

	private CasoDeProcesso()
	{
		// Construtor de rehidratação do EF Core
		NomeDoModelo = string.Empty;
		Titulo = string.Empty;
		AbertoPor = null!;
	}

	/// <summary>
	/// Abre um caso copiando as etapas do modelo (com ids novos e dependências remapeadas) e liberando as que
	/// não dependem de nenhuma outra.
	/// </summary>
	/// <param name="modelo">Modelo de origem.</param>
	/// <param name="nomesDosSetores">Nome de cada setor responsável pelas etapas do modelo.</param>
	/// <param name="titulo">Título do caso. Obrigatório.</param>
	/// <param name="descricao">Descrição. Opcional.</param>
	/// <param name="quemAbriu">Quem abriu o caso.</param>
	/// <param name="agora">Momento da abertura.</param>
	/// <param name="calcularVencimento">Calcula o último dia do prazo a partir da abertura e do prazo em dias.</param>
	/// <exception cref="DomainInvariantException">Título ou descrição inválidos, modelo sem etapas ou setor sem nome.</exception>
	public static CasoDeProcesso Abrir(ModeloDeProcesso modelo, IReadOnlyDictionary<Guid, string> nomesDosSetores,
		string titulo, string? descricao, Autor quemAbriu, DateTimeOffset agora, Func<DateTimeOffset, int, DateOnly> calcularVencimento)
	{
		if (string.IsNullOrWhiteSpace(titulo))
		{
			throw new DomainInvariantException("Um caso exige título não vazio.");
		}

		if (titulo.Trim().Length > TituloMaximo)
		{
			throw new DomainInvariantException($"O título do caso aceita até {TituloMaximo} caracteres.");
		}

		if (descricao is { Length: > DescricaoMaxima })
		{
			throw new DomainInvariantException($"A descrição do caso aceita até {DescricaoMaxima} caracteres.");
		}

		if (modelo.Etapas.Count == 0)
		{
			throw new DomainInvariantException("Um modelo sem etapas não pode ser aberto.");
		}

		var caso = new CasoDeProcesso
		{
			ModeloId = modelo.Id,
			SetorDonoId = modelo.SetorId,
			NomeDoModelo = modelo.Nome,
			Titulo = titulo.Trim(),
			Descricao = descricao,
			AbertoPor = quemAbriu,
			AbertoEm = agora,
			Estado = EstadoDoCaso.EmAndamento
		};

		var copias = new Dictionary<Guid, EtapaDoCaso>();
		foreach (var origem in modelo.Etapas)
		{
			if (!nomesDosSetores.TryGetValue(origem.SetorResponsavelId, out var nomeDoSetor))
			{
				throw new DomainInvariantException($"O nome do setor responsável pela etapa \"{origem.Nome}\" não foi informado.");
			}

			var copia = new EtapaDoCaso(caso.Id, origem, nomeDoSetor);
			copias[origem.Id] = copia;
			caso._etapas.Add(copia);
		}

		foreach (var origem in modelo.Etapas)
		{
			copias[origem.Id].DefinirDependencias(origem.Dependencias.Select(d => copias[d].Id));
		}

		foreach (var etapa in caso._etapas.Where(e => e.Dependencias.Count == 0))
		{
			etapa.Abrir(agora, calcularVencimento);
		}

		return caso;
	}

	/// <summary>Modelo de origem (sem FK: o modelo pode mudar ou sumir sem afetar o caso).</summary>
	public Guid ModeloId { get; private set; }

	/// <summary>Setor dono do modelo na abertura.</summary>
	public Guid SetorDonoId { get; private set; }

	/// <summary>Nome do modelo na abertura.</summary>
	public string NomeDoModelo { get; private set; }

	/// <summary>Título do caso.</summary>
	public string Titulo { get; private set; }

	/// <summary>Descrição do caso.</summary>
	public string? Descricao { get; private set; }

	/// <summary>Quem abriu o caso.</summary>
	public Autor AbertoPor { get; private set; }

	/// <summary>Quando o caso foi aberto.</summary>
	public DateTimeOffset AbertoEm { get; private set; }

	/// <summary>Situação do caso.</summary>
	public EstadoDoCaso Estado { get; private set; }

	/// <summary>Quando o caso foi concluído ou cancelado.</summary>
	public DateTimeOffset? TerminadoEm { get; private set; }

	/// <summary>Motivo do cancelamento.</summary>
	public string? MotivoDoCancelamento { get; private set; }

	/// <summary>Soma 1 a cada mudança; serve de token de concorrência.</summary>
	public int Versao { get; private set; }

	/// <summary>Etapas do caso.</summary>
	public IReadOnlyList<EtapaDoCaso> Etapas => _etapas;

	/// <summary>Comentários do caso.</summary>
	public IReadOnlyList<ComentarioDoCaso> Comentarios => _comentarios;

	/// <summary>Anexos do caso.</summary>
	public IReadOnlyList<AnexoDoCaso> Anexos => _anexos;

	/// <summary>Marca ou desmarca um item do checklist de uma etapa aberta.</summary>
	/// <exception cref="DomainInvariantException">Caso encerrado, etapa inexistente ou não aberta, ou índice fora do intervalo.</exception>
	public void MarcarItem(Guid etapaId, int indiceDoItem, bool marcado, Autor quem, DateTimeOffset agora)
	{
		ExigirEmAndamento();
		var etapa = LocalizarAberta(etapaId);
		if (indiceDoItem < 0 || indiceDoItem >= etapa.Itens.Count)
		{
			throw new DomainInvariantException("O item informado não existe na etapa.");
		}

		etapa.Itens[indiceDoItem].Marcar(marcado, quem, agora);
		Versao++;
	}

	/// <summary>Conclui uma etapa aberta e libera as que dependiam dela.</summary>
	/// <returns>Etapas que abriram por causa desta conclusão (vazio quando nenhuma).</returns>
	/// <exception cref="DomainInvariantException">Caso encerrado, etapa não aberta, itens desmarcados ou comentário longo.</exception>
	public IReadOnlyList<EtapaDoCaso> ConcluirEtapa(Guid etapaId, string? comentario, Autor quem, DateTimeOffset agora,
		Func<DateTimeOffset, int, DateOnly> calcularVencimento)
	{
		ExigirEmAndamento();
		var etapa = LocalizarAberta(etapaId);
		if (etapa.Itens.Any(i => !i.Marcado))
		{
			throw new DomainInvariantException("Todos os itens da etapa precisam estar marcados para concluí-la.");
		}

		if (comentario is { Length: > ComentarioMaximo })
		{
			throw new DomainInvariantException($"O comentário da conclusão aceita até {ComentarioMaximo} caracteres.");
		}

		etapa.Concluir(string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim(), quem, agora);

		var concluidas = _etapas.Where(e => e.Estado == EstadoDaEtapa.Concluida).Select(e => e.Id).ToHashSet();
		var abriram = new List<EtapaDoCaso>();
		foreach (var candidata in _etapas.Where(e => e.Estado == EstadoDaEtapa.Aguardando))
		{
			if (candidata.Dependencias.All(concluidas.Contains))
			{
				candidata.Abrir(agora, calcularVencimento);
				abriram.Add(candidata);
			}
		}

		if (_etapas.All(e => e.Estado == EstadoDaEtapa.Concluida))
		{
			Estado = EstadoDoCaso.Concluido;
			TerminadoEm = agora;
		}

		Versao++;
		return abriram;
	}

	/// <summary>Cancela o caso e as etapas ainda não concluídas.</summary>
	/// <exception cref="DomainInvariantException">Caso encerrado ou motivo vazio/longo demais.</exception>
	public void Cancelar(string motivo, Autor quem, DateTimeOffset agora)
	{
		ExigirEmAndamento();
		if (string.IsNullOrWhiteSpace(motivo))
		{
			throw new DomainInvariantException("O cancelamento exige um motivo.");
		}

		if (motivo.Trim().Length > MotivoMaximo)
		{
			throw new DomainInvariantException($"O motivo do cancelamento aceita até {MotivoMaximo} caracteres.");
		}

		foreach (var etapa in _etapas.Where(e => e.Estado is EstadoDaEtapa.Aguardando or EstadoDaEtapa.Aberta))
		{
			etapa.Cancelar();
		}

		Estado = EstadoDoCaso.Cancelado;
		MotivoDoCancelamento = motivo.Trim();
		TerminadoEm = agora;
		Versao++;
	}

	/// <summary>Registra um comentário.</summary>
	/// <exception cref="DomainInvariantException">Caso encerrado ou texto vazio/longo demais.</exception>
	public void Comentar(string texto, Autor quem, DateTimeOffset agora)
	{
		ExigirEmAndamento();
		if (string.IsNullOrWhiteSpace(texto))
		{
			throw new DomainInvariantException("O comentário não pode ser vazio.");
		}

		if (texto.Trim().Length > ComentarioMaximo)
		{
			throw new DomainInvariantException($"O comentário aceita até {ComentarioMaximo} caracteres.");
		}

		_comentarios.Add(new ComentarioDoCaso(Id, quem, texto.Trim(), agora));
		Versao++;
	}

	/// <summary>Anexa um arquivo ao caso, ligado ou não a uma etapa.</summary>
	/// <exception cref="DomainInvariantException">Caso encerrado ou etapa informada não pertence ao caso.</exception>
	public void Anexar(AnexoDoCaso anexo)
	{
		ExigirEmAndamento();
		if (anexo.EtapaId is { } etapaId && _etapas.All(e => e.Id != etapaId))
		{
			throw new DomainInvariantException("A etapa do anexo não pertence a este caso.");
		}

		anexo.CasoId = Id;
		_anexos.Add(anexo);
		Versao++;
	}

	/// <summary>
	/// Registra que o aviso de atraso da etapa foi enviado. Repetir para etapa já registrada não muda nada
	/// (o worker pode tentar de novo).
	/// </summary>
	/// <exception cref="DomainInvariantException">Caso encerrado, etapa inexistente ou não aberta.</exception>
	public void RegistrarAvisoDeAtraso(Guid etapaId)
	{
		ExigirEmAndamento();
		var etapa = LocalizarAberta(etapaId);
		if (etapa.AvisoDeAtrasoEnviado)
		{
			return;
		}

		etapa.RegistrarAvisoDeAtraso();
		Versao++;
	}

	/// <summary>Setores com interesse no caso: o dono e os responsáveis pelas etapas, sem repetição.</summary>
	public IEnumerable<Guid> SetoresEnvolvidos() =>
		_etapas.Select(e => e.SetorResponsavelId).Prepend(SetorDonoId).Distinct();

	private void ExigirEmAndamento()
	{
		if (Estado != EstadoDoCaso.EmAndamento)
		{
			throw new DomainInvariantException("O caso já foi encerrado.");
		}
	}

	private EtapaDoCaso LocalizarAberta(Guid etapaId)
	{
		var etapa = _etapas.FirstOrDefault(e => e.Id == etapaId)
			?? throw new DomainInvariantException("A etapa não pertence a este caso.");
		if (etapa.Estado != EstadoDaEtapa.Aberta)
		{
			throw new DomainInvariantException("A etapa não está aberta.");
		}

		return etapa;
	}
}
