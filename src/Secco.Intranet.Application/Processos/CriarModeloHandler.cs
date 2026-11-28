using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Exceptions;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>Cadastra um modelo de processo num setor, ativo e sem etapas.</summary>
public sealed class CriarModeloHandler(IModeloDeProcessoRepository repository, ISetorRepository setores, ITrilhaDeAuditoria trilha)
{
	/// <summary>Executa o caso de uso.</summary>
	/// <param name="command">Pedido de cadastro; o <c>Id</c> é ignorado.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	public async Task<Result<Guid>> HandleAsync(SalvarModeloCommand command, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(command);

		if (!command.Quem.Escreve(command.SetorId))
		{
			return IntranetErrors.Processos.SetorNotFound;
		}

		var setor = await setores.GetByIdAsync(command.SetorId, cancellationToken).ConfigureAwait(false);

		if (setor is null || !setor.Ativo)
		{
			return IntranetErrors.Processos.SetorNotFound;
		}

		var validado = ApoioDeModelos.Validar(command);

		if (validado.IsFailure)
		{
			return validado.Error;
		}

		var (nome, descricao) = validado.Value;

		if (await repository.NomeEmUsoAsync(command.SetorId, nome, null, cancellationToken).ConfigureAwait(false))
		{
			return IntranetErrors.Processos.NomeEmUso;
		}

		ModeloDeProcesso modelo;

		try
		{
			modelo = new ModeloDeProcesso(command.SetorId, nome, descricao, command.QuemPodeAbrir);
		}
		catch (DomainInvariantException ex)
		{
			return IntranetErrors.Processos.ModeloInvalido(ex.Message);
		}

		await repository.AddAsync(modelo, cancellationToken).ConfigureAwait(false);

		await trilha
			.RegistrarAsync(
				new RegistroDeAuditoria(
					VerbosDeAuditoria.ProcessoModeloCriar, RecursosDeAuditoria.ProcessoModelo, modelo.Id.ToString(), ApoioDeModelos.Metadata(modelo)),
				cancellationToken)
			.ConfigureAwait(false);

		return modelo.Id;
	}
}
