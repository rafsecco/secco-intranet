using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Votacoes;

/// <summary>Opção de uma votação, com o contador de votos.</summary>
public sealed class OpcaoDaVotacao : BaseEntity
{
	private OpcaoDaVotacao()
	{
		// Construtor de rehidratação do EF Core
		Texto = string.Empty;
	}

	internal OpcaoDaVotacao(Guid votacaoId, int ordem, string texto)
	{
		VotacaoId = votacaoId;
		Ordem = ordem;
		Texto = texto;
	}

	/// <summary>Votação a que a opção pertence (coluna <c>id_fk_votacao</c>).</summary>
	public Guid VotacaoId { get; private set; }

	/// <summary>Posição de exibição, a partir de zero (coluna <c>nr_ordem</c>).</summary>
	public int Ordem { get; private set; }

	/// <summary>Texto da opção (coluna <c>ds_texto</c>).</summary>
	public string Texto { get; private set; }

	/// <summary>Contador de votos (coluna <c>nr_votos</c>).</summary>
	public int Votos { get; private set; }

	internal void Somar() => Votos++;

	internal void Subtrair() => Votos--;
}
