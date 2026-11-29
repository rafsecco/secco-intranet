using System.Text.Json;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Votacoes;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Publicacoes;

/// <summary>Comando de publicação.</summary>
/// <param name="SetorSlug">Slug do setor dono.</param>
/// <param name="Titulo">Título.</param>
/// <param name="Corpo">Corpo em Markdown; opcional.</param>
/// <param name="Tipo">Natureza.</param>
/// <param name="Visibilidade">Quem enxerga.</param>
/// <param name="Prioridade">Urgência.</param>
/// <param name="PublicadoEm">Entrada no ar.</param>
/// <param name="ExpiraEm">Expiração.</param>
/// <param name="CriadoPor">Quem publica, como aparece na tela.</param>
/// <param name="CriadoPorId">
/// Identificador de quem publica, para excluí-lo do próprio aviso. Não é persistido: casar
/// nome de exibição com usuário seria frágil, e guardar o id exigiria migration sem uso —
/// edição não re-notifica.
/// </param>
/// <param name="Imagem">Imagem enviada, ou nulo. O chamador fecha o fluxo.</param>
/// <param name="ImagemDescricao">Descrição da imagem; sem imagem, é ignorada.</param>
/// <param name="ImagensDoTexto">Arquivos das imagens do texto; o índice é o N de <c>nova-imagem:N</c>.</param>
/// <param name="SetoresDoPublico">Setores do público; obrigatório (1 a 50) só com <see cref="Visibilidade.SetoresEscolhidos"/>, ignorado nas demais.</param>
/// <param name="Votacao">Dados da votação; obrigatório com o tipo <see cref="TipoPublicacao.Votacao"/>, ignorado nos demais.</param>
public sealed record PublicarPublicacaoCommand(
	string? SetorSlug,
	string? Titulo,
	string? Corpo,
	TipoPublicacao Tipo,
	Visibilidade Visibilidade,
	PrioridadePublicacao Prioridade,
	DateTimeOffset PublicadoEm,
	DateTimeOffset? ExpiraEm,
	string CriadoPor,
	Guid? CriadoPorId = null,
	ImagemEnviada? Imagem = null,
	string? ImagemDescricao = null,
	IReadOnlyList<ImagemEnviada>? ImagensDoTexto = null,
	IReadOnlyList<Guid>? SetoresDoPublico = null,
	DadosDaVotacao? Votacao = null);

/// <summary>Dados da votação que acompanha uma publicação do tipo Votação.</summary>
/// <param name="Opcoes">Textos das opções, de 2 a 10.</param>
/// <param name="Secreta">Se a escolha de cada pessoa é guardada em segredo; não muda depois de criada.</param>
/// <param name="MultiplaEscolha">Se cada pessoa pode escolher mais de uma opção.</param>
/// <param name="EncerraEm">Prazo; nulo não encerra sozinha.</param>
public sealed record DadosDaVotacao(
	IReadOnlyList<string> Opcoes,
	bool Secreta,
	bool MultiplaEscolha,
	DateTimeOffset? EncerraEm);

/// <summary>A publicação criada e o que aconteceu com o aviso dela.</summary>
/// <param name="Publicacao">A publicação persistida.</param>
/// <param name="Notificacao">Relatório do aviso.</param>
public sealed record PublicacaoPublicadaDto(PublicacaoDto Publicacao, RelatorioDeNotificacao Notificacao);

/// <summary>
/// Cria uma publicação no setor informado e avisa quem pode vê-la. Notificar nunca derruba
/// publicar: a publicação é o que o usuário pediu, o aviso é consequência.
/// </summary>
/// <param name="repository">Persistência de publicações.</param>
/// <param name="setorRepository">Consulta de setores.</param>
/// <param name="limites">Limites de entrada do produto.</param>
/// <param name="diretorio">Cadastro de usuários do tenant.</param>
/// <param name="notificador">Envio de avisos.</param>
/// <param name="notificacaoOptions">Configuração do aviso.</param>
/// <param name="trilha">Trilha de auditoria.</param>
/// <param name="imagens">Processamento da imagem enviada.</param>
/// <param name="arquivos">Armazenamento cifrado.</param>
/// <param name="imagensNoTexto">Persistência das imagens no texto.</param>
/// <param name="logger">Log.</param>
/// <param name="votacoes">Persistência das votações.</param>
/// <param name="tempo">Relógio.</param>
public sealed class PublicarPublicacaoHandler(
	IPublicacaoRepository repository,
	ISetorRepository setorRepository,
	IntranetOptions limites,
	IDiretorioDeUsuarios diretorio,
	INotificadorDeMensagens notificador,
	NotificacaoOptions notificacaoOptions,
	ITrilhaDeAuditoria trilha,
	IProcessadorDeImagem imagens,
	IArquivoStore arquivos,
	IImagemNoTextoRepository imagensNoTexto,
	ILogger<PublicarPublicacaoHandler> logger,
	IVotacaoRepository votacoes,
	TimeProvider tempo)
{
	private static readonly MarkdownPipeline PipelineDeTexto = new MarkdownPipelineBuilder()
		.DisableHtml()
		.UsePipeTables()
		.UseEmphasisExtras(EmphasisExtraOptions.Inserted)
		.Build();

	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Comando.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<PublicacaoPublicadaDto>> HandleAsync(
		PublicarPublicacaoCommand command,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		var erro = ValidacaoDePublicacao.Validar(
			command.Titulo, command.Corpo, command.PublicadoEm, command.ExpiraEm, limites.MaxNameLength);

		if (erro is not null)
		{
			return erro;
		}

		erro = ImagemDaPublicacao.ValidarDescricao(command.ImagemDescricao);

		if (erro is not null)
		{
			return erro;
		}

		if (string.IsNullOrWhiteSpace(command.SetorSlug))
		{
			return IntranetErrors.Setores.NotFound;
		}

		var setor = await setorRepository.GetBySlugAsync(command.SetorSlug, cancellationToken).ConfigureAwait(false);

		if (setor is null || !setor.Ativo)
		{
			return IntranetErrors.Setores.NotFound;
		}

		var publico = await ValidacaoDePublicacao
			.ResolverSetoresDoPublicoAsync(command.Visibilidade, command.SetoresDoPublico, setorRepository, cancellationToken)
			.ConfigureAwait(false);

		if (publico.IsFailure)
		{
			return publico.Error;
		}

		var idsDoPublico = publico.Value.Select(s => s.Id).ToList();

		var nova = new Publicacao(
			setor.Id, command.Titulo!, command.Corpo, command.Tipo, command.Visibilidade,
			command.Prioridade, command.PublicadoEm, command.ExpiraEm, command.CriadoPor, idsDoPublico);

		Votacao? votacao = null;

		if (command.Tipo == TipoPublicacao.Votacao)
		{
			if (command.Votacao is null)
			{
				return IntranetErrors.Publicacoes.VotacaoSemOpcoes;
			}

			try
			{
				votacao = new Votacao(
					nova.Id, command.Votacao.Opcoes, command.Votacao.Secreta, command.Votacao.MultiplaEscolha,
					command.Votacao.EncerraEm, tempo.GetUtcNow());
			}
			catch (DomainInvariantException ex)
			{
				return IntranetErrors.Publicacoes.VotacaoInvalida(ex.Message);
			}
		}

		var analise = ImagensDoCorpo.Analisar(
			command.Corpo, nova.Id, new HashSet<Guid>(), command.ImagensDoTexto?.Count ?? 0);

		if (analise.IsFailure)
		{
			return analise.Error;
		}

		ArquivoGravado? gravada = null;

		if (command.Imagem is not null)
		{
			var gravacao = await ImagemDaPublicacao
				.GravarAsync(command.Imagem, imagens, arquivos, cancellationToken)
				.ConfigureAwait(false);

			if (gravacao.IsFailure)
			{
				return gravacao.Error;
			}

			gravada = gravacao.Value;
		}

		var preparado = await ImagensDoCorpo
			.GravarEReescreverAsync(
				analise.Value, nova.Id, command.ImagensDoTexto, imagens, arquivos, logger, cancellationToken)
			.ConfigureAwait(false);

		if (preparado.IsFailure)
		{
			await ImagemDaPublicacao
				.ApagarAsync(gravada?.CaminhoRelativo, arquivos, logger, CancellationToken.None)
				.ConfigureAwait(false);

			return preparado.Error;
		}

		var caminhosNovos = preparado.Value.Novas.Select(i => i.CaminhoRelativo).ToList();

		if (gravada is not null)
		{
			caminhosNovos.Add(gravada.CaminhoRelativo);
		}

		var publicacao = await ImagemDaPublicacao
			.PersistirOuDescartarAsync(
				async () =>
				{
					if (preparado.Value.Corpo != command.Corpo)
					{
						nova.Editar(
							command.Titulo!, preparado.Value.Corpo, command.Tipo, command.Visibilidade,
							command.Prioridade, command.PublicadoEm, command.ExpiraEm, idsDoPublico);
					}

					if (gravada is not null)
					{
						nova.DefinirImagem(gravada.CaminhoRelativo, gravada.ChaveEmbrulhada, command.ImagemDescricao);
					}

					// As imagens entram no contexto antes do AddAsync, que salva: publicação e imagens
					// gravam num SaveChanges só, e a falha não deixa aviso apontando para linha ausente.
					foreach (var imagem in preparado.Value.Novas)
					{
						imagensNoTexto.Adicionar(imagem);
					}

					// A votação entra no contexto antes do AddAsync, que salva: publicação e votação
					// gravam num SaveChanges só, e não sobra publicação de votação sem votação.
					if (votacao is not null)
					{
						votacoes.Adicionar(votacao);
					}

					await repository.AddAsync(nova, cancellationToken).ConfigureAwait(false);

					return nova;
				},
				caminhosNovos,
				arquivos,
				logger)
			.ConfigureAwait(false);

		var dto = Projecao.De(new PublicacaoComSetor(
			publicacao,
			setor.Nome,
			setor.Slug,
			[.. publico.Value.Select(s => new SetorDoPublicoDto(s.Id, s.Nome, s.Slug))],
			votacao?.Id));

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.MuralPublicar,
					RecursosDeAuditoria.Publicacao,
					dto.Id.ToString(),
					JsonSerializer.Serialize(new
					{
						titulo = dto.Titulo,
						tipo = dto.Tipo.ToString(),
						visibilidade = dto.Visibilidade.ToString(),
						prioridade = dto.Prioridade.ToString(),
						setor = dto.SetorSlug,
						imagem = dto.TemImagem,
						imagensNoTexto = preparado.Value.Novas.Count,
					})),
				cancellationToken)
			.ConfigureAwait(false);

		var relatorio = await AvisarAsync(dto, command.CriadoPorId, cancellationToken).ConfigureAwait(false);

		return new PublicacaoPublicadaDto(dto, relatorio);
	}

	private async Task<RelatorioDeNotificacao> AvisarAsync(
		PublicacaoDto publicacao,
		Guid? autorId,
		CancellationToken cancellationToken)
	{
		// Publicação agendada não sai sem aviso, e o aviso não sai antes da hora: o Hub
		// entrega no instante pedido, segurando e-mail E item do sino (secco-platform#24).
		var programadaPara = publicacao.PublicadoEm > DateTimeOffset.UtcNow
			? publicacao.PublicadoEm
			: (DateTimeOffset?)null;

		var canais = CanaisDaPrioridade.De(publicacao.Prioridade);
		var usuarios = await diretorio.ListarDoTenantAtualAsync(cancellationToken).ConfigureAwait(false);

		var destinatarios = AvisoDePublicacao.Destinatarios(
			usuarios,
			publicacao.Visibilidade,
			publicacao.SetorSlug,
			autorId,
			publicacao.SetoresDoPublico.Select(s => s.Slug).ToList());

		var (validos, semEmail) = AvisoDePublicacao.Particionar(destinatarios, canais);

		if (validos.Count == 0)
		{
			return new RelatorioDeNotificacao(0, semEmail, programadaPara, false);
		}

		var resumo = Resumir(publicacao.Corpo);
		var link = MontarLink(publicacao.Id);

		try
		{
			foreach (var bloco in AvisoDePublicacao.Fatiar(validos))
			{
				await notificador
					.EnviarLoteAsync(
						new MensagemParaEnviar(
							publicacao.Titulo, resumo, link, canais,
							AvisoDePublicacao.Origem, publicacao.Id.ToString(), bloco, programadaPara),
						cancellationToken)
					.ConfigureAwait(false);
			}
		}
		catch (NotificacaoIndisponivelException)
		{
			return RelatorioDeNotificacao.DeIndisponivel(semEmail);
		}

		return new RelatorioDeNotificacao(validos.Count, semEmail, programadaPara, false);
	}

	private string MontarLink(Guid publicacaoId)
	{
		var caminho = $"/publicacoes/{publicacaoId}";

		return string.IsNullOrWhiteSpace(notificacaoOptions.UrlBase)
			? caminho
			: $"{notificacaoOptions.UrlBase.TrimEnd('/')}{caminho}";
	}

	private string Resumir(string corpo)
	{
		// Texto puro: o Hub tem um Message só, servindo sino e e-mail, e markdown cru
		// apareceria literalmente no e-mail.
		var texto = Markdown.ToPlainText(corpo, PipelineDeTexto).Replace('\n', ' ').Trim();

		// O Hub recusa mensagem vazia: publicação só com imagem (ou sem texto) avisa com um convite.
		if (texto.Length == 0)
		{
			return ImagemDaPublicacao.ResumoPadrao;
		}

		return texto.Length <= notificacaoOptions.TamanhoDoResumo
			? texto
			: texto[..notificacaoOptions.TamanhoDoResumo].TrimEnd() + "…";
	}
}
