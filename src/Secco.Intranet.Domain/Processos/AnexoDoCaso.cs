using Secco.SharedKernel.Entities;

namespace Secco.Intranet.Domain.Processos;

/// <summary>Arquivo anexado a um caso, opcionalmente ligado à etapa em cuja conclusão foi enviado.</summary>
public sealed class AnexoDoCaso : BaseEntity
{
	private AnexoDoCaso()
	{
		// Construtor de rehidratação do EF Core
		NomeDoArquivo = string.Empty;
		TipoDeConteudo = string.Empty;
		CaminhoRelativo = string.Empty;
		ChaveEmbrulhada = string.Empty;
		EnviadoPor = null!;
	}

	/// <summary>Cria um anexo. O vínculo com o caso é feito por <see cref="CasoDeProcesso.Anexar"/>.</summary>
	public AnexoDoCaso(Guid? etapaId, string nomeDoArquivo, string tipoDeConteudo, long tamanho,
		string caminhoRelativo, string chaveEmbrulhada, Autor enviadoPor, DateTimeOffset enviadoEm)
	{
		EtapaId = etapaId;
		NomeDoArquivo = nomeDoArquivo;
		TipoDeConteudo = tipoDeConteudo;
		Tamanho = tamanho;
		CaminhoRelativo = caminhoRelativo;
		ChaveEmbrulhada = chaveEmbrulhada;
		EnviadoPor = enviadoPor;
		EnviadoEm = enviadoEm;
	}

	/// <summary>Caso a que o anexo pertence.</summary>
	public Guid CasoId { get; internal set; }

	/// <summary>Etapa cuja conclusão originou o anexo, quando houver.</summary>
	public Guid? EtapaId { get; private set; }

	/// <summary>Nome original do arquivo.</summary>
	public string NomeDoArquivo { get; private set; }

	/// <summary>Tipo de conteúdo (MIME).</summary>
	public string TipoDeConteudo { get; private set; }

	/// <summary>Tamanho em bytes.</summary>
	public long Tamanho { get; private set; }

	/// <summary>Caminho do arquivo cifrado, relativo à raiz de dados.</summary>
	public string CaminhoRelativo { get; private set; }

	/// <summary>Chave de cifragem do arquivo, embrulhada.</summary>
	public string ChaveEmbrulhada { get; private set; }

	/// <summary>Quem enviou.</summary>
	public Autor EnviadoPor { get; private set; }

	/// <summary>Quando foi enviado.</summary>
	public DateTimeOffset EnviadoEm { get; private set; }
}
