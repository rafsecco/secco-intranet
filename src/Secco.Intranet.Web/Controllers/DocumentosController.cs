using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Web.Navigation;
using Secco.Intranet.Web.PreVisualizacao;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Web.Controllers;

/// <summary>
/// Entrega de documentos. É o <b>único</b> caminho até o conteúdo: os arquivos não são
/// servidos como conteúdo estático nem têm endereço adivinhável, porque a visibilidade
/// (setor ou empresa) precisa ser avaliada a cada leitura.
/// </summary>
/// <param name="handler">Caso de uso de download.</param>
/// <param name="configuration">Configuração do host, para saber se a autenticação está ativa.</param>
/// <param name="environment">Ambiente de hospedagem — o modo aberto só vale em Development (ADR-0020).</param>
/// <param name="searchSetores">Busca de setores, para saber o universo de slugs a checar.</param>
/// <param name="permissoesDeSetor">Em quais setores o usuário tem leitura (ADR-0021).</param>
/// <param name="acessoABiblioteca">Em quais bibliotecas o usuário tem leitura.</param>
/// <param name="logger">Registro de falhas na entrega do conteúdo.</param>
[Route("documentos")]
public sealed class DocumentosController(
	BaixarDocumentoHandler handler,
	IConfiguration configuration,
	IWebHostEnvironment environment,
	SearchSetoresHandler searchSetores,
	IPermissoesDeSetor permissoesDeSetor,
	AcessoABiblioteca acessoABiblioteca,
	ILogger<DocumentosController> logger) : Controller
{
	private const int LimiteSetoresConsultados = 200;

	/// <summary>Entrega o conteúdo decifrado de um documento.</summary>
	/// <param name="id">Identificador do documento.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	[HttpGet("{id:guid}/download")]
	[BloqueadoNaPreVisualizacao]
	public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken = default)
	{
		var query = new BaixarDocumentoQuery(
			id,
			await DonosComLeituraAsync(cancellationToken).ConfigureAwait(false),
			ExigirVinculo: !AcessoAdministrativo.ModoAbertoDeDev(environment, configuration));

		var resultado = await handler.HandleAsync(query, cancellationToken).ConfigureAwait(false);

		if (resultado.IsFailure)
		{
			return NotFound();
		}

		var documento = resultado.Value;

		// FileNameStar usa RFC 5987, que preserva acento no nome do arquivo baixado.
		var disposicao = new ContentDispositionHeaderValue("attachment")
		{
			FileNameStar = documento.NomeArquivo,
		};

		Response.Headers.ContentDisposition = disposicao.ToString();
		Response.Headers.XContentTypeOptions = "nosniff";
		Response.Headers.CacheControl = "private, no-store";
		Response.ContentType = documento.ContentType;
		Response.ContentLength = documento.Tamanho;

		try
		{
			await documento.EscreverConteudo(Response.Body, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception falha) when (falha is not OperationCanceledException && Response.HasStarted)
		{
			// Blocos anteriores já foram enviados com o Content-Length do conteúdo íntegro: a única
			// resposta honesta é derrubar a conexão, para o cliente não tomar o corpo parcial por completo.
			// Se nada saiu ainda (arquivo ausente, cabeçalho inválido), a exceção segue e vira erro 500.
			// Só o tipo da exceção: a mensagem de falhas de I/O costuma trazer o caminho absoluto.
			logger.LogError("Falha ao entregar o documento {DocumentoId}; a conexão foi abortada ({TipoDaFalha}).", id, falha.GetType().Name);

			HttpContext.Abort();
		}

		return new EmptyResult();
	}

	/// <summary>
	/// Setores em que o usuário tem leitura — vazio só no modo aberto de DEV local (Development
	/// sem autenticação configurada), quando o handler ignora o filtro por completo
	/// (<c>ExigirVinculo: false</c>). Fora do Development a lista vem sempre da permissão real.
	/// </summary>
	private async Task<IReadOnlySet<ReferenciaDeDono>> DonosComLeituraAsync(CancellationToken cancellationToken)
	{
		if (AcessoAdministrativo.ModoAbertoDeDev(environment, configuration))
		{
			return new HashSet<ReferenciaDeDono>();
		}

		var setores = await searchSetores
			.HandleAsync(new SetorSearchCriteria(ApenasAtivos: true, Page: new PageRequest(1, LimiteSetoresConsultados)), cancellationToken)
			.ConfigureAwait(false);

		if (setores.IsFailure)
		{
			return new HashSet<ReferenciaDeDono>();
		}

		var slugs = setores.Value.Items.Select(s => s.Slug).ToList();

		var comLeitura = await permissoesDeSetor
			.SlugsComPermissaoAsync(User, "read", slugs, cancellationToken)
			.ConfigureAwait(false);

		var donos = comLeitura.Select(ReferenciaDeDono.DoSetor).ToHashSet();
		donos.UnionWith(await acessoABiblioteca.DonosComLeituraAsync(User, cancellationToken).ConfigureAwait(false));

		return donos;
	}
}
