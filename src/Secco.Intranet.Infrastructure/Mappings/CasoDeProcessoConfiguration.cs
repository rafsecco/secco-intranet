using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Secco.Intranet.Domain.Processos;

namespace Secco.Intranet.Infrastructure.Mappings;

/// <summary>
/// Mapeamento de <see cref="CasoDeProcesso"/>. Nomes de tabela/colunas vêm da convention (ADR-0017);
/// aqui só o que ela não decide. O <see cref="Autor"/> é um tipo complexo: duas colunas por autor.
/// </summary>
internal sealed class CasoDeProcessoConfiguration : IEntityTypeConfiguration<CasoDeProcesso>
{
	/// <summary>Tamanho máximo do nome de uma pessoa gravado junto de uma ação (o mesmo dos demais cadastros).</summary>
	internal const int NomeDoAutorMaximo = 256;

	/// <summary>Dá os nomes de coluna da convenção às duas colunas de um <see cref="Autor"/> (tipo complexo).</summary>
	internal static void NomearAutor(ComplexPropertyBuilder<Autor> autor, string prefixo)
	{
		autor.Property(a => a.UsuarioId).HasColumnName($"{prefixo}_usuario_id");
		autor.Property(a => a.Nome).HasMaxLength(NomeDoAutorMaximo).HasColumnName($"ds_{prefixo}_nome");
	}

	public void Configure(EntityTypeBuilder<CasoDeProcesso> builder)
	{
		// Sem navegação para o modelo: só a FK. O modelo com caso não pode ser apagado.
		builder
			.HasOne<ModeloDeProcesso>()
			.WithMany()
			.HasForeignKey(caso => caso.ModeloId)
			.OnDelete(DeleteBehavior.Restrict);

		// Detecta o caso alterado entre a leitura e a gravação (o aviso de atraso depende disso).
		builder.Property(caso => caso.Versao).IsConcurrencyToken();

		builder.Property(caso => caso.NomeDoModelo).HasMaxLength(ModeloDeProcesso.NomeMaximo);
		builder.Property(caso => caso.Titulo).HasMaxLength(CasoDeProcesso.TituloMaximo);
		builder.Property(caso => caso.Descricao).HasMaxLength(CasoDeProcesso.DescricaoMaxima);
		builder.Property(caso => caso.MotivoDoCancelamento).HasMaxLength(CasoDeProcesso.MotivoMaximo);

		// Único autor mapeado com OwnsOne: o EF não indexa propriedade de tipo complexo, e "Meus casos"
		// busca por quem abriu. As colunas ficam em tb_casos_de_processo, como no tipo complexo.
		builder.OwnsOne(caso => caso.AbertoPor, autor =>
		{
			autor.Property(a => a.UsuarioId).HasColumnName("aberto_por_usuario_id");
			autor.Property(a => a.Nome).HasMaxLength(NomeDoAutorMaximo).HasColumnName("ds_aberto_por_nome");
			autor.HasIndex(a => a.UsuarioId);

			// Chave compartilhada com o caso (mesma tabela): a convention nomearia a coluna da FK diferente da do Id.
			autor.WithOwner().HasForeignKey("Id");
			autor.Property<Guid>("Id").HasColumnName("id_pk_caso_de_processo");
		});

		builder.Navigation(caso => caso.AbertoPor).IsRequired();

		// Etapas, comentários e anexos pertencem ao caso: vão e vêm com ele. Acesso pelo campo,
		// porque as propriedades públicas são somente leitura.
		builder
			.HasMany(caso => caso.Etapas)
			.WithOne()
			.HasForeignKey(etapa => etapa.CasoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder
			.HasMany(caso => caso.Comentarios)
			.WithOne()
			.HasForeignKey(comentario => comentario.CasoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder
			.HasMany(caso => caso.Anexos)
			.WithOne()
			.HasForeignKey(anexo => anexo.CasoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder.Navigation(caso => caso.Etapas).UsePropertyAccessMode(PropertyAccessMode.Field);
		builder.Navigation(caso => caso.Comentarios).UsePropertyAccessMode(PropertyAccessMode.Field);
		builder.Navigation(caso => caso.Anexos).UsePropertyAccessMode(PropertyAccessMode.Field);


		// Varredura de casos em andamento.
		builder.HasIndex(caso => new { caso.Estado, caso.TerminadoEm });
	}
}

/// <summary>Mapeamento de <see cref="EtapaDoCaso"/>.</summary>
internal sealed class EtapaDoCasoConfiguration : IEntityTypeConfiguration<EtapaDoCaso>
{
	public void Configure(EntityTypeBuilder<EtapaDoCaso> builder)
	{
		// O Id nasce no construtor: sem isto o EF trata uma etapa nova como existente e tenta um UPDATE.
		builder.Property(etapa => etapa.Id).ValueGeneratedNever();

		// O setor responsável pode deixar de existir sem apagar o caso: sem FK, o nome fica na cópia.
		builder.Property(etapa => etapa.Nome).HasMaxLength(EtapaDoModelo.NomeMaximo);
		builder.Property(etapa => etapa.NomeDoSetor).HasMaxLength(256);
		builder.Property(etapa => etapa.Instrucoes).HasMaxLength(EtapaDoModelo.InstrucoesMaxima);
		builder.Property(etapa => etapa.ComentarioDaConclusao).HasMaxLength(CasoDeProcesso.ComentarioMaximo);

		builder.Property(etapa => etapa.Dependencias)
			.HasField("_dependencias")
			.UsePropertyAccessMode(PropertyAccessMode.Field)
			.HasMaxLength(ListasEmTexto.TamanhoDosIds)
			.HasColumnName("ds_dependencias")
			.HasConversion(ListasEmTexto.ConversorDeIds, ListasEmTexto.ComparadorDeIds);

		builder.ComplexProperty(etapa => etapa.ConcluidaPor, autor => CasoDeProcessoConfiguration.NomearAutor(autor, "concluida_por"));

		builder
			.HasMany(etapa => etapa.Itens)
			.WithOne()
			.HasForeignKey(item => item.EtapaId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder.Navigation(etapa => etapa.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);

		// A lista de pendências do setor busca por setor responsável e estado.
		builder.HasIndex(etapa => new { etapa.SetorResponsavelId, etapa.Estado });

		builder.HasIndex(etapa => etapa.CasoId);
	}
}

/// <summary>Mapeamento de <see cref="ItemDaEtapa"/>.</summary>
internal sealed class ItemDaEtapaConfiguration : IEntityTypeConfiguration<ItemDaEtapa>
{
	public void Configure(EntityTypeBuilder<ItemDaEtapa> builder)
	{
		builder.Property(item => item.Id).ValueGeneratedNever();

		builder.Property(item => item.Texto).HasMaxLength(EtapaDoModelo.ItemMaximo);

		builder.ComplexProperty(item => item.MarcadoPor, autor => CasoDeProcessoConfiguration.NomearAutor(autor, "marcado_por"));

		builder.HasIndex(item => new { item.EtapaId, item.Indice }).IsUnique();
	}
}

/// <summary>Mapeamento de <see cref="ComentarioDoCaso"/>.</summary>
internal sealed class ComentarioDoCasoConfiguration : IEntityTypeConfiguration<ComentarioDoCaso>
{
	public void Configure(EntityTypeBuilder<ComentarioDoCaso> builder)
	{
		builder.Property(comentario => comentario.Id).ValueGeneratedNever();

		builder.Property(comentario => comentario.Texto).HasMaxLength(CasoDeProcesso.ComentarioMaximo);

		builder.ComplexProperty(comentario => comentario.Autor, autor => CasoDeProcessoConfiguration.NomearAutor(autor, "autor"));

		builder.HasIndex(comentario => comentario.CasoId);
	}
}

/// <summary>Mapeamento de <see cref="AnexoDoCaso"/>.</summary>
internal sealed class AnexoDoCasoConfiguration : IEntityTypeConfiguration<AnexoDoCaso>
{
	public void Configure(EntityTypeBuilder<AnexoDoCaso> builder)
	{
		builder.Property(anexo => anexo.Id).ValueGeneratedNever();

		// A etapa do anexo é opcional e só informativa: sem FK (dois caminhos de cascata a partir do caso).
		builder.Property(anexo => anexo.NomeDoArquivo).HasMaxLength(512);
		builder.Property(anexo => anexo.TipoDeConteudo).HasMaxLength(128);
		builder.Property(anexo => anexo.CaminhoRelativo).HasMaxLength(256);
		builder.Property(anexo => anexo.ChaveEmbrulhada).HasMaxLength(256);

		builder.ComplexProperty(anexo => anexo.EnviadoPor, autor => CasoDeProcessoConfiguration.NomearAutor(autor, "enviado_por"));

		builder.HasIndex(anexo => anexo.CasoId);
	}
}
