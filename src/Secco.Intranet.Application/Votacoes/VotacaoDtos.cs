namespace Secco.Intranet.Application.Votacoes;

/// <summary>Quem vota.</summary>
/// <param name="UsuarioId">Identificador do usuário.</param>
/// <param name="Nome">Nome de exibição, guardado só na votação aberta.</param>
/// <param name="SlugsComLeitura">Slugs dos setores que o usuário lê.</param>
/// <param name="ModoAberto">Modo aberto de DEV: vê e vota em tudo.</param>
public sealed record Eleitor(Guid UsuarioId, string Nome, IReadOnlyList<string> SlugsComLeitura, bool ModoAberto);

/// <summary>Quem organiza votações (encerrar, mudar prazo, ver o resultado).</summary>
/// <param name="SlugsComEscrita">Slugs dos setores em que o usuário escreve.</param>
/// <param name="EhAdministrador">Administrador da intranet: organiza todas.</param>
public sealed record Organizador(IReadOnlySet<string> SlugsComEscrita, bool EhAdministrador);

/// <summary>Pedido de voto.</summary>
/// <param name="PublicacaoId">Publicação da votação.</param>
/// <param name="Opcoes">Ids das opções escolhidas.</param>
/// <param name="Eleitor">Quem vota.</param>
public sealed record VotarCommand(Guid PublicacaoId, IReadOnlySet<Guid> Opcoes, Eleitor Eleitor);

/// <summary>Opção como o Mural a mostra.</summary>
/// <param name="Id">Identificador da opção.</param>
/// <param name="Texto">Texto da opção.</param>
/// <param name="Votos">Contagem; nula quando o leitor não pode ver (aberta: antes de votar e de encerrar; secreta: sempre).</param>
public sealed record OpcaoNoMuralDto(Guid Id, string Texto, int? Votos);

/// <summary>Votação como o Mural a mostra para um leitor.</summary>
/// <param name="PublicacaoId">Publicação da votação.</param>
/// <param name="Secreta">Se a escolha é secreta.</param>
/// <param name="MultiplaEscolha">Se aceita mais de uma opção por pessoa.</param>
/// <param name="EncerraEm">Prazo, se houver.</param>
/// <param name="Encerrada">Se já encerrou (prazo vencido ou ordem manual).</param>
/// <param name="PodeVotar">Se o leitor ainda pode votar (ou trocar o voto, na aberta).</param>
/// <param name="JaVotou">Se o leitor já votou.</param>
/// <param name="MinhasOpcoes">Opções do leitor; vazio na secreta (a escolha não é guardada).</param>
/// <param name="Participantes">Quantas pessoas votaram.</param>
/// <param name="Opcoes">Opções, em ordem.</param>
public sealed record VotacaoNoMuralDto(
	Guid PublicacaoId,
	bool Secreta,
	bool MultiplaEscolha,
	DateTimeOffset? EncerraEm,
	bool Encerrada,
	bool PodeVotar,
	bool JaVotou,
	IReadOnlySet<Guid> MinhasOpcoes,
	int Participantes,
	IReadOnlyList<OpcaoNoMuralDto> Opcoes);

/// <summary>Opção no resultado de quem organiza.</summary>
/// <param name="Id">Identificador da opção.</param>
/// <param name="Texto">Texto da opção.</param>
/// <param name="Votos">Contagem de votos.</param>
/// <param name="QuemVotou">Nomes de quem votou na opção; nulo na votação secreta.</param>
public sealed record OpcaoDoResultadoDto(Guid Id, string Texto, int Votos, IReadOnlyList<string>? QuemVotou);

/// <summary>Resultado completo de uma votação, para quem organiza.</summary>
/// <param name="PublicacaoId">Publicação da votação.</param>
/// <param name="Pergunta">Título da publicação.</param>
/// <param name="SetorSlug">Slug do setor dono.</param>
/// <param name="Secreta">Se a escolha é secreta.</param>
/// <param name="MultiplaEscolha">Se aceita mais de uma opção por pessoa.</param>
/// <param name="EncerraEm">Prazo, se houver.</param>
/// <param name="Encerrada">Se já encerrou.</param>
/// <param name="Participantes">Quantas pessoas votaram.</param>
/// <param name="Opcoes">Opções, em ordem.</param>
public sealed record ResultadoDaVotacaoDto(
	Guid PublicacaoId,
	string Pergunta,
	string SetorSlug,
	bool Secreta,
	bool MultiplaEscolha,
	DateTimeOffset? EncerraEm,
	bool Encerrada,
	int Participantes,
	IReadOnlyList<OpcaoDoResultadoDto> Opcoes);
