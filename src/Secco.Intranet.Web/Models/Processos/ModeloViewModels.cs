using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Web.Models.Processos;

/// <summary>Dados do formulário de um modelo de processo.</summary>
public sealed class ModeloFormViewModel
{
	/// <summary>Nome do modelo; o tamanho máximo é conferido pelo caso de uso.</summary>
	public string? Nome { get; set; }

	/// <summary>Descrição livre.</summary>
	public string? Descricao { get; set; }

	/// <summary>Quem pode abrir casos; por padrão, só o setor dono.</summary>
	public QuemPodeAbrir QuemPodeAbrir { get; set; } = QuemPodeAbrir.SetorDono;

	/// <summary>Formulário preenchido com os dados de um modelo existente.</summary>
	/// <param name="modelo">Modelo a editar.</param>
	public static ModeloFormViewModel De(ModeloDto modelo)
	{
		ArgumentNullException.ThrowIfNull(modelo);

		return new ModeloFormViewModel { Nome = modelo.Nome, Descricao = modelo.Descricao, QuemPodeAbrir = modelo.QuemPodeAbrir };
	}
}

/// <summary>Dados do formulário de uma etapa de modelo.</summary>
public sealed class EtapaFormViewModel
{
	/// <summary>Prazo sugerido numa etapa nova.</summary>
	public const int PrazoPadrao = 3;

	/// <summary>Nome da etapa; o tamanho máximo é conferido pelo caso de uso.</summary>
	public string? Nome { get; set; }

	/// <summary>Setor que executa a etapa.</summary>
	public Guid SetorResponsavelId { get; set; }

	/// <summary>Prazo em dias.</summary>
	public int PrazoEmDias { get; set; } = PrazoPadrao;

	/// <summary>Instruções em Markdown.</summary>
	public string? Instrucoes { get; set; }

	/// <summary>Itens do checklist, um por linha; linhas em branco são ignoradas.</summary>
	public string? Itens { get; set; }

	/// <summary>Etapas anteriores marcadas como dependência.</summary>
	public List<Guid> Dependencias { get; set; } = [];

	/// <summary>Itens do texto, aparados e sem as linhas em branco.</summary>
	public IReadOnlyList<string> ItensLidos() =>
		[.. (Itens ?? string.Empty)
			.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

	/// <summary>Formulário preenchido com os dados de uma etapa existente.</summary>
	/// <param name="etapa">Etapa a editar.</param>
	public static EtapaFormViewModel De(EtapaDoModeloDto etapa)
	{
		ArgumentNullException.ThrowIfNull(etapa);

		return new EtapaFormViewModel
		{
			Nome = etapa.Nome,
			SetorResponsavelId = etapa.SetorResponsavelId,
			PrazoEmDias = etapa.PrazoEmDias,
			Instrucoes = etapa.Instrucoes,
			Itens = string.Join(Environment.NewLine, etapa.Itens),
			Dependencias = [.. etapa.Dependencias],
		};
	}
}

/// <summary>Lista dos modelos de um setor.</summary>
/// <param name="Setor">Setor da página.</param>
/// <param name="Modelos">Modelos visíveis para quem consulta.</param>
/// <param name="PodeEscrever">Se a pessoa escreve no setor.</param>
/// <param name="Titulo">Nome do item de menu.</param>
/// <param name="Trilho">Setor e ancestrais do item, para o subtítulo.</param>
public sealed record ModelosDoSetorViewModel(
	SetorDto Setor, IReadOnlyList<ModeloDto> Modelos, bool PodeEscrever, string Titulo, string Trilho);

/// <summary>Detalhe de um modelo: etapas e ações.</summary>
/// <param name="Setor">Setor da página.</param>
/// <param name="Modelo">Modelo exibido.</param>
/// <param name="PodeEscrever">Se a pessoa escreve no setor.</param>
/// <param name="Trilho">Setor e ancestrais do item, para o subtítulo.</param>
public sealed record ModeloDetalheViewModel(SetorDto Setor, ModeloDto Modelo, bool PodeEscrever, string Trilho);

/// <summary>Página do formulário de modelo.</summary>
/// <param name="Setor">Setor da página.</param>
/// <param name="Form">Dados do formulário.</param>
/// <param name="Id">Modelo em edição; <c>null</c> no cadastro.</param>
/// <param name="Trilho">Setor e ancestrais do item, para o subtítulo.</param>
public sealed record ModeloFormPaginaViewModel(SetorDto Setor, ModeloFormViewModel Form, Guid? Id, string Trilho);

/// <summary>Página do formulário de etapa.</summary>
/// <param name="Setor">Setor da página.</param>
/// <param name="ModeloId">Modelo da etapa.</param>
/// <param name="ModeloNome">Nome do modelo, para o título.</param>
/// <param name="Form">Dados do formulário.</param>
/// <param name="EtapaId">Etapa em edição; <c>null</c> no cadastro.</param>
/// <param name="Setores">Setores ativos que podem responder pela etapa.</param>
/// <param name="Anteriores">Etapas que podem ser dependência (as anteriores à editada, ou todas numa etapa nova).</param>
/// <param name="Trilho">Setor e ancestrais do item, para o subtítulo.</param>
public sealed record EtapaFormPaginaViewModel(
	SetorDto Setor,
	Guid ModeloId,
	string ModeloNome,
	EtapaFormViewModel Form,
	Guid? EtapaId,
	IReadOnlyList<SetorDto> Setores,
	IReadOnlyList<EtapaDoModeloDto> Anteriores,
	string Trilho);
