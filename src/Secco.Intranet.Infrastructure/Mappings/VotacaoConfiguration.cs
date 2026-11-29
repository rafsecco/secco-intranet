using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Votacoes;

namespace Secco.Intranet.Infrastructure.Mappings;

/// <summary>
/// Mapeamento de <see cref="Votacao"/>. Nomes de tabela/colunas vêm da convention (ADR-0017);
/// aqui só o que ela não decide.
/// </summary>
internal sealed class VotacaoConfiguration : IEntityTypeConfiguration<Votacao>
{
	public void Configure(EntityTypeBuilder<Votacao> builder)
	{
		// Uma votação por publicação; apagar a publicação leva a votação junto.
		builder
			.HasOne<Publicacao>()
			.WithOne()
			.HasForeignKey<Votacao>(votacao => votacao.PublicacaoId)
			.OnDelete(DeleteBehavior.Cascade);

		builder.HasIndex(votacao => votacao.PublicacaoId).IsUnique();

		// Detecta a votação alterada entre a leitura e a gravação.
		builder.Property(votacao => votacao.Versao).IsConcurrencyToken();

		builder
			.HasMany(votacao => votacao.Opcoes)
			.WithOne()
			.HasForeignKey(opcao => opcao.VotacaoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder.Navigation(votacao => votacao.Opcoes).UsePropertyAccessMode(PropertyAccessMode.Field);
	}
}

/// <summary>Mapeamento de <see cref="OpcaoDaVotacao"/>.</summary>
internal sealed class OpcaoDaVotacaoConfiguration : IEntityTypeConfiguration<OpcaoDaVotacao>
{
	public void Configure(EntityTypeBuilder<OpcaoDaVotacao> builder)
	{
		// O Id nasce no construtor: sem isto o EF trata uma opção nova como existente e tenta um UPDATE.
		builder.Property(opcao => opcao.Id).ValueGeneratedNever();

		builder.Property(opcao => opcao.Texto).HasMaxLength(Votacao.OpcaoMaxima);

		builder.HasIndex(opcao => opcao.VotacaoId);
	}
}

/// <summary>Mapeamento de <see cref="ParticipacaoNaVotacao"/>: quem votou, sem dizer em quê.</summary>
internal sealed class ParticipacaoNaVotacaoConfiguration : IEntityTypeConfiguration<ParticipacaoNaVotacao>
{
	public void Configure(EntityTypeBuilder<ParticipacaoNaVotacao> builder)
	{
		builder.Property(participacao => participacao.Id).ValueGeneratedNever();

		builder
			.HasOne<Votacao>()
			.WithMany()
			.HasForeignKey(participacao => participacao.VotacaoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		// A garantia final de um voto por pessoa, mesmo se a trava da linha falhar.
		builder.HasIndex(participacao => new { participacao.VotacaoId, participacao.UsuarioId }).IsUnique();
	}
}

/// <summary>Mapeamento de <see cref="VotoAberto"/>: o voto nominal, só de votação aberta.</summary>
internal sealed class VotoAbertoConfiguration : IEntityTypeConfiguration<VotoAberto>
{
	/// <summary>Até 10 opções: 36 caracteres por id mais o separador.</summary>
	private const int TamanhoDasOpcoes = Votacao.MaximoDeOpcoes * 37;

	public void Configure(EntityTypeBuilder<VotoAberto> builder)
	{
		builder.Property(voto => voto.Id).ValueGeneratedNever();

		builder
			.HasOne<Votacao>()
			.WithMany()
			.HasForeignKey(voto => voto.VotacaoId)
			.IsRequired()
			.OnDelete(DeleteBehavior.Cascade);

		builder.Property(voto => voto.Nome).HasMaxLength(CasoDeProcessoConfiguration.NomeDoAutorMaximo);

		builder.Property(voto => voto.Opcoes)
			.HasMaxLength(TamanhoDasOpcoes)
			.HasColumnName("ds_opcoes")
			.HasConversion(ListasEmTexto.ConversorDeIds, ListasEmTexto.ComparadorDeIds);

		builder.HasIndex(voto => new { voto.VotacaoId, voto.UsuarioId }).IsUnique();
	}
}
