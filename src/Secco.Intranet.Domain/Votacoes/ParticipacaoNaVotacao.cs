using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Votacoes;

/// <summary>Registro de que um usuário votou, sem dizer em quê. Existe em votação aberta e secreta.</summary>
public sealed class ParticipacaoNaVotacao : BaseEntity
{
	private ParticipacaoNaVotacao()
	{
		// Construtor de rehidratação do EF Core
	}

	internal ParticipacaoNaVotacao(Guid votacaoId, Guid usuarioId, DateTimeOffset em)
	{
		VotacaoId = votacaoId;
		UsuarioId = usuarioId;
		Em = em;
	}

	/// <summary>Votação (coluna <c>id_fk_votacao</c>).</summary>
	public Guid VotacaoId { get; private set; }

	/// <summary>Usuário que votou (coluna <c>usuario_id</c>, sem FK: a identidade vive no SecureGate).</summary>
	public Guid UsuarioId { get; private set; }

	/// <summary>Momento do primeiro voto (coluna <c>dt_em</c>).</summary>
	public DateTimeOffset Em { get; private set; }
}
