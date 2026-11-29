using System.Text.Json;
using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Votacoes;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Publicacoes;

/// <summary>Pedido de edição.</summary>
/// <param name="PublicacaoId">Identificador da publicação.</param>
/// <param name="SetoresAdministrados">Setores que o usuário administra.</param>
/// <param name="ExigirVinculo">Quando <c>false</c>, dispensa a checagem.</param>
/// <param name="Titulo">Novo título.</param>
/// <param name="Corpo">Novo corpo em Markdown.</param>
/// <param name="Tipo">Nova natureza.</param>
/// <param name="Visibilidade">Nova visibilidade.</param>
/// <param name="Prioridade">Nova urgência.</param>
/// <param name="PublicadoEm">Nova entrada no ar.</param>
/// <param name="ExpiraEm">Nova expiração.</param>
/// <param name="Imagem">Imagem nova, ou nulo para manter a atual. O chamador fecha o fluxo.</param>
/// <param name="ImagemDescricao">
/// Descrição da imagem. Com imagem nova, vale para ela; sem, é aplicada à atual (se existir).
/// </param>
/// <param name="RemoverImagem">Tira a imagem atual. Ignorado quando há <paramref name="Imagem"/>.</param>
/// <param name="ImagensDoTexto">Arquivos das imagens novas do texto; o índice é o N de <c>nova-imagem:N</c>.</param>
/// <param name="SetoresDoPublico">Novo público; obrigatório (1 a 50) só com <see cref="Visibilidade.SetoresEscolhidos"/>, ignorado nas demais.</param>
/// <param name="Votacao">Dados da votação; obrigatório com o tipo <see cref="TipoPublicacao.Votacao"/>, ignorado nos demais.</param>
public sealed record EditarPublicacaoCommand(
	Guid PublicacaoId,
	IReadOnlySet<string> SetoresAdministrados,
	bool ExigirVinculo,
	string? Titulo,
	string? Corpo,
	TipoPublicacao Tipo,
	Visibilidade Visibilidade,
	PrioridadePublicacao Prioridade,
	DateTimeOffset PublicadoEm,
	DateTimeOffset? ExpiraEm,
	ImagemEnviada? Imagem = null,
	string? ImagemDescricao = null,
	bool RemoverImagem = false,
	IReadOnlyList<ImagemEnviada>? ImagensDoTexto = null,
	IReadOnlyList<Guid>? SetoresDoPublico = null,
	DadosDaVotacao? Votacao = null);

/// <summary>Altera conteúdo e agendamento de uma publicação existente.</summary>
/// <param name="repository">Persistência de publicações.</param>
/// <param name="limites">Limites de entrada do produto.</param>
/// <param name="trilha">Trilha de auditoria.</param>
/// <param name="imagens">Processamento da imagem enviada.</param>
/// <param name="arquivos">Armazenamento cifrado.</param>
/// <param name="imagensNoTexto">Persistência das imagens no texto.</param>
/// <param name="logger">Log.</param>
/// <param name="setorRepository">Consulta de setores.</param>
/// <param name="votacoes">Persistência das votações.</param>
/// <param name="tempo">Relógio.</param>
public sealed class EditarPublicacaoHandler(
	IPublicacaoRepository repository,
	IntranetOptions limites,
	ITrilhaDeAuditoria trilha,
	IProcessadorDeImagem imagens,
	IArquivoStore arquivos,
	IImagemNoTextoRepository imagensNoTexto,
	ILogger<EditarPublicacaoHandler> logger,
	ISetorRepository setorRepository,
	IVotacaoRepository votacoes,
	TimeProvider tempo)
{
	private sealed record AjusteDaVotacao(Votacao? Nova, Votacao? Remover, Guid? VotacaoId);

	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<PublicacaoDto>> HandleAsync(
		EditarPublicacaoCommand command,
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

		var encontrada = await repository.GetByIdAsync(command.PublicacaoId, cancellationToken).ConfigureAwait(false);

		if (encontrada is null
			|| (command.ExigirVinculo && !command.SetoresAdministrados.Contains(encontrada.SetorSlug)))
		{
			return IntranetErrors.Publicacoes.NotFound;
		}

		var publicacao = encontrada.Publicacao;

		var publico = await ValidacaoDePublicacao
			.ResolverSetoresDoPublicoAsync(command.Visibilidade, command.SetoresDoPublico, setorRepository, cancellationToken)
			.ConfigureAwait(false);

		if (publico.IsFailure)
		{
			return publico.Error;
		}

		var idsDoPublico = publico.Value.Select(s => s.Id).ToList();

		var ajuste = await AjustarVotacaoAsync(publicacao, command, cancellationToken).ConfigureAwait(false);

		if (ajuste.IsFailure)
		{
			return ajuste.Error;
		}

		var existentes = await imagensNoTexto
			.ListarDaPublicacaoAsync(publicacao.Id, cancellationToken)
			.ConfigureAwait(false);

		var analise = ImagensDoCorpo.Analisar(
			command.Corpo, publicacao.Id, existentes.Select(i => i.Id).ToHashSet(), command.ImagensDoTexto?.Count ?? 0);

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
				analise.Value, publicacao.Id, command.ImagensDoTexto, imagens, arquivos, logger, cancellationToken)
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

		var obsoletas = existentes.Where(i => !analise.Value.Existentes.Contains(i.Id)).ToList();

		var (anterior, acao, gravou) = await ImagemDaPublicacao
			.PersistirOuDescartarAsync(
				async () =>
				{
					publicacao.Editar(
						command.Titulo!, preparado.Value.Corpo, command.Tipo, command.Visibilidade,
						command.Prioridade, command.PublicadoEm, command.ExpiraEm, idsDoPublico);

					string? removida = null;
					var resultado = "manter";

					if (gravada is not null)
					{
						removida = publicacao.DefinirImagem(gravada.CaminhoRelativo, gravada.ChaveEmbrulhada, command.ImagemDescricao);
						resultado = "trocar";
					}
					else if (command.RemoverImagem)
					{
						removida = publicacao.RemoverImagem();
						resultado = removida is null ? "manter" : "remover";
					}
					else if (publicacao.TemImagem && command.ImagemDescricao is not null)
					{
						publicacao.DescreverImagem(command.ImagemDescricao);
					}

					foreach (var imagem in preparado.Value.Novas)
					{
						imagensNoTexto.Adicionar(imagem);
					}

					foreach (var imagem in obsoletas)
					{
						imagensNoTexto.Remover(imagem);
					}

					if (ajuste.Value.Nova is not null)
					{
						votacoes.Adicionar(ajuste.Value.Nova);
					}

					if (ajuste.Value.Remover is not null)
					{
						votacoes.Remover(ajuste.Value.Remover);
					}

					// Um voto pode ter entrado entre a leitura e a gravação: a versão da votação recusa a edição.
					var gravado = await repository.TentarGravarAsync(cancellationToken).ConfigureAwait(false);

					return (removida, resultado, gravado);
				},
				caminhosNovos,
				arquivos,
				logger)
			.ConfigureAwait(false);

		if (!gravou)
		{
			foreach (var caminho in caminhosNovos)
			{
				await ImagemDaPublicacao.ApagarAsync(caminho, arquivos, logger, CancellationToken.None).ConfigureAwait(false);
			}

			return IntranetErrors.Votacoes.MudouDuranteAEdicao;
		}

		await ImagemDaPublicacao.ApagarAsync(anterior, arquivos, logger, cancellationToken).ConfigureAwait(false);

		foreach (var imagem in obsoletas)
		{
			await ImagemDaPublicacao.ApagarAsync(imagem.CaminhoRelativo, arquivos, logger, cancellationToken).ConfigureAwait(false);
		}

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.MuralEditar,
					RecursosDeAuditoria.Publicacao,
					encontrada.Publicacao.Id.ToString(),
					JsonSerializer.Serialize(new
					{
						titulo = encontrada.Publicacao.Titulo,
						tipo = encontrada.Publicacao.Tipo.ToString(),
						visibilidade = encontrada.Publicacao.Visibilidade.ToString(),
						prioridade = encontrada.Publicacao.Prioridade.ToString(),
						setor = encontrada.SetorSlug,
						imagem = publicacao.TemImagem,
						imagemAcao = acao,
						imagensNoTexto = analise.Value.Existentes.Count + preparado.Value.Novas.Count,
					})),
				cancellationToken)
			.ConfigureAwait(false);

		return Projecao.De(encontrada with
		{
			SetoresDoPublico = [.. publico.Value.Select(s => new SetorDoPublicoDto(s.Id, s.Nome, s.Slug))],
			VotacaoId = ajuste.Value.VotacaoId,
		});
	}

	/// <summary>
	/// Aplica à votação o que a edição pede, sem gravar. Com votos, só o prazo muda; o tipo (aberta ou
	/// secreta) nunca muda depois de criada; sem votos, opções e escolha múltipla também podem mudar.
	/// </summary>
	private async Task<Result<AjusteDaVotacao>> AjustarVotacaoAsync(
		Publicacao publicacao,
		EditarPublicacaoCommand command,
		CancellationToken cancellationToken)
	{
		var eraVotacao = publicacao.Tipo == TipoPublicacao.Votacao;
		var seraVotacao = command.Tipo == TipoPublicacao.Votacao;

		if (!eraVotacao && !seraVotacao)
		{
			return new AjusteDaVotacao(null, null, null);
		}

		var atual = eraVotacao
			? await votacoes.GetPorPublicacaoAsync(publicacao.Id, cancellationToken).ConfigureAwait(false)
			: null;

		if (!seraVotacao)
		{
			if (atual is null)
			{
				return new AjusteDaVotacao(null, null, null);
			}

			// Sem votos a votação sai junto; com votos, trocar o tipo apagaria o que as pessoas votaram.
			return atual.TemVotos
				? IntranetErrors.Votacoes.JaTemVotos
				: new AjusteDaVotacao(null, atual, null);
		}

		var dados = command.Votacao;

		if (dados is null)
		{
			return IntranetErrors.Publicacoes.VotacaoSemOpcoes;
		}

		try
		{
			if (atual is null)
			{
				var nova = new Votacao(
					publicacao.Id, dados.Opcoes, dados.Secreta, dados.MultiplaEscolha, dados.EncerraEm, tempo.GetUtcNow());

				return new AjusteDaVotacao(nova, null, nova.Id);
			}

			if (atual.Secreta != dados.Secreta)
			{
				return IntranetErrors.Votacoes.TipoNaoMuda;
			}

			var opcoesMudaram = !atual.Opcoes.Select(o => o.Texto)
				.SequenceEqual(dados.Opcoes.Select(o => o?.Trim() ?? string.Empty), StringComparer.Ordinal);

			if (opcoesMudaram || atual.MultiplaEscolha != dados.MultiplaEscolha)
			{
				if (atual.TemVotos)
				{
					return IntranetErrors.Votacoes.JaTemVotos;
				}

				atual.TrocarOpcoes(dados.Opcoes, dados.MultiplaEscolha);
			}

			if (atual.EncerraEm != dados.EncerraEm)
			{
				atual.MudarPrazo(dados.EncerraEm, tempo.GetUtcNow());
			}

			return new AjusteDaVotacao(null, null, atual.Id);
		}
		catch (DomainInvariantException ex)
		{
			return IntranetErrors.Publicacoes.VotacaoInvalida(ex.Message);
		}
	}
}
