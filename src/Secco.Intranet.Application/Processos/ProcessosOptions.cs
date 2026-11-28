namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Configuração do motor de processos, seção <c>Intranet:Processos</c>. Bind lazy feito pela
/// Infrastructure — a Application não conhece configuração.
/// </summary>
public sealed class ProcessosOptions
{
	/// <summary>Chave da seção de configuração.</summary>
	public const string SectionKey = "Intranet:Processos";

	/// <summary>
	/// Fuso horário em que os prazos das etapas são contados, como identificador IANA ou do
	/// Windows (default <c>America/Sao_Paulo</c>).
	/// </summary>
	public string FusoHorario { get; set; } = "America/Sao_Paulo";
}
