using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;

namespace Secco.Intranet.Infrastructure.Mappings;

/// <summary>
/// Conversões de listas para uma coluna de texto, compartilhadas pelo modelo e pelo caso de processo.
/// Os itens vão em JSON (o texto livre pode ter vírgula); os ids vão separados por vírgula.
/// </summary>
internal static class ListasEmTexto
{
	internal static readonly ValueConverter<IReadOnlyList<string>, string> ConversorDeTextos = new(
		lista => JsonSerializer.Serialize(lista, JsonSerializerOptions.Default),
		texto => JsonSerializer.Deserialize<List<string>>(texto, JsonSerializerOptions.Default) ?? new List<string>());

	internal static readonly ValueComparer<IReadOnlyList<string>> ComparadorDeTextos = new(
		(a, b) => a != null && b != null && a.SequenceEqual(b),
		lista => lista.Aggregate(0, (hash, valor) => HashCode.Combine(hash, valor)),
		lista => lista.ToList());

	internal static readonly ValueConverter<IReadOnlyList<Guid>, string> ConversorDeIds = new(
		lista => string.Join(',', lista),
		texto => texto.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList());

	internal static readonly ValueComparer<IReadOnlyList<Guid>> ComparadorDeIds = new(
		(a, b) => a != null && b != null && a.SequenceEqual(b),
		lista => lista.Aggregate(0, (hash, valor) => HashCode.Combine(hash, valor)),
		lista => lista.ToList());

	/// <summary>Até 30 etapas anteriores: 36 caracteres por id mais o separador.</summary>
	internal const int TamanhoDosIds = 30 * 37;

	/// <summary>Até 20 itens de 200 caracteres, com o escape do JSON no pior caso.</summary>
	internal const int TamanhoDosItens = 20 * 200 * 6 + 20 * 3 + 2;
}

/// <summary>
/// Mapeamento de <see cref="ModeloDeProcesso"/> e de <see cref="EtapaDoModelo"/>. Nomes de tabela/colunas
/// vêm da convention (ADR-0017); aqui só o que ela não decide.
/// </summary>
internal sealed class ModeloDeProcessoConfiguration : IEntityTypeConfiguration<ModeloDeProcesso>
{
	public void Configure(EntityTypeBuilder<ModeloDeProcesso> builder)
	{
		// Sem navegação para o setor: só a FK, para a convention reconhecer a coluna.
		builder
			.HasOne<Setor>()
			.WithMany()
			.HasForeignKey(modelo => modelo.SetorId)
			.OnDelete(DeleteBehavior.Restrict);

		builder.Property(modelo => modelo.Nome).HasMaxLength(ModeloDeProcesso.NomeMaximo);
		builder.Property(modelo => modelo.Descricao).HasMaxLength(ModeloDeProcesso.DescricaoMaxima);

		// As etapas pertencem ao modelo: vão e vêm com ele. Acesso pelo campo (propriedade somente leitura).
		builder
			.HasMany(modelo => modelo.Etapas)
			.WithOne()
			.HasForeignKey(etapa => etapa.ModeloId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder.Navigation(modelo => modelo.Etapas)
			.UsePropertyAccessMode(PropertyAccessMode.Field);

		// Um nome por setor.
		builder.HasIndex(modelo => new { modelo.SetorId, modelo.Nome }).IsUnique();
	}
}

/// <summary>Mapeamento de <see cref="EtapaDoModelo"/>.</summary>
internal sealed class EtapaDoModeloConfiguration : IEntityTypeConfiguration<EtapaDoModelo>
{
	public void Configure(EntityTypeBuilder<EtapaDoModelo> builder)
	{
		// O Id nasce no construtor: sem isto o EF trata uma etapa nova como existente e tenta um UPDATE.
		builder.Property(etapa => etapa.Id).ValueGeneratedNever();

		builder.Property(etapa => etapa.Nome).HasMaxLength(EtapaDoModelo.NomeMaximo);
		builder.Property(etapa => etapa.Instrucoes).HasMaxLength(EtapaDoModelo.InstrucoesMaxima);

		// O setor responsável pode deixar de existir sem apagar o modelo: sem FK.
		builder.Property(etapa => etapa.Itens)
			.HasField("_itens")
			.UsePropertyAccessMode(PropertyAccessMode.Field)
			.HasMaxLength(ListasEmTexto.TamanhoDosItens)
			.HasColumnName("ds_itens")
			.HasConversion(ListasEmTexto.ConversorDeTextos, ListasEmTexto.ComparadorDeTextos);

		builder.Property(etapa => etapa.Dependencias)
			.HasField("_dependencias")
			.UsePropertyAccessMode(PropertyAccessMode.Field)
			.HasMaxLength(ListasEmTexto.TamanhoDosIds)
			.HasColumnName("ds_dependencias")
			.HasConversion(ListasEmTexto.ConversorDeIds, ListasEmTexto.ComparadorDeIds);

		builder.HasIndex(etapa => new { etapa.ModeloId, etapa.Ordem });
	}
}
