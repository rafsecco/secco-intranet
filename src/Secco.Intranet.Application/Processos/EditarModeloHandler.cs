using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Altera nome, descrição e "quem pode abrir" de um modelo de processo.</summary>
public sealed class EditarModeloHandler(IModeloDeProcessoRepository repository, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de edição; o <c>Id</c> é obrigatório.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result> HandleAsync(SalvarModeloCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		var modelo = command.Id is { } id
			? await ApoioDeModelos.LocalizarParaEscritaAsync(repository, command.SetorId, id, command.Quem, cancellationToken).ConfigureAwait(false)
			: null;

		if (modelo is null)
		{
			return Result.Failure(IntranetErrors.Processos.ModeloNotFound);
		}

		var validado = ApoioDeModelos.Validar(command);

		if (validado.IsFailure)
		{
			return Result.Failure(validado.Error);
		}

		var (nome, descricao) = validado.Value;

		if (await repository.NomeEmUsoAsync(modelo.SetorId, nome, modelo.Id, cancellationToken).ConfigureAwait(false))
		{
			return Result.Failure(IntranetErrors.Processos.NomeEmUso);
		}

		try
		{
			modelo.Editar(nome, descricao, command.QuemPodeAbrir);
		}
		catch (DomainInvariantException ex)
		{
			return Result.Failure(IntranetErrors.Processos.ModeloInvalido(ex.Message));
		}

		await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloEditar, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), ApoioDeModelos.Metadata(modelo)),
				cancellationToken)
			.ConfigureAwait(false);

		return Result.Success();
	}
}
