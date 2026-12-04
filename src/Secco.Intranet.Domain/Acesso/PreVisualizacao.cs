using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Acesso;

/// <summary>
/// Pré-visualização em andamento: uma pessoa vendo o produto com os perfis de outra. Há no máximo uma
/// linha por <see cref="QuemVe"/>; vence sozinha em <see cref="Duracao"/>.
/// </summary>
public sealed class PreVisualizacao : BaseEntity
{
	/// <summary>Tempo de vida de uma pré-visualização.</summary>
	public static readonly TimeSpan Duracao = TimeSpan.FromMinutes(30);

	private const char Separador = ',';

	private PreVisualizacao()
	{
		// Construtor de rehidratação do EF Core
		QuemVe = string.Empty;
		RotuloDoAlvo = string.Empty;
		Perfis = string.Empty;
	}

	/// <summary>Identificador (<c>sub</c>) de quem está vendo.</summary>
	public string QuemVe { get; private set; }

	/// <summary>Conta cujos perfis estão sendo vistos.</summary>
	public Guid AlvoId { get; private set; }

	/// <summary>Nome da conta-alvo, para exibir no aviso.</summary>
	public string RotuloDoAlvo { get; private set; }

	/// <summary>Perfis da conta-alvo, unidos por vírgula.</summary>
	public string Perfis { get; private set; }

	/// <summary>Aviso sobre a conta-alvo, quando houver.</summary>
	public string? AvisoDaConta { get; private set; }

	/// <summary>Instante em que a pré-visualização começou.</summary>
	public DateTimeOffset IniciadaEm { get; private set; }

	/// <summary>Instante em que a pré-visualização vence.</summary>
	public DateTimeOffset ExpiraEm { get; private set; }

	/// <summary>Inicia uma pré-visualização.</summary>
	/// <param name="quemVe">Identificador de quem vê.</param>
	/// <param name="alvoId">Conta-alvo.</param>
	/// <param name="rotuloDoAlvo">Nome da conta-alvo.</param>
	/// <param name="perfis">Perfis da conta-alvo; nenhum pode conter vírgula.</param>
	/// <param name="avisoDaConta">Aviso sobre a conta-alvo.</param>
	/// <param name="agora">Instante de referência.</param>
	/// <exception cref="ArgumentException">Nome em branco ou perfil com vírgula.</exception>
	public static PreVisualizacao Iniciar(
		string quemVe,
		Guid alvoId,
		string rotuloDoAlvo,
		IReadOnlyCollection<string> perfis,
		string? avisoDaConta,
		DateTimeOffset agora)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(quemVe);
		ArgumentException.ThrowIfNullOrWhiteSpace(rotuloDoAlvo);
		ArgumentNullException.ThrowIfNull(perfis);
		if (perfis.Any(perfil => perfil.Contains(Separador, StringComparison.Ordinal)))
		{
			throw new ArgumentException("Perfil não pode conter vírgula.", nameof(perfis));
		}

		return new PreVisualizacao
		{
			QuemVe = quemVe,
			AlvoId = alvoId,
			RotuloDoAlvo = rotuloDoAlvo,
			Perfis = string.Join(Separador, perfis),
			AvisoDaConta = avisoDaConta,
			IniciadaEm = agora,
			ExpiraEm = agora + Duracao,
		};
	}

	/// <summary>Perfis da conta-alvo.</summary>
	public IReadOnlyList<string> ListaDePerfis() =>
		Perfis.Length == 0 ? [] : Perfis.Split(Separador);

	/// <summary>Se a pré-visualização já venceu em <paramref name="agora"/>.</summary>
	public bool Vencida(DateTimeOffset agora) => agora >= ExpiraEm;
}
