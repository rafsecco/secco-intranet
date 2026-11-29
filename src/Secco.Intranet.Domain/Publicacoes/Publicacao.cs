using Secco.SharedKernel.Entities;
using Secco.SharedKernel.Exceptions;

namespace Secco.Intranet.Domain.Publicacoes;

/// <summary>
/// Publicação do mural, pertencente ao setor que a publicou. O estado — agendada, no ar,
/// expirada — não é guardado: sai da comparação de <see cref="PublicadoEm"/> e
/// <see cref="ExpiraEm"/> com o relógio. É o que dispensa job de transição e impede que
/// exista estado divergindo da realidade.
/// </summary>
public sealed class Publicacao : BaseEntity
{
	/// <summary>Limite de caracteres da descrição da imagem.</summary>
	public const int LimiteDaDescricaoDaImagem = 300;

	/// <summary>Máximo de setores no público de uma publicação com visibilidade por setores escolhidos.</summary>
	public const int MaximoDeSetoresDoPublico = 50;

	private readonly List<SetorDoPublico> _setoresDoPublico = [];

	private Publicacao()
	{
		// Construtor de rehidratação do EF Core
		Titulo = string.Empty;
		Corpo = string.Empty;
		CriadoPor = string.Empty;
	}

	/// <summary>Cria uma publicação.</summary>
	/// <param name="setorId">Setor dono. Obrigatório.</param>
	/// <param name="titulo">Título de exibição. Obrigatório.</param>
	/// <param name="corpo">Corpo em Markdown cru. Opcional: vazio ou nulo vira texto vazio.</param>
	/// <param name="tipo">Natureza da publicação.</param>
	/// <param name="visibilidade">Quem enxerga.</param>
	/// <param name="prioridade">Urgência.</param>
	/// <param name="publicadoEm">Momento em que entra no ar; futuro significa agendada.</param>
	/// <param name="expiraEm">Momento em que sai do ar; nulo não expira.</param>
	/// <param name="criadoPor">Identificação de quem publicou.</param>
	/// <param name="setoresDoPublico">Setores do público; obrigatório (1 a 50) só com <see cref="Visibilidade.SetoresEscolhidos"/>.</param>
	/// <exception cref="DomainInvariantException">
	/// Se algum obrigatório faltar ou a expiração não for posterior à entrada no ar.
	/// </exception>
	public Publicacao(
		Guid setorId,
		string titulo,
		string? corpo,
		TipoPublicacao tipo,
		Visibilidade visibilidade,
		PrioridadePublicacao prioridade,
		DateTimeOffset publicadoEm,
		DateTimeOffset? expiraEm,
		string criadoPor,
		IReadOnlyCollection<Guid>? setoresDoPublico = null)
	{
		if (setorId == Guid.Empty)
		{
			throw new DomainInvariantException("Uma publicação exige um setor dono.");
		}

		Validar(titulo, publicadoEm, expiraEm);
		var setores = ValidarSetoresDoPublico(visibilidade, setoresDoPublico);

		SetorId = setorId;
		Titulo = titulo.Trim();
		Corpo = corpo?.Trim() ?? string.Empty;
		Tipo = tipo;
		Visibilidade = visibilidade;
		Prioridade = prioridade;
		PublicadoEm = publicadoEm;
		ExpiraEm = expiraEm;
		CriadoPor = criadoPor;
		Ativo = true;
		CreatedAt = DateTimeOffset.UtcNow;
		SubstituirSetoresDoPublico(setores);
	}

	/// <summary>Setor dono (coluna <c>id_fk_setor</c>).</summary>
	public Guid SetorId { get; private set; }

	/// <summary>Título de exibição (coluna <c>ds_titulo</c>).</summary>
	public string Titulo { get; private set; }

	/// <summary>Corpo em Markdown cru — HTML nunca é persistido (coluna <c>ds_corpo</c>).</summary>
	public string Corpo { get; private set; }

	/// <summary>Natureza da publicação (coluna <c>ie_tipo</c>).</summary>
	public TipoPublicacao Tipo { get; private set; }

	/// <summary>Quem enxerga (coluna <c>ie_visibilidade</c>).</summary>
	public Visibilidade Visibilidade { get; private set; }

	/// <summary>
	/// Setores que enxergam a publicação; só preenchido com <see cref="Visibilidade.SetoresEscolhidos"/>.
	/// </summary>
	public IReadOnlyList<SetorDoPublico> SetoresDoPublico => _setoresDoPublico;

	/// <summary>Urgência (coluna <c>ie_prioridade</c>).</summary>
	public PrioridadePublicacao Prioridade { get; private set; }

	/// <summary>Momento de entrada no ar (coluna <c>dt_publicado_em</c>).</summary>
	public DateTimeOffset PublicadoEm { get; private set; }

	/// <summary>Momento de saída do ar; nulo não expira (coluna <c>dt_expira_em</c>).</summary>
	public DateTimeOffset? ExpiraEm { get; private set; }

	/// <summary>Publicação não arquivada (coluna <c>fl_ativo</c>).</summary>
	public bool Ativo { get; private set; }

	/// <summary>Quem publicou (coluna <c>ds_criado_por</c>).</summary>
	public string CriadoPor { get; private set; }

	/// <summary>Caminho relativo da imagem no armazenamento; nulo sem imagem (coluna <c>ds_imagem_caminho_relativo</c>).</summary>
	public string? ImagemCaminhoRelativo { get; private set; }

	/// <summary>Chave de cifragem da imagem, embrulhada; nula sem imagem (coluna <c>ds_imagem_chave_embrulhada</c>).</summary>
	public string? ImagemChaveEmbrulhada { get; private set; }

	/// <summary>Descrição da imagem para leitor de tela; nula quando não informada (coluna <c>ds_imagem_descricao</c>).</summary>
	public string? ImagemDescricao { get; private set; }

	/// <summary>Se a publicação tem imagem.</summary>
	public bool TemImagem => ImagemCaminhoRelativo is not null;

	/// <summary>Momento da criação do registro (coluna <c>dt_created_at</c>).</summary>
	public DateTimeOffset CreatedAt { get; private set; }

	/// <summary>Momento da última edição (coluna <c>dt_atualizado_em</c>).</summary>
	public DateTimeOffset? AtualizadoEm { get; private set; }

	/// <summary>
	/// Responde se a publicação está no ar no instante informado. A mesma regra é traduzida
	/// para SQL na consulta do mural — as duas precisam concordar.
	/// </summary>
	/// <param name="agora">Instante de referência.</param>
	public bool EstaNoAr(DateTimeOffset agora) =>
		Ativo && PublicadoEm <= agora && (ExpiraEm is null || ExpiraEm > agora);

	/// <summary>Altera o conteúdo e o agendamento, revalidando as invariantes.</summary>
	/// <param name="titulo">Novo título.</param>
	/// <param name="corpo">Novo corpo em Markdown.</param>
	/// <param name="tipo">Nova natureza.</param>
	/// <param name="visibilidade">Nova visibilidade.</param>
	/// <param name="prioridade">Nova urgência.</param>
	/// <param name="publicadoEm">Nova entrada no ar.</param>
	/// <param name="expiraEm">Nova expiração.</param>
	/// <param name="setoresDoPublico">Novo público; só com <see cref="Visibilidade.SetoresEscolhidos"/>.</param>
	/// <exception cref="DomainInvariantException">Nas mesmas condições do construtor.</exception>
	public void Editar(
		string titulo,
		string? corpo,
		TipoPublicacao tipo,
		Visibilidade visibilidade,
		PrioridadePublicacao prioridade,
		DateTimeOffset publicadoEm,
		DateTimeOffset? expiraEm,
		IReadOnlyCollection<Guid>? setoresDoPublico = null)
	{
		Validar(titulo, publicadoEm, expiraEm);
		var setores = ValidarSetoresDoPublico(visibilidade, setoresDoPublico);

		Titulo = titulo.Trim();
		Corpo = corpo?.Trim() ?? string.Empty;
		Tipo = tipo;
		Visibilidade = visibilidade;
		Prioridade = prioridade;
		PublicadoEm = publicadoEm;
		ExpiraEm = expiraEm;
		AtualizadoEm = DateTimeOffset.UtcNow;
		SubstituirSetoresDoPublico(setores);
	}

	/// <summary>
	/// Define (ou substitui) a imagem. Devolve o caminho da imagem anterior, ou nulo se não havia,
	/// para o chamador removê-la do armazenamento.
	/// </summary>
	/// <param name="caminhoRelativo">Caminho relativo no armazenamento.</param>
	/// <param name="chaveEmbrulhada">Chave de cifragem embrulhada.</param>
	/// <param name="descricao">Descrição para leitor de tela; em branco vira nula.</param>
	/// <exception cref="ArgumentException">Caminho ou chave vazios.</exception>
	/// <exception cref="DomainInvariantException">Descrição acima de <see cref="LimiteDaDescricaoDaImagem"/>.</exception>
	public string? DefinirImagem(string caminhoRelativo, string chaveEmbrulhada, string? descricao)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(caminhoRelativo);
		ArgumentException.ThrowIfNullOrWhiteSpace(chaveEmbrulhada);

		var normalizada = NormalizarDescricao(descricao);
		var anterior = ImagemCaminhoRelativo;

		ImagemCaminhoRelativo = caminhoRelativo;
		ImagemChaveEmbrulhada = chaveEmbrulhada;
		ImagemDescricao = normalizada;
		AtualizadoEm = DateTimeOffset.UtcNow;

		return anterior;
	}

	/// <summary>Remove a imagem e a descrição. Devolve o caminho anterior, ou nulo se não havia imagem.</summary>
	public string? RemoverImagem()
	{
		var anterior = ImagemCaminhoRelativo;

		if (anterior is null)
		{
			return null;
		}

		ImagemCaminhoRelativo = null;
		ImagemChaveEmbrulhada = null;
		ImagemDescricao = null;
		AtualizadoEm = DateTimeOffset.UtcNow;

		return anterior;
	}

	/// <summary>Altera só a descrição da imagem.</summary>
	/// <param name="descricao">Nova descrição; em branco vira nula.</param>
	/// <exception cref="DomainInvariantException">Sem imagem, ou descrição acima do limite.</exception>
	public void DescreverImagem(string? descricao)
	{
		if (!TemImagem)
		{
			throw new DomainInvariantException("Não há imagem para descrever.");
		}

		ImagemDescricao = NormalizarDescricao(descricao);
		AtualizadoEm = DateTimeOffset.UtcNow;
	}

	/// <summary>Tira a publicação de circulação, preservando o registro.</summary>
	public void Arquivar() => Ativo = false;

	private static string? NormalizarDescricao(string? descricao)
	{
		if (string.IsNullOrWhiteSpace(descricao))
		{
			return null;
		}

		var aparada = descricao.Trim();

		return aparada.Length > LimiteDaDescricaoDaImagem
			? throw new DomainInvariantException(
				$"A descrição da imagem excede o limite de {LimiteDaDescricaoDaImagem} caracteres.")
			: aparada;
	}

	private static List<Guid> ValidarSetoresDoPublico(Visibilidade visibilidade, IReadOnlyCollection<Guid>? setores)
	{
		var lista = setores?.ToList() ?? [];

		if (visibilidade != Visibilidade.SetoresEscolhidos)
		{
			return lista.Count == 0
				? lista
				: throw new DomainInvariantException("Só uma publicação com setores escolhidos tem público por setor.");
		}

		if (lista.Count == 0)
		{
			throw new DomainInvariantException("Escolha pelo menos um setor para o público.");
		}

		if (lista.Count > MaximoDeSetoresDoPublico)
		{
			throw new DomainInvariantException(
				$"O público admite no máximo {MaximoDeSetoresDoPublico} setores.");
		}

		if (lista.Contains(Guid.Empty) || lista.Distinct().Count() != lista.Count)
		{
			throw new DomainInvariantException("O público tem setor inválido ou repetido.");
		}

		return lista;
	}

	private void SubstituirSetoresDoPublico(List<Guid> setores)
	{
		_setoresDoPublico.Clear();
		_setoresDoPublico.AddRange(setores.Select(setorId => new SetorDoPublico(Id, setorId)));
	}

	private static void Validar(string titulo, DateTimeOffset publicadoEm, DateTimeOffset? expiraEm)
	{
		if (string.IsNullOrWhiteSpace(titulo))
		{
			throw new DomainInvariantException("Uma publicação exige título não vazio.");
		}

		if (expiraEm is not null && expiraEm <= publicadoEm)
		{
			throw new DomainInvariantException("A expiração precisa ser posterior à entrada no ar.");
		}
	}
}
