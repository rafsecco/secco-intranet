using Microsoft.AspNetCore.Html;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain.Publicacoes;
using Secco.SharedKernel.Pagination;

namespace Secco.Intranet.Web.Models.Mural;

/// <summary>Uma publicação pronta para exibição, com o corpo já renderizado.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Titulo">Título.</param>
/// <param name="Corpo">Corpo em HTML, renderizado a partir do Markdown; nulo quando o texto está vazio.</param>
/// <param name="Tipo">Natureza.</param>
/// <param name="Prioridade">Urgência.</param>
/// <param name="PublicadoEm">Entrada no ar.</param>
/// <param name="SetorNome">Nome do setor autor.</param>
/// <param name="SetorSlug">Slug do setor autor.</param>
/// <param name="ImagemUrl">Endereço da imagem; nulo quando a publicação não tem.</param>
/// <param name="ImagemDescricao">Descrição da imagem para leitor de tela.</param>
/// <param name="Votacao">A votação como o leitor a vê; nula quando a publicação não é votação (ou o leitor não é identificado).</param>
/// <param name="PodeOrganizar">Se o leitor organiza a votação (vê o resultado, encerra, muda o prazo).</param>
public sealed record PublicacaoViewModel(
	Guid Id,
	string Titulo,
	IHtmlContent? Corpo,
	TipoPublicacao Tipo,
	PrioridadePublicacao Prioridade,
	DateTimeOffset PublicadoEm,
	string SetorNome,
	string SetorSlug,
	string? ImagemUrl = null,
	string? ImagemDescricao = null,
	VotacaoNoMuralDto? Votacao = null,
	bool PodeOrganizar = false);

/// <summary>A parte do cartão de votação que muda depois do voto (prazo, contagem, formulário ou "registrado").</summary>
/// <param name="PublicacaoId">Publicação da votação.</param>
/// <param name="Votacao">Estado da votação para quem vê.</param>
/// <param name="Retorno">Caminho local para onde o formulário volta sem JavaScript.</param>
/// <param name="Mensagem">Confirmação mostrada depois do voto em segundo plano.</param>
public sealed record VotacaoEstadoViewModel(Guid PublicacaoId, VotacaoNoMuralDto Votacao, string Retorno, string? Mensagem = null);

/// <summary>Modelo do bloco de votação de um cartão do Mural ou da página da publicação.</summary>
/// <param name="PublicacaoId">Publicação da votação.</param>
/// <param name="Votacao">A votação como o leitor a vê.</param>
/// <param name="Corpo">Texto da publicação, desenhado dentro do bloco; nulo quando a página já o mostra.</param>
/// <param name="PodeOrganizar">Se o leitor organiza a votação.</param>
/// <param name="Retorno">Caminho local (com a consulta) para onde o voto volta.</param>
public sealed record VotacaoNoCartaoViewModel(
	Guid PublicacaoId,
	VotacaoNoMuralDto Votacao,
	IHtmlContent? Corpo,
	bool PodeOrganizar,
	string Retorno);

/// <summary>Modelo da página do mural.</summary>
/// <param name="Pagina">Página de publicações.</param>
/// <param name="Filtro">Tipo selecionado; nulo é todos.</param>
public sealed record MuralViewModel(PagedResult<PublicacaoViewModel> Pagina, TipoPublicacao? Filtro);

/// <summary>Modelo da página de uma publicação.</summary>
/// <param name="Publicacao">A publicação, com o corpo já renderizado.</param>
/// <param name="Entrega">
/// Resumo da entrega dos avisos, só para quem administra o setor. Nulo quando o usuário não
/// administra, quando não há Hub configurado, ou quando a consulta falhou.
/// </param>
public sealed record PublicacaoDetalheViewModel(
	PublicacaoViewModel Publicacao,
	ResumoDeEntrega? Entrega);
