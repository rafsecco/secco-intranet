using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Processos;

/// <summary>Comentário feito num caso de processo.</summary>
public sealed class ComentarioDoCaso : BaseEntity
{
	private ComentarioDoCaso()
	{
		// Construtor de rehidratação do EF Core
		Autor = null!;
		Texto = string.Empty;
	}

	internal ComentarioDoCaso(Guid casoId, Autor autor, string texto, DateTimeOffset em)
	{
		CasoId = casoId;
		Autor = autor;
		Texto = texto;
		Em = em;
	}

	/// <summary>Caso a que o comentário pertence.</summary>
	public Guid CasoId { get; internal set; }

	/// <summary>Quem comentou.</summary>
	public Autor Autor { get; private set; }

	/// <summary>Texto do comentário.</summary>
	public string Texto { get; private set; }

	/// <summary>Quando foi feito.</summary>
	public DateTimeOffset Em { get; private set; }
}
