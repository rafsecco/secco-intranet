namespace Secco.Intranet.Domain.Processos;

/// <summary>Pessoa que praticou uma ação num caso. O nome é uma cópia do momento da ação.</summary>
/// <param name="UsuarioId">Identificador do usuário no SecureGate.</param>
/// <param name="Nome">Nome do usuário quando agiu.</param>
public sealed record Autor(Guid UsuarioId, string Nome);
