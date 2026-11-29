using System.Text.Json;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Domain.Votacoes;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Votacoes;

/// <summary>
/// Registra o voto (ou a troca dele, na votação aberta). Tudo acontece com a votação travada: recarrega,
/// lê a participação e o voto da pessoa, aplica a regra do domínio e grava num <c>SaveChanges</c> só.
/// Não loga nem audita a opção escolhida: a trilha guarda apenas o id da votação e o da publicação.
/// </summary>
/// <param name="publicacoes">Persistência de publicações.</param>
/// <param name="votacoes">Persistência de votações.</param>
/// <param name="trilha">Trilha de auditoria.</param>
/// <param name="tempo">Relógio.</param>
public sealed class VotarHandler(
	IPublicacaoRepository publicacoes,
	IVotacaoRepository votacoes,
	ITrilhaDeAuditoria trilha,
	TimeProvider tempo)
{
	/// <summary>Sinaliza, dentro da trava, que o banco recusou a gravação: desfaz a transação.</summary>
	private sealed class GravacaoRecusadaException : Exception;

	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(VotarCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(command.Eleitor);
		ArgumentNullException.ThrowIfNull(command.Opcoes);

		var agora = tempo.GetUtcNow();

		var encontrada = await publicacoes.GetByIdAsync(command.PublicacaoId, cancellationToken).ConfigureAwait(false);

		if (encontrada?.VotacaoId is not { } votacaoId
			|| !encontrada.Publicacao.EstaNoAr(agora)
			|| !(command.Eleitor.ModoAberto || PublicoDaPublicacao.Ve(encontrada, command.Eleitor.SlugsComLeitura)))
		{
			return Result.Failure(IntranetErrors.Votacoes.NotFound);
		}

		Error? erro;

		try
		{
			erro = await votacoes
				.ComVotacaoTravadaAsync(votacaoId, token => VotarAsync(command, agora, token), cancellationToken)
				.ConfigureAwait(false);
		}
		catch (GravacaoRecusadaException)
		{
			// A trava deveria impedir; se a corrida escapou, o índice único da participação a barrou.
			return Result.Failure(IntranetErrors.Votacoes.VotoRecusado("Você já votou."));
		}

		if (erro is not null)
		{
			return Result.Failure(erro);
		}

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.VotacaoVotar,
					RecursosDeAuditoria.Votacao,
					votacaoId.ToString(),
					JsonSerializer.Serialize(new { publicacaoId = command.PublicacaoId })),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}

	private async Task<Error?> VotarAsync(VotarCommand command, DateTimeOffset agora, CancellationToken ct)
	{
		var votacao = await votacoes.GetPorPublicacaoAsync(command.PublicacaoId, ct).ConfigureAwait(false);

		if (votacao is null)
		{
			return IntranetErrors.Votacoes.NotFound;
		}

		var eleitor = command.Eleitor;
		var participacao = await votacoes.ParticipacaoAsync(votacao.Id, eleitor.UsuarioId, ct).ConfigureAwait(false);
		var votoAnterior = participacao is null || votacao.Secreta
			? null
			: await votacoes.VotoAbertoAsync(votacao.Id, eleitor.UsuarioId, ct).ConfigureAwait(false);

		ResultadoDoVoto resultado;

		try
		{
			resultado = votacao.Votar(eleitor.UsuarioId, eleitor.Nome, command.Opcoes, participacao, votoAnterior, agora);
		}
		catch (DomainInvariantException ex)
		{
			// O domínio valida tudo antes de mudar qualquer coisa: não há o que desfazer.
			return IntranetErrors.Votacoes.VotoRecusado(ex.Message);
		}

		if (resultado.VotoRemovido is not null)
		{
			votacoes.Remover(resultado.VotoRemovido);
		}

		if (resultado.ParticipacaoNova is not null)
		{
			votacoes.Adicionar(resultado.ParticipacaoNova);
		}

		if (resultado.VotoNovo is not null)
		{
			votacoes.Adicionar(resultado.VotoNovo);
		}

		if (!await votacoes.TentarGravarAsync(ct).ConfigureAwait(false))
		{
			throw new GravacaoRecusadaException();
		}

		return null;
	}
}
