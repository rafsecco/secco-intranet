using Microsoft.AspNetCore.Mvc;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Web.Models.Mural;
using Secco.Intranet.Web.Models.Votacoes;
using Secco.Intranet.Web.ViewComponents;
using Secco.Intranet.Web.Votacoes;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Web.Controllers;

/// <summary>
/// Votar, encerrar, mudar o prazo e ver o resultado de uma votação. Controller fino (ADR-0002): só
/// orquestra os handlers. Quem está fora do público, ou não organiza, recebe o mesmo 404 de votação
/// inexistente.
/// </summary>
/// <param name="votar">Caso de uso de voto.</param>
/// <param name="encerrar">Encerramento manual.</param>
/// <param name="mudarPrazo">Mudança do prazo.</param>
/// <param name="obterResultado">Resultado, para quem organiza.</param>
/// <param name="requisicao">Quem vota e quem organiza nesta requisição.</param>
/// <param name="montarNoMural">Estado da votação como o leitor a vê, para responder ao voto em segundo plano.</param>
[Route("publicacoes/{id:guid}")]
public sealed class VotacoesController(
	VotarHandler votar,
	EncerrarVotacaoHandler encerrar,
	MudarPrazoDaVotacaoHandler mudarPrazo,
	ObterResultadoDaVotacaoHandler obterResultado,
	EleitorDaRequisicao requisicao,
	MontarVotacoesDoMuralHandler montarNoMural) : Controller
{
	/// <summary>Registra (ou troca) o voto e volta para a página de onde veio, na âncora do cartão.</summary>
	/// <param name="id">Publicação da votação.</param>
	/// <param name="opcoes">Opções escolhidas.</param>
	/// <param name="retorno">Caminho local para onde voltar.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("votar")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Votar(
		Guid id,
		[FromForm] List<Guid>? opcoes,
		[FromForm] string? retorno,
		CancellationToken cancellationToken = default)
	{
		if (await requisicao.MontarAsync(User, cancellationToken).ConfigureAwait(false) is not { } eleitor)
		{
			return Challenge();
		}

		var resultado = await votar
			.HandleAsync(new VotarCommand(id, (opcoes ?? []).ToHashSet(), eleitor), cancellationToken)
			.ConfigureAwait(false);

		if (resultado.IsFailure && resultado.Error.Type == ErrorType.NotFound)
		{
			return NotFound();
		}

		// O votacao.js vota sem recarregar: devolve só a parte do cartão que muda (ou a recusa em JSON).
		if (PedidoDoScript())
		{
			if (resultado.IsFailure)
			{
				return Conflict(new { erro = resultado.Error.Description });
			}

			// O voto acabou de passar pelo público e pelo "no ar": o montador pode ver esta publicação.
			var estados = await montarNoMural.HandleAsync([id], eleitor, cancellationToken).ConfigureAwait(false);

			return estados.TryGetValue(id, out var estado)
				? PartialView("~/Views/Mural/_VotacaoEstado.cshtml", new VotacaoEstadoViewModel(id, estado, CaminhoDeRetorno(retorno), "Voto registrado."))
				: NotFound();
		}

		if (resultado.IsFailure)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = resultado.Error.Description;
		}
		else
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = "Voto registrado.";
		}

		return Redirect($"{CaminhoDeRetorno(retorno)}#publicacao-{id}");
	}

	/// <summary>Resultado da votação, só para quem organiza.</summary>
	/// <param name="id">Publicação da votação.</param>
	/// <param name="voltar">Página de onde a pessoa veio (a aba Avisos do setor); sem ela, o botão volta ao Mural.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("resultado")]
	public async Task<IActionResult> Resultado(Guid id, string? voltar, CancellationToken cancellationToken = default)
	{
		var organizador = await requisicao.OrganizadorAsync(User, cancellationToken).ConfigureAwait(false);
		var resultado = await obterResultado.HandleAsync(id, organizador, cancellationToken).ConfigureAwait(false);

		return resultado.IsFailure ? NotFound() : View(new ResultadoDaVotacaoViewModel(resultado.Value, VoltarLocal(voltar)));
	}

	/// <summary>Encerra a votação agora.</summary>
	/// <param name="id">Publicação da votação.</param>
	/// <param name="voltar">Página de onde a pessoa veio, para o resultado manter o botão de voltar.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("encerrar")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Encerrar(Guid id, [FromForm] string? voltar, CancellationToken cancellationToken = default)
	{
		var organizador = await requisicao.OrganizadorAsync(User, cancellationToken).ConfigureAwait(false);
		var resultado = await encerrar.HandleAsync(id, organizador, cancellationToken).ConfigureAwait(false);

		return Responder(id, resultado, "Votação encerrada.", voltar);
	}

	/// <summary>Muda o prazo; vazio tira o prazo.</summary>
	/// <param name="id">Publicação da votação.</param>
	/// <param name="form">Novo prazo (<c>encerraEm</c>), no formato de data e hora da instalação.</param>
	/// <param name="voltar">Página de onde a pessoa veio, para o resultado manter o botão de voltar.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("prazo")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Prazo(Guid id, PrazoDaVotacaoFormViewModel form, [FromForm] string? voltar, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		if (!ModelState.IsValid)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = "Informe o prazo como data e hora, ou deixe em branco para tirar o prazo.";

			return RedirectToAction(nameof(Resultado), new { id, voltar = VoltarLocal(voltar) });
		}

		var organizador = await requisicao.OrganizadorAsync(User, cancellationToken).ConfigureAwait(false);
		DateTimeOffset? prazo = form.EncerraEm is null ? null : new DateTimeOffset(form.EncerraEm.Value, DateTimeOffset.Now.Offset);
		var resultado = await mudarPrazo.HandleAsync(id, prazo, organizador, cancellationToken).ConfigureAwait(false);

		return Responder(id, resultado, prazo is null ? "Prazo retirado." : "Prazo atualizado.", voltar);
	}

	private IActionResult Responder(Guid id, Result resultado, string mensagem, string? voltar)
	{
		if (resultado.IsFailure && resultado.Error.Type == ErrorType.NotFound)
		{
			return NotFound();
		}

		if (resultado.IsFailure)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = resultado.Error.Description;
		}
		else
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = mensagem;
		}

		return RedirectToAction(nameof(Resultado), new { id, voltar = VoltarLocal(voltar) });
	}

	// "Voltar" do resultado: só caminho local, sem âncora; qualquer outra coisa é ignorada (volta ao Mural).
	private string? VoltarLocal(string? voltar) =>
		!string.IsNullOrWhiteSpace(voltar) && Url.IsLocalUrl(voltar) && !voltar.Contains('#', StringComparison.Ordinal) ? voltar : null;

	// Pedido feito pelo votacao.js (fetch), que espera o pedaço do cartão e não segue redirecionamento.
	private bool PedidoDoScript() =>
		string.Equals(Request.Headers["X-Requested-With"], "fetch", StringComparison.OrdinalIgnoreCase);

	// Só caminho local: o campo vem do formulário e não pode virar redirecionamento para outro site.
	private string CaminhoDeRetorno(string? retorno)
	{
		if (string.IsNullOrWhiteSpace(retorno) || !Url.IsLocalUrl(retorno))
		{
			return "/";
		}

		var ancora = retorno.IndexOf('#', StringComparison.Ordinal);

		return ancora < 0 ? retorno : retorno[..ancora];
	}
}
