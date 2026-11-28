using Secco.Intranet.Application.Processos;

namespace Secco.Intranet.Web.Models.Processos;

/// <summary>Formulário de abertura de um caso, com o modelo que será aberto.</summary>
public sealed class AbrirCasoViewModel
{
	/// <summary>Modelo que a pessoa está abrindo.</summary>
	public ModeloParaAbrirDto Modelo { get; set; } = null!;

	/// <summary>Título digitado.</summary>
	public string? Titulo { get; set; }

	/// <summary>Descrição digitada.</summary>
	public string? Descricao { get; set; }
}

/// <summary>Campos do formulário de abertura, como chegam do navegador.</summary>
public sealed class AbrirCasoFormViewModel
{
	/// <summary>Título do caso.</summary>
	public string? Titulo { get; set; }

	/// <summary>Descrição opcional.</summary>
	public string? Descricao { get; set; }

	/// <summary>Arquivos anexados.</summary>
	public List<IFormFile>? Anexos { get; set; }
}

/// <summary>Campos do formulário de conclusão de etapa.</summary>
public sealed class ConcluirEtapaFormViewModel
{
	/// <summary>Comentário opcional.</summary>
	public string? Comentario { get; set; }

	/// <summary>Arquivos anexados.</summary>
	public List<IFormFile>? Anexos { get; set; }
}

/// <summary>Campos do formulário de comentário do caso.</summary>
public sealed class ComentarCasoFormViewModel
{
	/// <summary>Texto do comentário.</summary>
	public string? Texto { get; set; }

	/// <summary>Arquivos anexados.</summary>
	public List<IFormFile>? Anexos { get; set; }
}
