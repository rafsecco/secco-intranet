using Secco.Intranet.Application.Processos;

namespace Secco.Intranet.Web.Processos;

/// <summary>
/// Os arquivos de um formulário multipart já como <see cref="AnexoEnviado"/>: fluxo que permite reposicionar (os
/// casos de uso leem o arquivo mais de uma vez), fechado no fim da requisição. Arquivo vazio é "nenhum arquivo
/// escolhido", que é o que o navegador manda quando o campo fica em branco.
/// </summary>
public sealed class AnexosDaRequisicao : IDisposable
{
	private readonly List<Stream> _abertos = [];

	/// <summary>Abre os arquivos recebidos.</summary>
	/// <param name="arquivos">Arquivos do formulário; nulo = nenhum.</param>
	public AnexosDaRequisicao(IReadOnlyList<IFormFile>? arquivos)
	{
		var anexos = new List<AnexoEnviado>();

		foreach (var arquivo in arquivos ?? [])
		{
			if (arquivo.Length == 0)
			{
				continue;
			}

			var fluxo = arquivo.OpenReadStream();

			if (!fluxo.CanSeek)
			{
				var copia = new MemoryStream();
				fluxo.CopyTo(copia);
				fluxo.Dispose();
				copia.Position = 0;
				fluxo = copia;
			}

			_abertos.Add(fluxo);
			anexos.Add(new AnexoEnviado(
				Path.GetFileName(arquivo.FileName), arquivo.ContentType ?? string.Empty, arquivo.Length, fluxo));
		}

		Anexos = anexos;
	}

	/// <summary>Os anexos, na ordem recebida.</summary>
	public IReadOnlyList<AnexoEnviado> Anexos { get; }

	/// <inheritdoc />
	public void Dispose()
	{
		foreach (var fluxo in _abertos)
		{
			fluxo.Dispose();
		}
	}
}
