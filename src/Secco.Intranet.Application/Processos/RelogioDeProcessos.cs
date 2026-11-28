namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Relógio dos processos: o "hoje" e o vencimento das etapas são contados no fuso configurado,
/// e os instantes gravados saem sempre em UTC (offset zero).
/// </summary>
/// <param name="relogio">Fonte de tempo (substituível em teste).</param>
/// <param name="opcoes">Configuração, de onde sai o fuso.</param>
public sealed class RelogioDeProcessos(TimeProvider relogio, ProcessosOptions opcoes)
{
	private readonly TimeProvider _relogio = relogio ?? throw new ArgumentNullException(nameof(relogio));

	// Resolvido uma vez: fuso inválido é erro de configuração e deve falhar na partida.
	private readonly TimeZoneInfo _fuso = TimeZoneInfo.FindSystemTimeZoneById(
		(opcoes ?? throw new ArgumentNullException(nameof(opcoes))).FusoHorario);

	/// <summary>Instante corrente, em UTC.</summary>
	public DateTimeOffset Agora() => _relogio.GetUtcNow();

	/// <summary>Data corrente no fuso configurado.</summary>
	public DateOnly Hoje() => DiaLocal(Agora());

	/// <summary>Último dia do prazo: o dia local da abertura mais o prazo em dias.</summary>
	/// <param name="abertaEm">Instante em que a etapa abriu.</param>
	/// <param name="prazoEmDias">Prazo da etapa, em dias.</param>
	public DateOnly CalcularVencimento(DateTimeOffset abertaEm, int prazoEmDias) =>
		DiaLocal(abertaEm).AddDays(prazoEmDias);

	private DateOnly DiaLocal(DateTimeOffset instante) =>
		DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, _fuso).DateTime);
}
