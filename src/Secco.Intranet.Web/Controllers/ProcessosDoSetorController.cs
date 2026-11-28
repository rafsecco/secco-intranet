using Microsoft.AspNetCore.Mvc;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Web.Models.Processos;
using Secco.Intranet.Web.Navigation;
using Secco.Intranet.Web.Processos;
using Secco.Intranet.Web.ViewComponents;
using Secco.SharedKernel.Pagination;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Web.Controllers;

/// <summary>
/// Os modelos de processo de um setor, em <c>/{setor}/processos</c>: lista, detalhe com as etapas e
/// a edição de tudo isso. Quem lê o setor vê e abre caso quando pode; quem escreve edita. Sem
/// permissão, com o recurso desligado ou com o modelo de outro setor, a resposta é 404, sem
/// distinguir um caso do outro.
/// </summary>
/// <param name="acesso">Checagens de leitura, escrita e recurso ligado.</param>
/// <param name="quemAge">Quem está agindo, para os casos de uso.</param>
/// <param name="searchSetores">Setores ativos que podem responder por uma etapa.</param>
/// <param name="listarHandler">Modelos do setor.</param>
/// <param name="obterHandler">Um modelo com as etapas.</param>
/// <param name="criarHandler">Criação de modelo.</param>
/// <param name="editarHandler">Edição de modelo.</param>
/// <param name="ativarHandler">Ativação e desativação.</param>
/// <param name="excluirHandler">Exclusão de modelo.</param>
/// <param name="salvarEtapaHandler">Criação e edição de etapa.</param>
/// <param name="moverEtapaHandler">Troca de posição de etapa.</param>
/// <param name="excluirEtapaHandler">Exclusão de etapa.</param>
[Route("{slug:" + SlugDeSetorRouteConstraint.Nome + "}/processos")]
public sealed class ProcessosDoSetorController(
	AcessoAoRecursoDoSetor acesso,
	QuemAgeDaRequisicao quemAge,
	SearchSetoresHandler searchSetores,
	ListarModelosDoSetorHandler listarHandler,
	ObterModeloHandler obterHandler,
	CriarModeloHandler criarHandler,
	EditarModeloHandler editarHandler,
	AtivarModeloHandler ativarHandler,
	ExcluirModeloHandler excluirHandler,
	SalvarEtapaDoModeloHandler salvarEtapaHandler,
	MoverEtapaDoModeloHandler moverEtapaHandler,
	ExcluirEtapaDoModeloHandler excluirEtapaHandler) : Controller
{
	private const int LimiteSetoresConsultados = 200;
	private const string ViewDaLista = "~/Views/Setor/Processos.cshtml";
	private const string ViewDoDetalhe = "~/Views/Setor/ModeloDetalhe.cshtml";
	private const string ViewDoModelo = "~/Views/Setor/ModeloForm.cshtml";
	private const string ViewDaEtapa = "~/Views/Setor/EtapaForm.cshtml";

	/// <summary>Monta o aviso de etapas que perderam dependência ao mover ou excluir.</summary>
	/// <param name="nomes">Nomes das etapas afetadas.</param>
	public static string AvisoDeDependencias(IReadOnlyList<string> nomes)
	{
		ArgumentNullException.ThrowIfNull(nomes);

		var lista = nomes.Count <= 1
			? string.Join(string.Empty, nomes)
			: $"{string.Join(", ", nomes.Take(nomes.Count - 1))} e {nomes[^1]}";

		return nomes.Count == 1
			? $"A etapa {lista} perdeu dependências; confira."
			: $"As etapas {lista} perderam dependências; confira.";
	}

	/// <summary>Lista dos modelos do setor.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("")]
	public async Task<IActionResult> Index(string slug, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeLeituraAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var (setor, resolucao) = alvo!.Value;
		var modelos = await listarHandler.HandleAsync(setor.Id, quem!, cancellationToken).ConfigureAwait(false);

		return View(ViewDaLista, new ModelosDoSetorViewModel(
			setor, modelos, quem!.Escreve(setor.Id), resolucao.No.Nome, AcessoAoRecursoDoSetor.Trilho(setor, resolucao)));
	}

	/// <summary>Detalhe de um modelo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("{id:guid}")]
	public async Task<IActionResult> Detalhe(string slug, Guid id, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeLeituraAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var (setor, resolucao) = alvo!.Value;
		var modelo = await obterHandler.HandleAsync(setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);

		return modelo.IsFailure
			? NotFound()
			: View(ViewDoDetalhe, new ModeloDetalheViewModel(
				setor, modelo.Value, quem!.Escreve(setor.Id), AcessoAoRecursoDoSetor.Trilho(setor, resolucao)));
	}

	/// <summary>Formulário de modelo novo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("novo")]
	public async Task<IActionResult> Novo(string slug, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, _) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		return resultado ?? View(ViewDoModelo, FormularioDoModelo(alvo!.Value, new ModeloFormViewModel(), null));
	}

	/// <summary>Cria um modelo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="form">Dados do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("novo")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Novo(string slug, ModeloFormViewModel form, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var setor = alvo!.Value.Setor;
		var criado = await criarHandler.HandleAsync(
			new SalvarModeloCommand(null, setor.Id, form.Nome, form.Descricao, form.QuemPodeAbrir, quem!), cancellationToken).ConfigureAwait(false);

		if (criado.IsFailure)
		{
			ModelState.AddModelError(string.Empty, criado.Error.Description);

			return View(ViewDoModelo, FormularioDoModelo(alvo.Value, form, null));
		}

		TempData[FeedbackViewComponent.ChaveDaMensagem] = $"Modelo \"{form.Nome!.Trim()}\" criado. Agora acrescente as etapas.";

		return RedirectToAction(nameof(Detalhe), new { slug, id = criado.Value });
	}

	/// <summary>Formulário de edição do modelo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("{id:guid}/editar")]
	public async Task<IActionResult> Editar(string slug, Guid id, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var modelo = await obterHandler.HandleAsync(alvo!.Value.Setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);

		return modelo.IsFailure
			? NotFound()
			: View(ViewDoModelo, FormularioDoModelo(alvo.Value, ModeloFormViewModel.De(modelo.Value), id));
	}

	/// <summary>Grava a edição do modelo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="form">Dados do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/editar")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Editar(string slug, Guid id, ModeloFormViewModel form, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(form);

		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var editado = await editarHandler.HandleAsync(
			new SalvarModeloCommand(id, alvo!.Value.Setor.Id, form.Nome, form.Descricao, form.QuemPodeAbrir, quem!), cancellationToken).ConfigureAwait(false);

		if (editado.IsFailure)
		{
			if (editado.Error == IntranetErrors.Processos.ModeloNotFound)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, editado.Error.Description);

			return View(ViewDoModelo, FormularioDoModelo(alvo.Value, form, id));
		}

		TempData[FeedbackViewComponent.ChaveDaMensagem] = $"Modelo \"{form.Nome!.Trim()}\" atualizado.";

		return RedirectToAction(nameof(Detalhe), new { slug, id });
	}

	/// <summary>Ativa o modelo: volta a aceitar casos novos.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/ativar")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> Ativar(string slug, Guid id, CancellationToken cancellationToken = default) =>
		AcaoDoModeloAsync(slug, id, (setor, quem) => ativarHandler.HandleAsync(setor.Id, id, true, quem, cancellationToken), "Modelo ativado.", cancellationToken);

	/// <summary>Desativa o modelo: não aceita casos novos, os existentes seguem.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/desativar")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> Desativar(string slug, Guid id, CancellationToken cancellationToken = default) =>
		AcaoDoModeloAsync(slug, id, (setor, quem) => ativarHandler.HandleAsync(setor.Id, id, false, quem, cancellationToken), "Modelo desativado.", cancellationToken);

	/// <summary>Exclui o modelo, quando ainda não tem casos.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/excluir")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Excluir(string slug, Guid id, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var excluido = await excluirHandler.HandleAsync(alvo!.Value.Setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);

		if (excluido.IsFailure && excluido.Error == IntranetErrors.Processos.ModeloNotFound)
		{
			return NotFound();
		}

		if (excluido.IsFailure)
		{
			// O modelo segue existindo (ex.: já tem casos): volta ao detalhe, com o motivo e a saída.
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = excluido.Error.Description;

			return RedirectToAction(nameof(Detalhe), new { slug, id });
		}

		TempData[FeedbackViewComponent.ChaveDaMensagem] = "Modelo excluído.";

		return RedirectToAction(nameof(Index), new { slug });
	}

	/// <summary>Formulário de etapa nova; a etapa anterior já vem marcada como dependência.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("{id:guid}/etapas/nova")]
	public async Task<IActionResult> EtapaNova(string slug, Guid id, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var modelo = await obterHandler.HandleAsync(alvo!.Value.Setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);

		if (modelo.IsFailure)
		{
			return NotFound();
		}

		var form = new EtapaFormViewModel { SetorResponsavelId = alvo.Value.Setor.Id };

		if (modelo.Value.Etapas.Count > 0)
		{
			form.Dependencias = [modelo.Value.Etapas[^1].Id];
		}

		return View(ViewDaEtapa, await FormularioDaEtapaAsync(alvo.Value, modelo.Value, form, null, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Cria uma etapa, no fim do modelo.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="form">Dados do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/etapas/nova")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> EtapaNova(string slug, Guid id, EtapaFormViewModel form, CancellationToken cancellationToken = default) =>
		SalvarEtapaAsync(slug, id, null, form, cancellationToken);

	/// <summary>Formulário de edição de etapa.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="etapaId">Identificador da etapa.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("{id:guid}/etapas/{etapaId:guid}/editar")]
	public async Task<IActionResult> EtapaEditar(string slug, Guid id, Guid etapaId, CancellationToken cancellationToken = default)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var modelo = await obterHandler.HandleAsync(alvo!.Value.Setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);
		var etapa = modelo.IsSuccess ? modelo.Value.Etapas.FirstOrDefault(e => e.Id == etapaId) : null;

		return etapa is null
			? NotFound()
			: View(ViewDaEtapa, await FormularioDaEtapaAsync(alvo.Value, modelo.Value, EtapaFormViewModel.De(etapa), etapaId, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Grava a edição da etapa.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="etapaId">Identificador da etapa.</param>
	/// <param name="form">Dados do formulário.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/etapas/{etapaId:guid}/editar")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> EtapaEditar(
		string slug, Guid id, Guid etapaId, EtapaFormViewModel form, CancellationToken cancellationToken = default) =>
		SalvarEtapaAsync(slug, id, etapaId, form, cancellationToken);

	/// <summary>Sobe ou desce a etapa uma posição.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="etapaId">Identificador da etapa.</param>
	/// <param name="direcao">Sentido do movimento.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/etapas/{etapaId:guid}/mover")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> MoverEtapa(
		string slug, Guid id, Guid etapaId, DirecaoDeMovimento direcao, CancellationToken cancellationToken = default) =>
		AcaoDeEtapaAsync(
			slug,
			id,
			(setor, quem) => moverEtapaHandler.HandleAsync(setor.Id, id, etapaId, direcao, quem, cancellationToken),
			sucesso: null,
			cancellationToken);

	/// <summary>Exclui a etapa.</summary>
	/// <param name="slug">Slug do setor.</param>
	/// <param name="id">Identificador do modelo.</param>
	/// <param name="etapaId">Identificador da etapa.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpPost("{id:guid}/etapas/{etapaId:guid}/excluir")]
	[ValidateAntiForgeryToken]
	public Task<IActionResult> ExcluirEtapa(string slug, Guid id, Guid etapaId, CancellationToken cancellationToken = default) =>
		AcaoDeEtapaAsync(
			slug,
			id,
			(setor, quem) => excluirEtapaHandler.HandleAsync(setor.Id, id, etapaId, quem, cancellationToken),
			sucesso: "Etapa excluída.",
			cancellationToken);

	private async Task<IActionResult> SalvarEtapaAsync(
		string slug, Guid id, Guid? etapaId, EtapaFormViewModel form, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(form);

		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var setor = alvo!.Value.Setor;
		var modelo = await obterHandler.HandleAsync(setor.Id, id, quem!, cancellationToken).ConfigureAwait(false);

		if (modelo.IsFailure)
		{
			return NotFound();
		}

		// Sempre uma lista explícita: o formulário é a fonte da verdade, e "nenhuma marcada" não pode
		// virar "depende da anterior" ao editar.
		var salvo = await salvarEtapaHandler.HandleAsync(
			new SalvarEtapaCommand(
				setor.Id, id, etapaId, form.Nome, form.SetorResponsavelId, form.PrazoEmDias, form.Instrucoes, form.ItensLidos(), [.. form.Dependencias], quem!),
			cancellationToken).ConfigureAwait(false);

		if (salvo.IsFailure)
		{
			if (salvo.Error == IntranetErrors.Processos.ModeloNotFound || salvo.Error == IntranetErrors.Processos.EtapaNotFound)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, salvo.Error.Description);

			return View(ViewDaEtapa, await FormularioDaEtapaAsync(alvo.Value, modelo.Value, form, etapaId, cancellationToken).ConfigureAwait(false));
		}

		TempData[FeedbackViewComponent.ChaveDaMensagem] = $"Etapa \"{form.Nome!.Trim()}\" salva.";

		return RedirectToAction(nameof(Detalhe), new { slug, id });
	}

	private async Task<IActionResult> AcaoDoModeloAsync(
		string slug,
		Guid id,
		Func<SetorDto, QuemAge, Task<Result>> executar,
		string sucesso,
		CancellationToken cancellationToken)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var feito = await executar(alvo!.Value.Setor, quem!).ConfigureAwait(false);

		if (feito.IsFailure && feito.Error == IntranetErrors.Processos.ModeloNotFound)
		{
			return NotFound();
		}

		if (feito.IsFailure)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = feito.Error.Description;
		}
		else
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = sucesso;
		}

		return RedirectToAction(nameof(Detalhe), new { slug, id });
	}

	/// <summary>Mover e excluir etapa: voltam ao detalhe, avisando as etapas que perderam dependência.</summary>
	private async Task<IActionResult> AcaoDeEtapaAsync(
		string slug,
		Guid id,
		Func<SetorDto, QuemAge, Task<Result<IReadOnlyList<string>>>> executar,
		string? sucesso,
		CancellationToken cancellationToken)
	{
		var (resultado, alvo, quem) = await AlvoDeEscritaAsync(slug, cancellationToken).ConfigureAwait(false);

		if (resultado is not null)
		{
			return resultado;
		}

		var feito = await executar(alvo!.Value.Setor, quem!).ConfigureAwait(false);

		if (feito.IsFailure && (feito.Error == IntranetErrors.Processos.ModeloNotFound || feito.Error == IntranetErrors.Processos.EtapaNotFound))
		{
			return NotFound();
		}

		if (feito.IsFailure)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagemDeErro] = feito.Error.Description;
		}
		else if (feito.Value.Count > 0)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = AvisoDeDependencias(feito.Value);
		}
		else if (sucesso is not null)
		{
			TempData[FeedbackViewComponent.ChaveDaMensagem] = sucesso;
		}

		return RedirectToAction(nameof(Detalhe), new { slug, id });
	}

	/// <summary>
	/// Leitura: permissão de leitura, recurso ligado e pessoa identificada. O primeiro item preenchido
	/// é a resposta pronta (404 ou pedido de login).
	/// </summary>
	private async Task<(IActionResult? Resposta, (SetorDto Setor, ResultadoDaResolucao Resolucao)? Alvo, QuemAge? Quem)> AlvoDeLeituraAsync(
		string slug, CancellationToken cancellationToken)
	{
		if (!await acesso.PodeLerAsync(User, slug, cancellationToken).ConfigureAwait(false))
		{
			return (NotFound(), null, null);
		}

		return await ResolverAsync(slug, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>Escrita: permissão de escrita, recurso ligado e pessoa identificada.</summary>
	private async Task<(IActionResult? Resposta, (SetorDto Setor, ResultadoDaResolucao Resolucao)? Alvo, QuemAge? Quem)> AlvoDeEscritaAsync(
		string slug, CancellationToken cancellationToken)
	{
		if (!await acesso.PodeEscreverAsync(User, slug, cancellationToken).ConfigureAwait(false))
		{
			return (NotFound(), null, null);
		}

		return await ResolverAsync(slug, cancellationToken).ConfigureAwait(false);
	}

	private async Task<(IActionResult? Resposta, (SetorDto Setor, ResultadoDaResolucao Resolucao)? Alvo, QuemAge? Quem)> ResolverAsync(
		string slug, CancellationToken cancellationToken)
	{
		var alvo = await acesso.ResolverTipoAsync(slug, TipoDeItemMenu.Processos, cancellationToken).ConfigureAwait(false);

		if (alvo is null)
		{
			return (NotFound(), null, null);
		}

		var quem = await quemAge.MontarAsync(User, cancellationToken).ConfigureAwait(false);

		return quem is null ? (Challenge(), null, null) : (null, alvo, quem);
	}

	private static ModeloFormPaginaViewModel FormularioDoModelo(
		(SetorDto Setor, ResultadoDaResolucao Resolucao) alvo, ModeloFormViewModel form, Guid? id) =>
		new(alvo.Setor, form, id, AcessoAoRecursoDoSetor.Trilho(alvo.Setor, alvo.Resolucao));

	private async Task<EtapaFormPaginaViewModel> FormularioDaEtapaAsync(
		(SetorDto Setor, ResultadoDaResolucao Resolucao) alvo,
		ModeloDto modelo,
		EtapaFormViewModel form,
		Guid? etapaId,
		CancellationToken cancellationToken)
	{
		var setores = await searchSetores
			.HandleAsync(new SetorSearchCriteria(ApenasAtivos: true, Page: new PageRequest(1, LimiteSetoresConsultados)), cancellationToken)
			.ConfigureAwait(false);

		// Só as etapas anteriores podem ser dependência: na etapa nova, todas as que já existem.
		var editada = modelo.Etapas.FirstOrDefault(e => e.Id == etapaId);
		var anteriores = editada is null ? modelo.Etapas : [.. modelo.Etapas.Where(e => e.Ordem < editada.Ordem)];

		return new EtapaFormPaginaViewModel(
			alvo.Setor,
			modelo.Id,
			modelo.Nome,
			form,
			etapaId,
			setores.IsSuccess ? [.. setores.Value.Items] : [],
			anteriores,
			AcessoAoRecursoDoSetor.Trilho(alvo.Setor, alvo.Resolucao));
	}
}
