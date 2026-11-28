using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Application.Processos;

/// <summary>Arquivo enviado junto de uma ação. O fluxo é lido uma vez; o tipo real é apurado no servidor.</summary>
/// <param name="NomeDoArquivo">Nome original informado pelo cliente.</param>
/// <param name="TipoDeConteudo">Tipo declarado pelo cliente (ignorado: o tipo vale pela extensão e pela assinatura do arquivo).</param>
/// <param name="Tamanho">Tamanho declarado, em bytes.</param>
/// <param name="Conteudo">Conteúdo do arquivo.</param>
public sealed record AnexoEnviado(string NomeDoArquivo, string TipoDeConteudo, long Tamanho, Stream Conteudo);

/// <summary>Pedido de abertura de um caso.</summary>
/// <param name="ModeloId">Modelo de origem.</param>
/// <param name="Titulo">Título do caso.</param>
/// <param name="Descricao">Descrição opcional.</param>
/// <param name="Anexos">Arquivos enviados na abertura.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record AbrirCasoCommand(Guid ModeloId, string? Titulo, string? Descricao, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);

/// <summary>Pedido de conclusão de etapa.</summary>
/// <param name="CasoId">Caso da etapa.</param>
/// <param name="EtapaId">Etapa a concluir.</param>
/// <param name="Comentario">Comentário opcional da conclusão.</param>
/// <param name="Anexos">Arquivos enviados com a conclusão; ficam ligados à etapa.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record ConcluirEtapaCommand(Guid CasoId, Guid EtapaId, string? Comentario, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);

/// <summary>Pedido de marcar ou desmarcar um item do checklist.</summary>
/// <param name="CasoId">Caso da etapa.</param>
/// <param name="EtapaId">Etapa do item.</param>
/// <param name="Indice">Posição do item no checklist, a partir de 0.</param>
/// <param name="Marcado">Novo estado do item.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record MarcarItemCommand(Guid CasoId, Guid EtapaId, int Indice, bool Marcado, QuemAge Quem);

/// <summary>Pedido de cancelamento de caso.</summary>
/// <param name="CasoId">Caso a cancelar.</param>
/// <param name="Motivo">Motivo, obrigatório.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record CancelarCasoCommand(Guid CasoId, string? Motivo, QuemAge Quem);

/// <summary>Pedido de comentário num caso.</summary>
/// <param name="CasoId">Caso comentado.</param>
/// <param name="Texto">Texto do comentário, obrigatório.</param>
/// <param name="Anexos">Arquivos enviados com o comentário; ficam ligados ao caso, não a uma etapa.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record ComentarCasoCommand(Guid CasoId, string? Texto, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);

/// <summary>Anexo de caso como a interface o enxerga. Caminho e chave de cifragem nunca saem da Application.</summary>
public sealed record AnexoDto(
	Guid Id,
	Guid? EtapaId,
	string NomeDoArquivo,
	string TipoDeConteudo,
	long Tamanho,
	string EnviadoPorNome,
	DateTimeOffset EnviadoEm);

/// <summary>Item de checklist de uma etapa de caso.</summary>
public sealed record ItemDoCasoDto(int Indice, string Texto, bool Marcado, string? MarcadoPorNome, DateTimeOffset? MarcadoEm);

/// <summary>
/// Etapa de caso como a interface a enxerga. <c>Instrucoes</c> vai em markdown, renderizado na Web;
/// <c>Atrasada</c> indica etapa aberta que passou do dia do vencimento; <c>Anexos</c> são os arquivos enviados
/// na conclusão; <c>PodeAgir</c> indica que a pessoa pode marcar itens e concluir a etapa agora.
/// </summary>
public sealed record EtapaDoCasoDto(
	Guid Id,
	int Ordem,
	string Nome,
	Guid SetorResponsavelId,
	string NomeDoSetor,
	int PrazoEmDias,
	string? Instrucoes,
	EstadoDaEtapa Estado,
	DateTimeOffset? AbertaEm,
	DateOnly? VenceEm,
	bool Atrasada,
	string? ConcluidaPorNome,
	DateTimeOffset? ConcluidaEm,
	string? ComentarioDaConclusao,
	IReadOnlyList<Guid> Dependencias,
	IReadOnlyList<ItemDoCasoDto> Itens,
	IReadOnlyList<AnexoDto> Anexos,
	bool PodeAgir);

/// <summary>Comentário de caso.</summary>
public sealed record ComentarioDoCasoDto(Guid Id, string AutorNome, string Texto, DateTimeOffset Em);

/// <summary>
/// Tudo o que a página de um caso mostra. <c>Etapas</c> vêm na ordem do caso e <c>Comentarios</c> do mais antigo para o
/// mais novo; <c>Anexos</c> são só os que não estão ligados a uma etapa (os da etapa ficam em
/// <see cref="EtapaDoCasoDto.Anexos"/>); <c>PodeCancelar</c> e <c>PodeComentar</c> dizem o que a pessoa pode fazer agora.
/// </summary>
public sealed record CasoDto(
	Guid Id,
	Guid ModeloId,
	Guid SetorDonoId,
	string NomeDoModelo,
	string Titulo,
	string? Descricao,
	string AbertoPorNome,
	DateTimeOffset AbertoEm,
	EstadoDoCaso Estado,
	DateTimeOffset? TerminadoEm,
	string? MotivoDoCancelamento,
	IReadOnlyList<EtapaDoCasoDto> Etapas,
	IReadOnlyList<ComentarioDoCasoDto> Comentarios,
	IReadOnlyList<AnexoDto> Anexos,
	bool PodeCancelar,
	bool PodeComentar);

/// <summary>Etapa aberta à espera dos setores da pessoa.</summary>
public sealed record EtapaPendenteDto(
	Guid CasoId,
	string TituloDoCaso,
	Guid EtapaId,
	string NomeDaEtapa,
	Guid SetorId,
	string NomeDoSetor,
	DateOnly VenceEm,
	bool Atrasada);

/// <summary>
/// Caso aberto pela pessoa, para a lista "Que eu abri": <c>EtapasConcluidas</c> de <c>TotalDeEtapas</c> e os nomes das
/// <c>EtapasAbertas</c> agora.
/// </summary>
public sealed record CasoResumoDto(
	Guid Id,
	string Titulo,
	string NomeDoModelo,
	EstadoDoCaso Estado,
	DateTimeOffset AbertoEm,
	DateTimeOffset? TerminadoEm,
	int EtapasConcluidas,
	int TotalDeEtapas,
	IReadOnlyList<string> EtapasAbertas);

/// <summary>Modelo que a pessoa pode abrir.</summary>
public sealed record ModeloParaAbrirDto(
	Guid ModeloId,
	Guid SetorId,
	string NomeDoSetor,
	string Nome,
	string? Descricao,
	int TotalDeEtapas);

/// <summary>Painel de processos: pendências, casos abertos pela pessoa e modelos que ela pode abrir.</summary>
/// <param name="ComOsMeusSetores">Etapas abertas dos setores em que a pessoa escreve: atrasadas primeiro.</param>
/// <param name="QueEuAbri">Casos abertos pela pessoa: em andamento e terminados há até 30 dias.</param>
/// <param name="ParaAbrir">Modelos ativos que a pessoa pode abrir, por setor e nome.</param>
public sealed record PainelDeProcessosDto(
	IReadOnlyList<EtapaPendenteDto> ComOsMeusSetores,
	IReadOnlyList<CasoResumoDto> QueEuAbri,
	IReadOnlyList<ModeloParaAbrirDto> ParaAbrir);
