using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Secco.Intranet.Domain.Acesso;

namespace Secco.Intranet.Infrastructure.Mappings;

/// <summary>
/// Mapeamento de <see cref="PreVisualizacao"/>. Nomes de tabela/colunas vêm da convention
/// (ADR-0017); aqui só o que ela não decide.
/// </summary>
internal sealed class PreVisualizacaoConfiguration : IEntityTypeConfiguration<PreVisualizacao>
{
	public void Configure(EntityTypeBuilder<PreVisualizacao> builder)
	{
		builder.Property(previa => previa.QuemVe).HasMaxLength(64);
		builder.Property(previa => previa.RotuloDoAlvo).HasMaxLength(256);
		builder.Property(previa => previa.Perfis).HasMaxLength(4000);
		builder.Property(previa => previa.AvisoDaConta).HasMaxLength(200);

		// Uma pré-visualização por pessoa.
		builder.HasIndex(previa => previa.QuemVe).IsUnique();
	}
}
