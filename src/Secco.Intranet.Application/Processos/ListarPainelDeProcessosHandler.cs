using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Monta o painel de processos: as etapas abertas dos setores em que a pessoa escreve (o administrador também só vê
/// os próprios setores aqui), os casos que ela abriu e os modelos que ela pode abrir.
/// </summary>
public sealed class ListarPainelDeProcessosHandler(
	ICasoDeProcessoRepository casos,
	IModeloDeProcessoRepository modelos,
	ISetorRepository setores,
	RelogioDeProcessos relogio)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="quem">Quem consulta.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<PainelDeProcessosDto> HandleAsync(QuemAge quem, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(quem);

		var hoje = relogio.Hoje();

		var pendentes = await casos.ListarEtapasAbertasDosSetoresAsync(quem.SetoresComEscrita, cancellationToken).ConfigureAwait(false);
		var abertos = await casos.ListarAbertosPorAsync(quem.UsuarioId, relogio.Agora(), cancellationToken).ConfigureAwait(false);
		var ativos = await modelos.ListarAtivosAsync(cancellationToken).ConfigureAwait(false);

		return new PainelDeProcessosDto(
			[
				.. pendentes
					.Select(p => new EtapaPendenteDto(p.CasoId, p.TituloDoCaso, p.EtapaId, p.NomeDaEtapa, p.SetorId, p.NomeDoSetor, p.VenceEm, p.VenceEm < hoje))
					.OrderByDescending(p => p.Atrasada)
					.ThenBy(p => p.VenceEm)
					.ThenBy(p => p.TituloDoCaso, StringComparer.CurrentCultureIgnoreCase),
			],
			[.. abertos.Select(MontarResumo)],
			await ListarParaAbrirAsync(ativos, quem, cancellationToken).ConfigureAwait(false));
	}

	private static CasoResumoDto MontarResumo(CasoDeProcesso caso) =>
		new(
			caso.Id,
			caso.Titulo,
			caso.NomeDoModelo,
			caso.Estado,
			caso.AbertoEm,
			caso.TerminadoEm,
			caso.Etapas.Count(e => e.Estado == EstadoDaEtapa.Concluida),
			caso.Etapas.Count,
			[.. caso.Etapas.Where(e => e.Estado == EstadoDaEtapa.Aberta).OrderBy(e => e.Ordem).Select(e => e.Nome)]);

	private async Task<IReadOnlyList<ModeloParaAbrirDto>> ListarParaAbrirAsync(
		IReadOnlyList<ModeloDeProcesso> ativos, QuemAge quem, CancellationToken ct)
	{
		var abriveis = ativos
			.Where(m => m.Etapas.Count > 0 && (m.QuemPodeAbrir == QuemPodeAbrir.QualquerPessoa || quem.Escreve(m.SetorId)))
			.ToList();

		var nomes = new Dictionary<Guid, string>();

		foreach (var id in abriveis.Select(m => m.SetorId).Distinct())
		{
			var setor = await setores.GetByIdAsync(id, ct).ConfigureAwait(false);
			nomes[id] = setor?.Nome ?? ApoioDeCasos.SetorRemovido;
		}

		return
		[
			.. abriveis
				.Select(m => new ModeloParaAbrirDto(m.Id, m.SetorId, nomes[m.SetorId], m.Nome, m.Descricao, m.Etapas.Count))
				.OrderBy(m => m.NomeDoSetor, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(m => m.Nome, StringComparer.CurrentCultureIgnoreCase),
		];
	}
}
