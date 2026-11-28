using System.Text.Json;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Processos;

/// <summary>
/// Quem está agindo e em quais setores. A Web monta a partir do acesso ao recurso do setor,
/// já convertido em ids; os handlers só perguntam.
/// </summary>
/// <param name="UsuarioId">Pessoa que age.</param>
/// <param name="Nome">Nome da pessoa, para registrar em autoria.</param>
/// <param name="SetoresComEscrita">Setores em que a pessoa escreve.</param>
/// <param name="SetoresComLeitura">Setores em que a pessoa lê.</param>
/// <param name="EhAdministrador">Administrador da intranet: escreve e lê em todos os setores.</param>
public sealed record QuemAge(
	Guid UsuarioId,
	string Nome,
	IReadOnlySet<Guid> SetoresComEscrita,
	IReadOnlySet<Guid> SetoresComLeitura,
	bool EhAdministrador)
{
	/// <summary>Indica se a pessoa escreve no setor.</summary>
	public bool Escreve(Guid setorId) => EhAdministrador || SetoresComEscrita.Contains(setorId);

	/// <summary>Indica se a pessoa lê o setor (quem escreve também lê).</summary>
	public bool Le(Guid setorId) => Escreve(setorId) || SetoresComLeitura.Contains(setorId);
}

/// <summary>Sentido de um movimento de etapa na lista do modelo.</summary>
public enum DirecaoDeMovimento
{
	/// <summary>Uma posição para o começo.</summary>
	Subir = 0,

	/// <summary>Uma posição para o fim.</summary>
	Descer = 1,
}

/// <summary>Etapa de modelo como a interface a enxerga.</summary>
public sealed record EtapaDoModeloDto(
	Guid Id,
	int Ordem,
	string Nome,
	Guid SetorResponsavelId,
	string NomeDoSetor,
	int PrazoEmDias,
	string? Instrucoes,
	IReadOnlyList<string> Itens,
	IReadOnlyList<Guid> Dependencias);

/// <summary>Modelo de processo como a interface a enxerga.</summary>
public sealed record ModeloDto(
	Guid Id,
	Guid SetorId,
	string Nome,
	string? Descricao,
	QuemPodeAbrir QuemPodeAbrir,
	bool Ativo,
	IReadOnlyList<EtapaDoModeloDto> Etapas,
	bool PodeEditar,
	bool PodeAbrirCaso);

/// <summary>Pedido de criação ou edição de modelo.</summary>
/// <param name="Id">Modelo editado; <c>null</c> ao criar.</param>
/// <param name="SetorId">Setor dono do modelo.</param>
/// <param name="Nome">Nome do modelo.</param>
/// <param name="Descricao">Descrição opcional.</param>
/// <param name="QuemPodeAbrir">Quem pode abrir casos.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record SalvarModeloCommand(
	Guid? Id,
	Guid SetorId,
	string? Nome,
	string? Descricao,
	QuemPodeAbrir QuemPodeAbrir,
	QuemAge Quem);

/// <summary>Pedido de criação ou edição de etapa.</summary>
/// <param name="SetorId">Setor dono do modelo; o modelo de outro setor é tratado como inexistente.</param>
/// <param name="ModeloId">Modelo da etapa.</param>
/// <param name="EtapaId">Etapa editada; <c>null</c> ao criar (entra no fim).</param>
/// <param name="Nome">Nome da etapa.</param>
/// <param name="SetorResponsavelId">Setor que executa a etapa.</param>
/// <param name="PrazoEmDias">Prazo em dias.</param>
/// <param name="Instrucoes">Instruções opcionais.</param>
/// <param name="Itens">Itens do checklist.</param>
/// <param name="Dependencias"><c>null</c> = depende da etapa anterior; lista vazia = nenhuma.</param>
/// <param name="Quem">Quem está agindo.</param>
public sealed record SalvarEtapaCommand(
	Guid SetorId,
	Guid ModeloId,
	Guid? EtapaId,
	string? Nome,
	Guid SetorResponsavelId,
	int PrazoEmDias,
	string? Instrucoes,
	IReadOnlyList<string> Itens,
	IReadOnlyList<Guid>? Dependencias,
	QuemAge Quem);

/// <summary>Apoio comum dos casos de uso de modelo.</summary>
internal static class ApoioDeModelos
{
	private const string SetorRemovido = "(setor removido)";

	/// <summary>Valida e normaliza os dados cadastrais: nome aparado, descrição vazia vira <c>null</c>.</summary>
	public static Result<(string Nome, string? Descricao)> Validar(SalvarModeloCommand command)
	{
		if (!Enum.IsDefined(command.QuemPodeAbrir))
		{
			return IntranetErrors.Processos.QuemPodeAbrirInvalido;
		}

		var nome = command.Nome?.Trim();

		if (string.IsNullOrEmpty(nome))
		{
			return IntranetErrors.Processos.NomeRequired;
		}

		if (nome.Length > ModeloDeProcesso.NomeMaximo)
		{
			return IntranetErrors.Processos.NomeTooLong(ModeloDeProcesso.NomeMaximo);
		}

		var descricao = command.Descricao?.Trim();

		if (descricao?.Length > ModeloDeProcesso.DescricaoMaxima)
		{
			return IntranetErrors.Processos.DescricaoTooLong(ModeloDeProcesso.DescricaoMaxima);
		}

		return (nome, string.IsNullOrEmpty(descricao) ? null : descricao);
	}

	/// <summary>Modelo do setor que a pessoa pode alterar; <c>null</c> em qualquer outro caso.</summary>
	public static async Task<ModeloDeProcesso?> LocalizarParaEscritaAsync(
		IModeloDeProcessoRepository repository, Guid setorId, Guid modeloId, QuemAge quem, CancellationToken ct)
	{
		ArgumentNullException.ThrowIfNull(quem);

		if (!quem.Escreve(setorId))
		{
			return null;
		}

		var modelo = await repository.GetAsync(modeloId, ct).ConfigureAwait(false);

		return modelo is not null && modelo.SetorId == setorId ? modelo : null;
	}

	/// <summary>Converte o modelo, resolvendo o nome dos setores responsáveis pelas etapas.</summary>
	public static async Task<ModeloDto> MontarDtoAsync(
		ModeloDeProcesso modelo, ISetorRepository setores, QuemAge quem, CancellationToken ct) =>
		(await MontarTodosAsync([modelo], setores, quem, ct).ConfigureAwait(false))[0];

	/// <summary>Converte vários modelos com uma única resolução de nomes de setor.</summary>
	public static async Task<IReadOnlyList<ModeloDto>> MontarTodosAsync(
		IReadOnlyList<ModeloDeProcesso> modelos, ISetorRepository setores, QuemAge quem, CancellationToken ct)
	{
		var nomes = new Dictionary<Guid, string>();

		foreach (var id in modelos.SelectMany(m => m.Etapas).Select(e => e.SetorResponsavelId).Distinct())
		{
			var setor = await setores.GetByIdAsync(id, ct).ConfigureAwait(false);
			nomes[id] = setor?.Nome ?? SetorRemovido;
		}

		return [.. modelos.Select(modelo => Montar(modelo, nomes, quem))];
	}

	/// <summary>Metadados curtos da trilha: identificam o modelo, sem o conteúdo das etapas.</summary>
	public static string Metadata(ModeloDeProcesso modelo) =>
		JsonSerializer.Serialize(new Dictionary<string, object?>
		{
			["setorId"] = modelo.SetorId,
			["nome"] = modelo.Nome,
			["ativo"] = modelo.Ativo,
			["etapas"] = modelo.Etapas.Count,
		});

	private static ModeloDto Montar(ModeloDeProcesso modelo, Dictionary<Guid, string> nomes, QuemAge quem)
	{
		var escreve = quem.Escreve(modelo.SetorId);
		var etapas = modelo.Etapas
			.Select(e => new EtapaDoModeloDto(
				e.Id, e.Ordem, e.Nome, e.SetorResponsavelId, nomes[e.SetorResponsavelId], e.PrazoEmDias, e.Instrucoes, [.. e.Itens], [.. e.Dependencias]))
			.ToList();
		var podeAbrir = modelo.Ativo && etapas.Count > 0 && (modelo.QuemPodeAbrir == QuemPodeAbrir.QualquerPessoa || escreve);

		return new ModeloDto(
			modelo.Id, modelo.SetorId, modelo.Nome, modelo.Descricao, modelo.QuemPodeAbrir, modelo.Ativo, etapas, escreve, podeAbrir);
	}
}
