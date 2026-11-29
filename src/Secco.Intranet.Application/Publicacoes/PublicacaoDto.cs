using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;

namespace Secco.Intranet.Application.Publicacoes;

/// <summary>
/// Representação de leitura. <paramref name="Corpo"/> é Markdown cru: a conversão para HTML
/// é apresentação e acontece na Web.
/// </summary>
/// <param name="Id">Identificador.</param>
/// <param name="Titulo">Título.</param>
/// <param name="Corpo">Corpo em Markdown.</param>
/// <param name="Tipo">Natureza.</param>
/// <param name="Visibilidade">Quem enxerga.</param>
/// <param name="Prioridade">Urgência.</param>
/// <param name="PublicadoEm">Entrada no ar.</param>
/// <param name="ExpiraEm">Saída do ar.</param>
/// <param name="Ativo">Se não foi arquivada.</param>
/// <param name="SetorId">Identificador do setor dono.</param>
/// <param name="SetorNome">Nome do setor dono.</param>
/// <param name="SetorSlug">Slug do setor dono.</param>
/// <param name="CriadoPor">Quem publicou.</param>
/// <param name="TemImagem">Se a publicação tem imagem.</param>
/// <param name="ImagemDescricao">Descrição da imagem para leitor de tela, quando informada.</param>
/// <remarks>
/// <see cref="SetoresDoPublico"/> e <see cref="VotacaoId"/> são propriedades de inicialização, não
/// parâmetros: o EF Core traduz a projeção do construtor e as coleções entram numa segunda consulta.
/// </remarks>
public sealed record PublicacaoDto(
	Guid Id,
	string Titulo,
	string Corpo,
	TipoPublicacao Tipo,
	Visibilidade Visibilidade,
	PrioridadePublicacao Prioridade,
	DateTimeOffset PublicadoEm,
	DateTimeOffset? ExpiraEm,
	bool Ativo,
	Guid SetorId,
	string SetorNome,
	string SetorSlug,
	string CriadoPor,
	bool TemImagem,
	string? ImagemDescricao)
{
	/// <summary>Setores do público; vazio fora de <see cref="Visibilidade.SetoresEscolhidos"/>.</summary>
	public IReadOnlyList<SetorDoPublicoDto> SetoresDoPublico { get; init; } = [];

	/// <summary>Identificador da votação, quando o tipo é <see cref="TipoPublicacao.Votacao"/>.</summary>
	public Guid? VotacaoId { get; init; }

	/// <summary>Se está no ar no instante informado — mesma regra do agregado.</summary>
	/// <param name="agora">Instante de referência.</param>
	public bool EstaNoAr(DateTimeOffset agora) =>
		Ativo && PublicadoEm <= agora && (ExpiraEm is null || ExpiraEm > agora);
}

/// <summary>Setor do público de uma publicação.</summary>
/// <param name="Id">Identificador do setor.</param>
/// <param name="Nome">Nome do setor.</param>
/// <param name="Slug">Slug do setor.</param>
public sealed record SetorDoPublicoDto(Guid Id, string Nome, string Slug);
