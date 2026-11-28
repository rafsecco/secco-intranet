using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Processos;

/// <summary>Item do checklist de uma etapa de caso.</summary>
public sealed class ItemDaEtapa : BaseEntity
{
	private ItemDaEtapa()
	{
		// Construtor de rehidratação do EF Core
		Texto = string.Empty;
	}

	internal ItemDaEtapa(Guid etapaId, int indice, string texto)
	{
		EtapaId = etapaId;
		Indice = indice;
		Texto = texto;
	}

	/// <summary>Etapa a que o item pertence.</summary>
	public Guid EtapaId { get; internal set; }

	/// <summary>Posição do item no checklist, a partir de 0.</summary>
	public int Indice { get; private set; }

	/// <summary>Texto do item, copiado do modelo.</summary>
	public string Texto { get; private set; }

	/// <summary>Indica se o item foi marcado.</summary>
	public bool Marcado { get; private set; }

	/// <summary>Quem marcou o item.</summary>
	public Autor? MarcadoPor { get; private set; }

	/// <summary>Quando o item foi marcado.</summary>
	public DateTimeOffset? MarcadoEm { get; private set; }

	internal void Marcar(bool marcado, Autor quem, DateTimeOffset agora)
	{
		Marcado = marcado;
		MarcadoPor = marcado ? quem : null;
		MarcadoEm = marcado ? agora : null;
	}
}
