using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Web.Models.Processos;
using Secco.Intranet.Web.PreVisualizacao;
using Secco.Intranet.Web.Hosting;
using Secco.Intranet.Web.Processos;
using Secco.Intranet.Web.ViewComponents;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Web.Controllers;

/// <summary>
/// Processos de ponta a ponta: o painel, a abertura de um caso, a página do caso e as ações dela (marcar item,
/// concluir etapa, comentar, cancelar, baixar anexo). Controller fino (ADR-0002): só orquestra os handlers. Quem não
/// pode ver o caso recebe 404, sem distinguir de um caso que não existe.
/// </summary>
/// <param name="quemAge">Quem está agindo, para os casos de uso.</param>
/// <param name="painel">Painel de processos.</param>
/// <param name="abrirCaso">Abertura de caso.</param>
/// <param name="obterCaso">Leitura de um caso.</param>
/// <param name="marcarItem">Marcar e desmarcar item.</param>
/// <param name="concluirEtapa">Conclusão de etapa.</param>
/// <param name="cancelarCaso">Cancelamento de caso.</param>
/// <param name="comentarCaso">Comentário no caso.</param>
/// <param name="baixarAnexo">Download de anexo.</param>
/// <param name="formato">Formato das datas da instalação, para o "quem marcou" devolvido ao script.</param>
/// <param name="logger">Registro de falhas na entrega do anexo.</param>
[Route("processos")]
public sealed class ProcessosController(
	QuemAgeDaRequisicao quemAge,
	ListarPainelDeProcessosHandler painel,
	AbrirCasoHandler abrirCaso,
	ObterCasoHandler obterCaso,
	MarcarItemHandler marcarItem,
	ConcluirEtapaHandler concluirEtapa,
	CancelarCasoHandler cancelarCaso,
	ComentarCasoHandler comentarCaso,
	BaixarAnexoHandler baixarAnexo,
	FormatoDeDatas formato,
	ILogger<ProcessosController> logger) : Controller
{
	private const long LimiteDaRequisicao = 64L * 1024 * 1024;

	/// <summary>As três listas: com os meus setores, que eu abri e para abrir.</summary>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("")]
	public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		return View(await painel.HandleAsync(quem, cancellationToken));
	}

	/// <summary>Formulário de abertura de um caso do modelo.</summary>
	/// <param name="modeloId">Modelo a abrir.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("abrir/{modeloId:guid}")]
	public async Task<IActionResult> Abrir(Guid modeloId, CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		var modelo = await ModeloParaAbrirAsync(modeloId, quem, cancellationToken);

		return modelo is null ? NotFound() : View(new AbrirCasoViewModel { Modelo = modelo });
	}

	/// <summary>Abre o caso.</summary>
	/// <param name="modeloId">Modelo a abrir.</param>
	/// <param name="form">Campos do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("abrir/{modeloId:guid}")]
	[ValidateAntiForgeryToken]
	[RequestSizeLimit(LimiteDaRequisicao)]
	[RequestFormLimits(MultipartBodyLengthLimit = LimiteDaRequisicao)]
	public async Task<IActionResult> Abrir(Guid modeloId, AbrirCasoFormViewModel form, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		var modelo = await ModeloParaAbrirAsync(modeloId, quem, cancellationToken);

		if (modelo is null)
		{
			return NotFound();
		}

		using var anexos = new AnexosDaRequisicao(form.Anexos);
		var aberto = await abrirCaso.HandleAsync(
			new AbrirCasoCommand(modeloId, form.Titulo, form.Descricao, anexos.Anexos, quem), cancellationToken);

		if (aberto.IsFailure)
		{
			if (aberto.Error.Type == ErrorType.NotFound)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, aberto.Error.Description);

			return View(new AbrirCasoViewModel { Modelo = modelo, Titulo = form.Titulo, Descricao = form.Descricao });
		}

		TempData[FeedbackViewComponent.ChaveDaMensagem] = "Processo aberto.";

		return RedirectToAction(nameof(Caso), new { id = aberto.Value });
	}

	/// <summary>Página do caso.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("casos/{id:guid}")]
	public async Task<IActionResult> Caso(Guid id, CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		var caso = await obterCaso.HandleAsync(id, quem, cancellationToken);

		return caso.IsFailure ? NotFound() : View(caso.Value);
	}

	/// <summary>Marca ou desmarca um item do checklist de uma etapa.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="etapaId">Etapa do item.</param>
	/// <param name="indice">Posição do item.</param>
	/// <param name="marcado">Novo estado.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("casos/{id:guid}/etapas/{etapaId:guid}/itens/{indice:int}")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> MarcarItem(Guid id, Guid etapaId, int indice, bool marcado, CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		var feito = await marcarItem.HandleAsync(new MarcarItemCommand(id, etapaId, indice, marcado, quem), cancellationToken);

		// O script da página marca sem recarregar: responde em JSON em vez de redirecionar.
		if (PedidoDoScript())
		{
			if (feito.IsFailure)
			{
				return feito.Error.Type == ErrorType.NotFound
					? NotFound()
					: Conflict(new { erro = feito.Error.Description });
			}

			return Json(new { marcado, quem = marcado ? $"{quem.Nome}, {formato.DataEHora(DateTime.Now)}" : null });
		}

		return Voltar(feito, id, etapaId, sucesso: null);
	}

	/// <summary>Conclui uma etapa, com comentário e anexos opcionais.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="etapaId">Etapa a concluir.</param>
	/// <param name="form">Campos do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("casos/{id:guid}/etapas/{etapaId:guid}/concluir")]
	[ValidateAntiForgeryToken]
	[RequestSizeLimit(LimiteDaRequisicao)]
	[RequestFormLimits(MultipartBodyLengthLimit = LimiteDaRequisicao)]
	public async Task<IActionResult> Concluir(Guid id, Guid etapaId, ConcluirEtapaFormViewModel form, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		using var anexos = new AnexosDaRequisicao(form.Anexos);
		var feito = await concluirEtapa.HandleAsync(
			new ConcluirEtapaCommand(id, etapaId, form.Comentario, anexos.Anexos, quem), cancellationToken);

		return Voltar(feito, id, etapaId, "Etapa concluída.");
	}

	/// <summary>Comenta o caso, com anexos opcionais.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="form">Campos do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("casos/{id:guid}/comentar")]
	[ValidateAntiForgeryToken]
	[RequestSizeLimit(LimiteDaRequisicao)]
	[RequestFormLimits(MultipartBodyLengthLimit = LimiteDaRequisicao)]
	public async Task<IActionResult> Comentar(Guid id, ComentarCasoFormViewModel form, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		using var anexos = new AnexosDaRequisicao(form.Anexos);
		var feito = await comentarCaso.HandleAsync(new ComentarCasoCommand(id, form.Texto, anexos.Anexos, quem), cancellationToken);

		return Voltar(feito, id, etapaId: null, "Comentário publicado.");
	}

	/// <summary>Cancela o caso, com o motivo.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="motivo">Motivo do cancelamento.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("casos/{id:guid}/cancelar")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Cancelar(Guid id, string? motivo, CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		var feito = await cancelarCaso.HandleAsync(new CancelarCasoCommand(id, motivo, quem), cancellationToken);

		return Voltar(feito, id, etapaId: null, "Processo cancelado.");
	}

	/// <summary>Entrega o anexo como download, só a quem pode ver o caso.</summary>
	/// <param name="id">Caso.</param>
	/// <param name="anexoId">Anexo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("casos/{id:guid}/anexos/{anexoId:guid}")]
	[BloqueadoNaPreVisualizacao]
	public async Task<IActionResult> Anexo(Guid id, Guid anexoId, CancellationToken cancellationToken = default)
	{
		if (await quemAge.MontarAsync(User, cancellationToken) is not { } quem)
		{
			return Challenge();
		}

		// O handler decifra direto no fluxo de destino; num buffer, para os cabeçalhos só saírem com o arquivo íntegro.
		using var conteudo = new MemoryStream();
		Result<AnexoDto> baixado;

		try
		{
			baixado = await baixarAnexo.HandleAsync(id, anexoId, quem, conteudo, cancellationToken);
		}
		catch (Exception falha) when (falha is not OperationCanceledException)
		{
			// Só o tipo da exceção: a mensagem de falhas de I/O costuma trazer o caminho absoluto.
			logger.LogWarning("Não foi possível ler o anexo {AnexoId} do caso {CasoId} ({TipoDaFalha}).", anexoId, id, falha.GetType().Name);

			return NotFound();
		}

		if (baixado.IsFailure)
		{
			return NotFound();
		}

		var anexo = baixado.Value;

		// FileNameStar usa RFC 5987, que preserva acento no nome do arquivo baixado.
		Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = anexo.NomeDoArquivo }.ToString();
		Response.Headers.XContentTypeOptions = "nosniff";
		Response.Headers.CacheControl = "private, no-store";
		Response.ContentType = anexo.TipoDeConteudo;
		Response.ContentLength = conteudo.Length;

		conteudo.Position = 0;
		await conteudo.CopyToAsync(Response.Body, cancellationToken);

		return new EmptyResult();
	}

	private async Task<ModeloParaAbrirDto?> ModeloParaAbrirAsync(Guid modeloId, QuemAge quem, CancellationToken cancellationToken)
	{
		var lista = await painel.HandleAsync(quem, cancellationToken);

		return lista.ParaAbrir.FirstOrDefault(modelo => modelo.ModeloId == modeloId);
	}

	/// <summary>Volta à página do caso (na etapa, quando há) com o feedback; caso ou etapa inexistentes são 404.</summary>
	// Pedido feito pelo processos.js (fetch), que espera JSON e não segue redirecionamento.
	private bool PedidoDoScript() =>
		string.Equals(Request.Headers["X-Requested-With"], "fetch", StringComparison.OrdinalIgnoreCase);

	private IActionResult Voltar(Result feito, Guid casoId, Guid? etapaId, string? sucesso)
	{
		if (feito.IsFailure)
		{
			if (feito.Error.Type == ErrorType.NotFound)
			{
				return NotFound();
			}

			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = feito.Error.Description;
		}
		else if (sucesso is not null)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = sucesso;
		}

		var destino = Url.Action(nameof(Caso), new { id = casoId })!;

		return LocalRedirect(etapaId is null ? destino : $"{destino}#etapa-{etapaId}");
	}
}
