using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Publicacoes;

/// <summary>Setor que enxerga uma publicação com visibilidade por setores escolhidos.</summary>
public sealed class SetorDoPublico : BaseEntity
{
	private SetorDoPublico()
	{
		// Construtor de rehidratação do EF Core
	}

	/// <summary>Cria o vínculo; a <see cref="Publicacao"/> é quem o instancia.</summary>
	internal SetorDoPublico(Guid publicacaoId, Guid setorId)
	{
		PublicacaoId = publicacaoId;
		SetorId = setorId;
	}

	/// <summary>Publicação a que o setor pertence (coluna <c>id_fk_publicacao</c>).</summary>
	public Guid PublicacaoId { get; private set; }

	/// <summary>Setor que enxerga a publicação (coluna <c>id_fk_setor</c>).</summary>
	public Guid SetorId { get; private set; }
}
