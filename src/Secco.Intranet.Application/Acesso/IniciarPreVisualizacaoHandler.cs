using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Acesso;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Acesso;

/// <summary>
/// Inicia a pré-visualização da intranet com os perfis efetivos de outra conta. A trilha é
/// obrigatória: sem o registro aceito, nada é gravado.
/// </summary>
public sealed class IniciarPreVisualizacaoHandler(
	IGestaoDeAcesso gestao,
	ITrilhaObrigatoria trilha,
	IAtorAtual ator,
	IPreVisualizacaoRepository repositorio,
	TimeProvider relogio)
{
	/// <summary>Inicia a pré-visualização da conta <paramref name="usuarioId"/> para o ator atual.</summary>
	/// <param name="usuarioId">Conta cujos perfis serão vistos.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(Guid usuarioId, CancellationToken cancellationToken = default)
	{
		if (ator.Atual() is not { } atual)
		{
			return Result.Failure(IntranetErrors.Acesso.PreVisualizacaoSemIdentidade);
		}

		if (RegrasDeIntranetAdmin.EhOProprio(ator, usuarioId))
		{
			return Result.Failure(IntranetErrors.Acesso.PreVisualizarASiMesmo);
		}

		var lido = await gestao.ObterUsuarioAsync(usuarioId, cancellationToken).ConfigureAwait(false);
		if (lido.IsFailure)
		{
			return Result.Failure(lido.Error);
		}

		var usuario = lido.Value;
		var perfis = usuario.PerfisEfetivos ?? usuario.Perfis;
		var rotulo = string.IsNullOrWhiteSpace(usuario.Nome) ? usuario.Email : usuario.Nome;

		var registrado = await trilha
			.RegistrarAsync(AuditoriaDeAcesso.PreVisualizacaoIniciada(usuarioId, usuario.Email, perfis), cancellationToken)
			.ConfigureAwait(false);
		if (registrado.IsFailure)
		{
			return registrado;
		}

		var nova = PreVisualizacao.Iniciar(atual.Id, usuarioId, rotulo, perfis, AvisoDa(usuario), relogio.GetUtcNow());
		await repositorio.SubstituirAsync(nova, cancellationToken).ConfigureAwait(false);

		return Result.Success();
	}

	private static string? AvisoDa(UsuarioDetalheDto usuario) =>
		usuario.Situacao switch
		{
			SituacaoDoUsuario.Desativado => "Conta desativada: hoje esta pessoa não consegue entrar.",
			SituacaoDoUsuario.Bloqueado => "Conta bloqueada por tentativas de login: hoje esta pessoa não consegue entrar.",
			_ when usuario.VinculoSuspenso => "Vínculo com a empresa suspenso: hoje esta pessoa não consegue entrar.",
			_ => null,
		};
}
