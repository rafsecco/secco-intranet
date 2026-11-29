using Secco.SharedKernel.Entities;
using Secco.SharedKernel.Exceptions;

namespace Secco.Intranet.Domain.Votacoes;

/// <summary>Resultado de um voto: o que a aplicação precisa gravar além da própria votação.</summary>
/// <param name="ParticipacaoNova">Participação criada no primeiro voto; nula na troca.</param>
/// <param name="VotoNovo">Voto nominal novo; sempre nulo em votação secreta.</param>
/// <param name="VotoRemovido">Voto nominal anterior substituído na troca; nulo no primeiro voto.</param>
public sealed record ResultadoDoVoto(ParticipacaoNaVotacao? ParticipacaoNova, VotoAberto? VotoNovo, VotoAberto? VotoRemovido);

/// <summary>
/// Votação ligada a uma publicação: opções com contador, prazo opcional e, quando secreta, apenas a
/// participação de quem votou (nunca a escolha). A votação encerra por prazo vencido ou por ordem manual.
/// </summary>
public sealed class Votacao : BaseEntity
{
	/// <summary>Mínimo de opções.</summary>
	public const int MinimoDeOpcoes = 2;

	/// <summary>Máximo de opções.</summary>
	public const int MaximoDeOpcoes = 10;

	/// <summary>Tamanho máximo do texto de uma opção.</summary>
	public const int OpcaoMaxima = 200;

	private readonly List<OpcaoDaVotacao> _opcoes = [];

	private Votacao()
	{
		// Construtor de rehidratação do EF Core
	}

	/// <summary>Cria a votação na versão 1.</summary>
	/// <param name="publicacaoId">Publicação a que a votação pertence.</param>
	/// <param name="opcoes">Textos das opções, de 2 a 10, sem repetir (ignorando maiúsculas).</param>
	/// <param name="secreta">Se a escolha de cada pessoa é guardada em segredo.</param>
	/// <param name="multiplaEscolha">Se cada pessoa pode escolher mais de uma opção.</param>
	/// <param name="encerraEm">Prazo; nulo não encerra sozinha. Precisa estar no futuro.</param>
	/// <param name="agora">Instante de referência.</param>
	/// <exception cref="DomainInvariantException">Opções ou prazo inválidos.</exception>
	public Votacao(
		Guid publicacaoId,
		IReadOnlyList<string> opcoes,
		bool secreta,
		bool multiplaEscolha,
		DateTimeOffset? encerraEm,
		DateTimeOffset agora)
	{
		var textos = NormalizarOpcoes(opcoes);
		ExigirPrazoFuturo(encerraEm, agora);

		PublicacaoId = publicacaoId;
		Secreta = secreta;
		MultiplaEscolha = multiplaEscolha;
		EncerraEm = encerraEm;
		Versao = 1;
		MontarOpcoes(textos);
	}

	/// <summary>Publicação dona (coluna <c>id_fk_publicacao</c>).</summary>
	public Guid PublicacaoId { get; private set; }

	/// <summary>Se a escolha é secreta (coluna <c>fl_secreta</c>).</summary>
	public bool Secreta { get; private set; }

	/// <summary>Se aceita mais de uma opção por pessoa (coluna <c>fl_multipla_escolha</c>).</summary>
	public bool MultiplaEscolha { get; private set; }

	/// <summary>Prazo; nulo não encerra sozinha (coluna <c>dt_encerra_em</c>).</summary>
	public DateTimeOffset? EncerraEm { get; private set; }

	/// <summary>Momento do encerramento manual (coluna <c>dt_encerrada_em</c>).</summary>
	public DateTimeOffset? EncerradaEm { get; private set; }

	/// <summary>Quantas pessoas votaram (coluna <c>nr_participantes</c>).</summary>
	public int Participantes { get; private set; }

	/// <summary>Versão para concorrência otimista; sobe a cada mudança (coluna <c>nr_versao</c>).</summary>
	public int Versao { get; private set; }

	/// <summary>Opções, em ordem de exibição.</summary>
	public IReadOnlyList<OpcaoDaVotacao> Opcoes => _opcoes;

	/// <summary>Se alguém já votou.</summary>
	public bool TemVotos => Participantes > 0;

	/// <summary>Responde se a votação está encerrada no instante informado.</summary>
	/// <param name="agora">Instante de referência.</param>
	public bool Encerrada(DateTimeOffset agora) =>
		EncerradaEm is not null || (EncerraEm is not null && EncerraEm <= agora);

	/// <summary>Troca as opções e o modo de escolha. Só enquanto ninguém votou.</summary>
	/// <param name="opcoes">Novos textos das opções.</param>
	/// <param name="multiplaEscolha">Se aceita mais de uma opção por pessoa.</param>
	/// <exception cref="DomainInvariantException">Há votos, ou as opções são inválidas.</exception>
	public void TrocarOpcoes(IReadOnlyList<string> opcoes, bool multiplaEscolha)
	{
		if (TemVotos)
		{
			throw new DomainInvariantException("Não é possível alterar as opções depois do primeiro voto.");
		}

		var textos = NormalizarOpcoes(opcoes);

		_opcoes.Clear();
		MontarOpcoes(textos);
		MultiplaEscolha = multiplaEscolha;
		Versao++;
	}

	/// <summary>Muda o prazo de uma votação ainda aberta.</summary>
	/// <param name="encerraEm">Novo prazo, no futuro; nulo remove o prazo.</param>
	/// <param name="agora">Instante de referência.</param>
	/// <exception cref="DomainInvariantException">Votação encerrada ou prazo fora do futuro.</exception>
	public void MudarPrazo(DateTimeOffset? encerraEm, DateTimeOffset agora)
	{
		ExigirAberta(agora);
		ExigirPrazoFuturo(encerraEm, agora);

		EncerraEm = encerraEm;
		Versao++;
	}

	/// <summary>Encerra a votação agora.</summary>
	/// <param name="agora">Instante de referência.</param>
	/// <exception cref="DomainInvariantException">Já encerrada.</exception>
	public void Encerrar(DateTimeOffset agora)
	{
		ExigirAberta(agora);

		EncerradaEm = agora;
		Versao++;
	}

	/// <summary>
	/// Registra o voto. Devolve o que a aplicação deve gravar: a participação nova (primeiro voto) e, na votação
	/// aberta, o voto nominal novo e o removido (na troca). Em votação secreta nunca devolve voto nominal.
	/// Se lançar, nada foi alterado.
	/// </summary>
	/// <param name="usuarioId">Quem vota.</param>
	/// <param name="nome">Nome de quem vota, guardado só na votação aberta.</param>
	/// <param name="opcoes">Ids das opções escolhidas.</param>
	/// <param name="jaParticipou">Participação anterior do usuário, se houver.</param>
	/// <param name="votoAnterior">Voto nominal anterior do usuário; obrigatório na troca em votação aberta.</param>
	/// <param name="agora">Instante de referência.</param>
	/// <exception cref="DomainInvariantException">Encerrada, escolha inválida ou voto repetido em votação secreta.</exception>
	public ResultadoDoVoto Votar(
		Guid usuarioId,
		string nome,
		IReadOnlySet<Guid> opcoes,
		ParticipacaoNaVotacao? jaParticipou,
		VotoAberto? votoAnterior,
		DateTimeOffset agora)
	{
		ExigirAberta(agora);

		if (opcoes.Count == 0)
		{
			throw new DomainInvariantException("Escolha pelo menos uma opção.");
		}

		if (opcoes.Count > 1 && !MultiplaEscolha)
		{
			throw new DomainInvariantException("Esta votação aceita uma escolha só.");
		}

		var escolhidas = _opcoes.Where(o => opcoes.Contains(o.Id)).ToList();

		if (escolhidas.Count != opcoes.Count)
		{
			throw new DomainInvariantException("Opção inválida.");
		}

		if (jaParticipou is not null && Secreta)
		{
			throw new DomainInvariantException("Você já votou.");
		}

		List<OpcaoDaVotacao> anteriores = [];

		if (jaParticipou is not null)
		{
			if (votoAnterior is null)
			{
				throw new DomainInvariantException("O voto anterior não foi informado.");
			}

			anteriores = _opcoes.Where(o => votoAnterior.Opcoes.Contains(o.Id)).ToList();
		}

		// Tudo validado: daqui em diante só muda estado.
		foreach (var opcao in anteriores)
		{
			opcao.Subtrair();
		}

		foreach (var opcao in escolhidas)
		{
			opcao.Somar();
		}

		ParticipacaoNaVotacao? participacaoNova = null;

		if (jaParticipou is null)
		{
			Participantes++;
			participacaoNova = new ParticipacaoNaVotacao(Id, usuarioId, agora);
		}

		VotoAberto? votoNovo = Secreta
			? null
			: new VotoAberto(Id, usuarioId, nome, escolhidas.Select(o => o.Id).ToList(), agora);

		Versao++;

		return new ResultadoDoVoto(participacaoNova, votoNovo, jaParticipou is not null ? votoAnterior : null);
	}

	private void ExigirAberta(DateTimeOffset agora)
	{
		if (Encerrada(agora))
		{
			throw new DomainInvariantException("A votação está encerrada.");
		}
	}

	private static void ExigirPrazoFuturo(DateTimeOffset? encerraEm, DateTimeOffset agora)
	{
		if (encerraEm is not null && encerraEm <= agora)
		{
			throw new DomainInvariantException("O prazo da votação precisa estar no futuro.");
		}
	}

	private static List<string> NormalizarOpcoes(IReadOnlyList<string> opcoes)
	{
		var textos = opcoes.Select(o => o?.Trim() ?? string.Empty).ToList();

		if (textos.Count is < MinimoDeOpcoes or > MaximoDeOpcoes)
		{
			throw new DomainInvariantException(
				$"Uma votação exige de {MinimoDeOpcoes} a {MaximoDeOpcoes} opções.");
		}

		if (textos.Any(t => t.Length == 0))
		{
			throw new DomainInvariantException("Uma opção não pode ficar vazia.");
		}

		if (textos.Any(t => t.Length > OpcaoMaxima))
		{
			throw new DomainInvariantException($"Uma opção excede o limite de {OpcaoMaxima} caracteres.");
		}

		if (textos.Distinct(StringComparer.OrdinalIgnoreCase).Count() != textos.Count)
		{
			throw new DomainInvariantException("As opções não podem se repetir.");
		}

		return textos;
	}

	private void MontarOpcoes(List<string> textos)
	{
		for (var i = 0; i < textos.Count; i++)
		{
			_opcoes.Add(new OpcaoDaVotacao(Id, i, textos[i]));
		}
	}
}
