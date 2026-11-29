using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Votacoes;

/// <summary>Voto nominal de uma votação aberta. Nunca existe em votação secreta.</summary>
public sealed class VotoAberto : BaseEntity
{
	private VotoAberto()
	{
		// Construtor de rehidratação do EF Core
		Nome = string.Empty;
		Opcoes = [];
	}

	internal VotoAberto(Guid votacaoId, Guid usuarioId, string nome, IReadOnlyList<Guid> opcoes, DateTimeOffset em)
	{
		VotacaoId = votacaoId;
		UsuarioId = usuarioId;
		Nome = nome;
		Opcoes = opcoes;
		Em = em;
	}

	/// <summary>Votação (coluna <c>id_fk_votacao</c>).</summary>
	public Guid VotacaoId { get; private set; }

	/// <summary>Usuário que votou (coluna <c>usuario_id</c>, sem FK: a identidade vive no SecureGate).</summary>
	public Guid UsuarioId { get; private set; }

	/// <summary>Nome do usuário no momento do voto (coluna <c>ds_nome</c>).</summary>
	public string Nome { get; private set; }

	/// <summary>Opções escolhidas (coluna <c>ds_opcoes</c>).</summary>
	public IReadOnlyList<Guid> Opcoes { get; private set; }

	/// <summary>Momento do voto (coluna <c>dt_em</c>).</summary>
	public DateTimeOffset Em { get; private set; }
}
