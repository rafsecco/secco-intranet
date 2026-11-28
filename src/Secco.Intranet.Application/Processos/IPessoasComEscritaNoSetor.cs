using Secco.Intranet.Application.Publicacoes.Notificacao;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Quem recebe o aviso de uma etapa: os usuários do tenant com escrita no setor responsável. É a
/// mesma regra que vale para quem está logado, aplicada a quem não está.
/// </summary>
public interface IPessoasComEscritaNoSetor
{
	/// <summary>
	/// Usuários do tenant atual com alguma role que resolve <c>setores:write</c> ou a permissão de
	/// escrita do setor. Quem só tem a role de administrador da intranet não entra: o administrador
	/// age em qualquer caso, mas não recebe o aviso das etapas que não são dos setores dele.
	/// </summary>
	/// <param name="setorId">Setor responsável pela etapa.</param>
	/// <param name="ct">Token de cancelamento.</param>
	Task<IReadOnlyList<DestinoDaMensagem>> ListarAsync(Guid setorId, CancellationToken ct = default);
}
