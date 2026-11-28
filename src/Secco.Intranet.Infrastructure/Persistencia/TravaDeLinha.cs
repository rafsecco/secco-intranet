using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Secco.Intranet.Infrastructure.Persistencia;

/// <summary>
/// Trava a linha de uma entidade (sala, caso de processo...) até o fim da transação corrente, para
/// serializar as gravações do mesmo agregado e fechar a janela entre "conferir" e "gravar".
/// É a única peça do produto com SQL escrito à mão: o que o EF não expressa (bloqueio de linha)
/// fica aqui. Tabela e coluna de chave saem do modelo do EF e o id vai como parâmetro.
/// </summary>
internal static class TravaDeLinha
{
	/// <summary>Trava a linha de <typeparamref name="TEntidade"/>. Exige uma transação aberta no <paramref name="contexto"/>.</summary>
	/// <exception cref="InvalidOperationException">Sem transação aberta ou engine sem suporte.</exception>
	internal static async Task AdquirirAsync<TEntidade>(DbContext contexto, Guid id, CancellationToken ct)
		where TEntidade : class
	{
		var transacao = contexto.Database.CurrentTransaction
			?? throw new InvalidOperationException("A trava da linha exige uma transação aberta.");

		var sql = MontarSql<TEntidade>(contexto);

		await using var comando = contexto.Database.GetDbConnection().CreateCommand();
		comando.Transaction = transacao.GetDbTransaction();
		comando.CommandText = sql;

		var parametro = comando.CreateParameter();
		parametro.ParameterName = "@id";
		parametro.Value = id;
		comando.Parameters.Add(parametro);

		// Lê o resultado só para a consulta executar; a linha é irrelevante.
		await comando.ExecuteScalarAsync(ct).ConfigureAwait(false);
	}

	private static string MontarSql<TEntidade>(DbContext contexto)
		where TEntidade : class
	{
		var nomeDoTipo = typeof(TEntidade).Name;

		var tipo = contexto.Model.FindEntityType(typeof(TEntidade))
			?? throw new InvalidOperationException($"{nomeDoTipo} não está no modelo do EF.");

		var tabela = tipo.GetTableName()
			?? throw new InvalidOperationException($"{nomeDoTipo} não está mapeada para uma tabela.");

		var objeto = StoreObjectIdentifier.Table(tabela, tipo.GetSchema());
		var coluna = tipo.FindPrimaryKey()!.Properties.Single().GetColumnName(objeto)
			?? throw new InvalidOperationException($"A chave de {nomeDoTipo} não está mapeada para uma coluna.");

		if (contexto.Database.IsNpgsql())
		{
			var nome = Qualificar(tipo.GetSchema(), tabela, Aspas);
			return $"SELECT 1 FROM {nome} WHERE {Aspas(coluna)} = @id FOR UPDATE";
		}

		if (contexto.Database.IsSqlServer())
		{
			var nome = Qualificar(tipo.GetSchema(), tabela, Colchetes);
			return $"SELECT 1 FROM {nome} WITH (UPDLOCK, ROWLOCK) WHERE {Colchetes(coluna)} = @id";
		}

		throw new InvalidOperationException($"A trava da linha não tem suporte para o provedor {contexto.Database.ProviderName}.");
	}

	private static string Qualificar(string? esquema, string tabela, Func<string, string> citar) =>
		esquema is null ? citar(tabela) : $"{citar(esquema)}.{citar(tabela)}";

	private static string Aspas(string identificador) => "\"" + identificador.Replace("\"", "\"\"") + "\"";

	private static string Colchetes(string identificador) => "[" + identificador.Replace("]", "]]") + "]";
}
