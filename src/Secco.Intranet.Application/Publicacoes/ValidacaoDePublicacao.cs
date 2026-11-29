using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Setores;
using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application.Publicacoes;

/// <summary>
/// Validação de entrada compartilhada por publicar e editar. Existe para as duas operações não
/// divergirem: uma regra aplicada só na criação vira porta aberta na edição.
/// </summary>
internal static class ValidacaoDePublicacao
{
	/// <summary>Limite da coluna <c>ds_corpo</c>.</summary>
	internal const int LimiteDoCorpo = 20_000;

	/// <summary>Limite de células estimadas de tabela no corpo.</summary>
	internal const int LimiteDeCelulasDeTabela = 10_000;

	/// <summary>Devolve o erro correspondente, ou <c>null</c> quando a entrada é válida.</summary>
	/// <param name="titulo">Título informado.</param>
	/// <param name="corpo">Corpo informado.</param>
	/// <param name="publicadoEm">Entrada no ar.</param>
	/// <param name="expiraEm">Expiração.</param>
	/// <param name="limiteDoTitulo">Limite configurado para o título.</param>
	internal static Error? Validar(
		string? titulo,
		string? corpo,
		DateTimeOffset publicadoEm,
		DateTimeOffset? expiraEm,
		int limiteDoTitulo)
	{
		if (string.IsNullOrWhiteSpace(titulo))
		{
			return IntranetErrors.Publicacoes.TituloRequired;
		}

		if (titulo.Length > limiteDoTitulo)
		{
			return IntranetErrors.Publicacoes.TituloTooLong(limiteDoTitulo);
		}

		if (corpo is not null && corpo.Length > LimiteDoCorpo)
		{
			return IntranetErrors.Publicacoes.CorpoTooLong;
		}

		if (corpo is not null && EstimarCelulasDeTabela(corpo) > LimiteDeCelulasDeTabela)
		{
			return IntranetErrors.Publicacoes.TabelaGrandeDemais;
		}

		return expiraEm is not null && expiraEm <= publicadoEm
			? IntranetErrors.Publicacoes.ExpiracaoInvalida
			: null;
	}

	/// <summary>
	/// Resolve os setores do público escolhidos. Fora de <see cref="Visibilidade.SetoresEscolhidos"/> a lista é
	/// ignorada e o resultado é vazio. Setores repetidos contam uma vez; inexistentes, inativos ou acima do
	/// máximo recusam.
	/// </summary>
	/// <param name="visibilidade">Visibilidade pedida.</param>
	/// <param name="ids">Setores escolhidos.</param>
	/// <param name="setorRepository">Consulta de setores.</param>
	/// <param name="cancellationToken">Token de cancelamento.</param>
	internal static async Task<Result<IReadOnlyList<Setor>>> ResolverSetoresDoPublicoAsync(
		Visibilidade visibilidade,
		IReadOnlyList<Guid>? ids,
		ISetorRepository setorRepository,
		CancellationToken cancellationToken)
	{
		if (visibilidade != Visibilidade.SetoresEscolhidos)
		{
			return Result.Success<IReadOnlyList<Setor>>(Array.Empty<Setor>());
		}

		var distintos = ids?.Distinct().ToList() ?? [];

		if (distintos.Count == 0)
		{
			return IntranetErrors.Publicacoes.SetoresDoPublicoObrigatorios;
		}

		if (distintos.Count > Domain.Publicacoes.Publicacao.MaximoDeSetoresDoPublico || distintos.Contains(Guid.Empty))
		{
			return IntranetErrors.Publicacoes.SetoresDoPublicoInvalidos;
		}

		var setores = new List<Setor>(distintos.Count);

		foreach (var id in distintos)
		{
			var setor = await setorRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);

			if (setor is null || !setor.Ativo)
			{
				return IntranetErrors.Publicacoes.SetoresDoPublicoInvalidos;
			}

			setores.Add(setor);
		}

		return Result.Success<IReadOnlyList<Setor>>(setores.AsReadOnly());
	}

	/// <summary>
	/// Estima as células que a tabela em Markdown renderizaria: (maior número de pipes numa
	/// linha + 1) x linhas. A tabela completa cada linha até a largura do cabeçalho, então o
	/// pior caso é esse produto. Varredura linear dos caracteres, sem parsear o Markdown, que
	/// é o custo que se quer evitar. Devolve 0 quando não há pipe.
	/// </summary>
	private static long EstimarCelulasDeTabela(string corpo)
	{
		var maiorNumeroDePipes = 0;
		var pipesNaLinha = 0;
		long linhas = 1;

		for (var i = 0; i < corpo.Length; i++)
		{
			var caractere = corpo[i];

			if (caractere == '|')
			{
				pipesNaLinha++;
			}
			else if (caractere == '\n' || caractere == '\r')
			{
				// O Markdig trata \r, \n e \r\n como fim de linha; \r\n é uma quebra só.
				if (caractere == '\r' && i + 1 < corpo.Length && corpo[i + 1] == '\n')
				{
					i++;
				}

				linhas++;
				maiorNumeroDePipes = Math.Max(maiorNumeroDePipes, pipesNaLinha);
				pipesNaLinha = 0;
			}
		}

		maiorNumeroDePipes = Math.Max(maiorNumeroDePipes, pipesNaLinha);

		return maiorNumeroDePipes == 0 ? 0 : (maiorNumeroDePipes + 1L) * linhas;
	}
}
