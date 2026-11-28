using System.Text.Json;
using Microsoft.Extensions.Logging;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Anexo já conferido (tamanho e tipo), pronto para ser gravado.</summary>
/// <param name="Origem">Arquivo enviado.</param>
/// <param name="NomeLimpo">Nome sem caminho.</param>
/// <param name="TipoApurado">Tipo apurado pela extensão e pela assinatura do arquivo.</param>
internal sealed record AnexoPreparado(AnexoEnviado Origem, string NomeLimpo, string TipoApurado);

/// <summary>Anexo conferido e já gravado no armazenamento, à espera de ser ligado ao caso.</summary>
/// <param name="Preparado">Anexo conferido.</param>
/// <param name="Arquivo">Onde ele foi gravado.</param>
internal sealed record AnexoGravado(AnexoPreparado Preparado, ArquivoGravado Arquivo);

/// <summary>Apoio comum dos casos de uso de caso de processo.</summary>
internal static class ApoioDeCasos
{
	/// <summary>Nome mostrado quando o setor responsável não existe mais.</summary>
	public const string SetorRemovido = "(setor removido)";

	/// <summary>Autoria de uma ação.</summary>
	public static Autor AutorDe(QuemAge quem) => new(quem.UsuarioId, quem.Nome);

	/// <summary>Indica se a pessoa abriu o caso.</summary>
	public static bool Abriu(CasoDeProcesso caso, QuemAge quem) => caso.AbertoPor.UsuarioId == quem.UsuarioId;

	/// <summary>Quem abriu, quem escreve no setor dono, quem escreve num setor responsável ou o administrador.</summary>
	public static bool PodeVer(CasoDeProcesso caso, QuemAge quem) =>
		Abriu(caso, quem) || quem.Escreve(caso.SetorDonoId) || caso.Etapas.Any(etapa => quem.Escreve(etapa.SetorResponsavelId));

	/// <summary>Quem abriu ou quem escreve no setor dono, enquanto o caso está em andamento.</summary>
	public static bool PodeCancelar(CasoDeProcesso caso, QuemAge quem) =>
		caso.Estado == EstadoDoCaso.EmAndamento && (Abriu(caso, quem) || quem.Escreve(caso.SetorDonoId));

	/// <summary>
	/// Quem escreve no setor responsável age na etapa; se o setor está inativo ou foi removido, só o
	/// administrador age.
	/// </summary>
	public static bool SetorDaEtapaAtende(EtapaDoCaso etapa, QuemAge quem, IReadOnlySet<Guid> setoresAtivos) =>
		setoresAtivos.Contains(etapa.SetorResponsavelId) ? quem.Escreve(etapa.SetorResponsavelId) : quem.EhAdministrador;

	/// <summary>Ids, entre os informados, de setores que existem e estão ativos.</summary>
	public static async Task<IReadOnlySet<Guid>> SetoresAtivosAsync(
		IEnumerable<Guid> ids, ISetorRepository setores, CancellationToken ct)
	{
		var ativos = new HashSet<Guid>();

		foreach (var id in ids.Distinct())
		{
			var setor = await setores.GetByIdAsync(id, ct).ConfigureAwait(false);

			if (setor is { Ativo: true })
			{
				ativos.Add(id);
			}
		}

		return ativos;
	}

	/// <summary>
	/// Localiza a etapa onde a pessoa vai agir e confere o que vale para marcar e concluir: ver o caso,
	/// ser do setor da etapa, caso em andamento e etapa aberta, nessa ordem.
	/// </summary>
	public static async Task<(EtapaDoCaso? Etapa, Error? Erro)> LocalizarEtapaParaAgirAsync(
		CasoDeProcesso? caso, Guid etapaId, QuemAge quem, ISetorRepository setores, CancellationToken ct)
	{
		if (caso is null || !PodeVer(caso, quem))
		{
			return (null, IntranetErrors.Processos.CasoNotFound);
		}

		var etapa = caso.Etapas.FirstOrDefault(e => e.Id == etapaId);

		if (etapa is null)
		{
			return (null, IntranetErrors.Processos.EtapaDoCasoNotFound);
		}

		var ativos = await SetoresAtivosAsync([etapa.SetorResponsavelId], setores, ct).ConfigureAwait(false);

		if (!SetorDaEtapaAtende(etapa, quem, ativos))
		{
			return (null, IntranetErrors.Processos.EtapaDeOutroSetor);
		}

		if (caso.Estado != EstadoDoCaso.EmAndamento)
		{
			return (null, IntranetErrors.Processos.CasoEncerrado);
		}

		if (etapa.Estado != EstadoDaEtapa.Aberta)
		{
			return (null, IntranetErrors.Processos.EtapaNaoAberta);
		}

		return (etapa, null);
	}

	/// <summary>Confere tamanho, conteúdo e tipo de todos os anexos antes de gravar qualquer um.</summary>
	public static async Task<Result<IReadOnlyList<AnexoPreparado>>> PrepararAnexosAsync(
		IReadOnlyList<AnexoEnviado>? anexos, DocumentoOptions opcoes, CancellationToken ct)
	{
		var preparados = new List<AnexoPreparado>();

		foreach (var anexo in anexos ?? [])
		{
			var tamanhoReal = anexo.Conteudo.CanSeek ? anexo.Conteudo.Length : anexo.Tamanho;

			if (anexo.Tamanho > opcoes.TamanhoMaximoBytes || tamanhoReal > opcoes.TamanhoMaximoBytes)
			{
				return Result.Failure<IReadOnlyList<AnexoPreparado>>(IntranetErrors.Processos.AnexoGrandeDemais(opcoes.TamanhoMaximoBytes));
			}

			if (tamanhoReal <= 0 || string.IsNullOrWhiteSpace(anexo.NomeDoArquivo))
			{
				return Result.Failure<IReadOnlyList<AnexoPreparado>>(IntranetErrors.Processos.AnexoNaoAceito);
			}

			// O tipo declarado pelo cliente não vale: quem envia controla esse cabeçalho.
			var tipo = await TiposDeArquivo
				.ApurarAsync(anexo.Conteudo, anexo.NomeDoArquivo, opcoes.ExtensoesPermitidas, ct)
				.ConfigureAwait(false);

			if (tipo is null)
			{
				return Result.Failure<IReadOnlyList<AnexoPreparado>>(IntranetErrors.Processos.AnexoNaoAceito);
			}

			preparados.Add(new AnexoPreparado(anexo, TiposDeArquivo.NomeSemCaminho(anexo.NomeDoArquivo), tipo));
		}

		return Result.Success<IReadOnlyList<AnexoPreparado>>(preparados);
	}

	/// <summary>Grava os arquivos; se um falhar, apaga os já gravados e repassa a falha.</summary>
	public static async Task<IReadOnlyList<AnexoGravado>> GravarAsync(
		IReadOnlyList<AnexoPreparado> preparados, IArquivoStore store, ILogger logger, CancellationToken ct)
	{
		var gravados = new List<AnexoGravado>();

		try
		{
			foreach (var preparado in preparados)
			{
				var arquivo = await store
					.GravarAsync(preparado.Origem.Conteudo, PastasDeArquivo.AnexosDeProcesso, ct)
					.ConfigureAwait(false);

				gravados.Add(new AnexoGravado(preparado, arquivo));
			}
		}
		catch
		{
			await RemoverAsync(gravados, store, logger).ConfigureAwait(false);

			throw;
		}

		return gravados;
	}

	/// <summary>Apaga os arquivos gravados (melhor esforço: a falha vira aviso no log).</summary>
	public static async Task RemoverAsync(IEnumerable<AnexoGravado> gravados, IArquivoStore store, ILogger logger)
	{
		foreach (var gravado in gravados)
		{
			try
			{
				await store.RemoverAsync(gravado.Arquivo.CaminhoRelativo, CancellationToken.None).ConfigureAwait(false);
			}
			catch (Exception falha) when (falha is not OperationCanceledException)
			{
				// Só o tipo da exceção: a mensagem de falhas de I/O costuma trazer o caminho absoluto.
				logger.LogWarning(
					"Não foi possível apagar um anexo de processo descartado ({TipoDaFalha}); o arquivo ficou órfão.",
					falha.GetType().Name);
			}
		}
	}

	/// <summary>Liga o arquivo gravado ao caso, na etapa informada (ou sem etapa).</summary>
	public static void Anexar(CasoDeProcesso caso, IEnumerable<AnexoGravado> gravados, Guid? etapaId, Autor autor, DateTimeOffset agora)
	{
		foreach (var gravado in gravados)
		{
			caso.Anexar(new AnexoDoCaso(
				etapaId,
				gravado.Preparado.NomeLimpo,
				gravado.Preparado.TipoApurado,
				gravado.Arquivo.Tamanho,
				gravado.Arquivo.CaminhoRelativo,
				gravado.Arquivo.ChaveEmbrulhada,
				autor,
				agora));
		}
	}

	/// <summary>Roda um aviso; a falha vai para o log e nunca sobe.</summary>
	public static async Task AvisarAsync(Func<Task> aviso, ILogger logger, string assunto)
	{
		try
		{
			await aviso().ConfigureAwait(false);
		}
		catch (Exception falha) when (falha is not OperationCanceledException)
		{
			logger.LogWarning(falha, "Falha ao enviar o aviso de processo ({Assunto}); o que foi gravado continua valendo.", assunto);
		}
	}

	/// <summary>Metadados curtos da trilha: identificam o caso, sem título, texto nem arquivos.</summary>
	public static string Metadata(CasoDeProcesso caso, params (string Chave, object? Valor)[] extras)
	{
		var dados = new Dictionary<string, object?>
		{
			["modeloId"] = caso.ModeloId,
			["modelo"] = caso.NomeDoModelo,
			["setorDonoId"] = caso.SetorDonoId,
		};

		foreach (var (chave, valor) in extras)
		{
			dados[chave] = valor;
		}

		return JsonSerializer.Serialize(dados);
	}

	/// <summary>Converte o caso para o que a página mostra, do ponto de vista de quem pede.</summary>
	public static async Task<CasoDto> MontarAsync(
		CasoDeProcesso caso, QuemAge quem, ISetorRepository setores, DateOnly hoje, CancellationToken ct)
	{
		var ativos = await SetoresAtivosAsync(caso.Etapas.Select(e => e.SetorResponsavelId), setores, ct).ConfigureAwait(false);
		var emAndamento = caso.Estado == EstadoDoCaso.EmAndamento;

		var etapas = caso.Etapas
			.OrderBy(e => e.Ordem)
			.Select(etapa => new EtapaDoCasoDto(
				etapa.Id,
				etapa.Ordem,
				etapa.Nome,
				etapa.SetorResponsavelId,
				etapa.NomeDoSetor,
				etapa.PrazoEmDias,
				etapa.Instrucoes,
				etapa.Estado,
				etapa.AbertaEm,
				etapa.VenceEm,
				etapa.Atrasada(hoje),
				etapa.ConcluidaPor?.Nome,
				etapa.ConcluidaEm,
				etapa.ComentarioDaConclusao,
				[.. etapa.Dependencias],
				[.. etapa.Itens.OrderBy(i => i.Indice).Select(i => new ItemDoCasoDto(i.Indice, i.Texto, i.Marcado, i.MarcadoPor?.Nome, i.MarcadoEm))],
				[.. caso.Anexos.Where(a => a.EtapaId == etapa.Id).OrderBy(a => a.EnviadoEm).Select(MontarAnexo)],
				emAndamento && etapa.Estado == EstadoDaEtapa.Aberta && SetorDaEtapaAtende(etapa, quem, ativos)))
			.ToList();

		return new CasoDto(
			caso.Id,
			caso.ModeloId,
			caso.SetorDonoId,
			caso.NomeDoModelo,
			caso.Titulo,
			caso.Descricao,
			caso.AbertoPor.Nome,
			caso.AbertoEm,
			caso.Estado,
			caso.TerminadoEm,
			caso.MotivoDoCancelamento,
			etapas,
			[.. caso.Comentarios.OrderBy(c => c.Em).Select(c => new ComentarioDoCasoDto(c.Id, c.Autor.Nome, c.Texto, c.Em))],
			[.. caso.Anexos.Where(a => a.EtapaId is null).OrderBy(a => a.EnviadoEm).Select(MontarAnexo)],
			PodeCancelar(caso, quem),
			emAndamento && PodeVer(caso, quem));
	}

	/// <summary>Converte o anexo, sem caminho nem chave.</summary>
	public static AnexoDto MontarAnexo(AnexoDoCaso anexo) =>
		new(anexo.Id, anexo.EtapaId, anexo.NomeDoArquivo, anexo.TipoDeConteudo, anexo.Tamanho, anexo.EnviadoPor.Nome, anexo.EnviadoEm);
}
