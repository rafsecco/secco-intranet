using AwesomeAssertions;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Documentos;
using Secco.Intranet.Domain.Publicacoes;
using Secco.SharedKernel.Exceptions;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>
/// Invariantes do agregado. O estado "no ar" nasce aqui como pergunta ao relógio, e não
/// como coluna — é a decisão que dispensa job de expiração.
/// </summary>
public class PublicacaoTests
{
	private static readonly DateTimeOffset Agora = new(2026, 9, 5, 12, 0, 0, TimeSpan.Zero);

	private static Publicacao Criar(
		string titulo = "Recesso de fim de ano",
		string corpo = "O recesso vai de 23/12 a 02/01.",
		DateTimeOffset? publicadoEm = null,
		DateTimeOffset? expiraEm = null) =>
		new(Guid.NewGuid(), titulo, corpo, TipoPublicacao.Aviso, Visibilidade.Empresa,
			PrioridadePublicacao.Normal, publicadoEm ?? Agora, expiraEm, "teste");

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void Construtor_SemTitulo_Recusa(string titulo)
	{
		var criar = () => Criar(titulo: titulo);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void Criar_SemCorpo_Aceita(string corpo)
	{
		var publicacao = Criar(corpo: corpo);

		publicacao.Corpo.Should().BeEmpty();
	}

	[Fact]
	public void Criar_SemTitulo_ContinuaRecusando()
	{
		var criar = () => Criar(titulo: "  ");

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void DefinirImagem_GuardaEDevolveOAnterior()
	{
		var publicacao = Criar();

		publicacao.DefinirImagem("mural/imagens/a.bin", "chave-a", "Cartaz").Should().BeNull();
		publicacao.DefinirImagem("mural/imagens/b.bin", "chave-b", null).Should().Be("mural/imagens/a.bin");

		publicacao.TemImagem.Should().BeTrue();
		publicacao.ImagemCaminhoRelativo.Should().Be("mural/imagens/b.bin");
		publicacao.ImagemChaveEmbrulhada.Should().Be("chave-b");
		publicacao.ImagemDescricao.Should().BeNull();
	}

	[Fact]
	public void RemoverImagem_LimpaOsTresCampos()
	{
		var publicacao = Criar();
		publicacao.DefinirImagem("mural/imagens/a.bin", "chave-a", "Cartaz");

		publicacao.RemoverImagem().Should().Be("mural/imagens/a.bin");

		publicacao.TemImagem.Should().BeFalse();
		publicacao.ImagemCaminhoRelativo.Should().BeNull();
		publicacao.ImagemChaveEmbrulhada.Should().BeNull();
		publicacao.ImagemDescricao.Should().BeNull();
	}

	[Fact]
	public void DefinirImagem_DescricaoAcimaDe300_Recusa()
	{
		var publicacao = Criar();

		var definir = () => publicacao.DefinirImagem("c", "k", new string('x', 301));

		definir.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void DescreverImagem_SemImagem_Recusa()
	{
		var publicacao = Criar();

		var descrever = () => publicacao.DescreverImagem("texto");

		descrever.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void DescreverImagem_EmBranco_ViraNula()
	{
		var publicacao = Criar();
		publicacao.DefinirImagem("c", "k", "antes");

		publicacao.DescreverImagem("   ");

		publicacao.ImagemDescricao.Should().BeNull();
	}

	[Fact]
	public void Construtor_SemSetor_Recusa()
	{
		var criar = () => new Publicacao(Guid.Empty, "T", "C", TipoPublicacao.Aviso,
			Visibilidade.Empresa, PrioridadePublicacao.Normal, Agora, null, "teste");

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Construtor_ComExpiracaoAntesDaEntradaNoAr_Recusa()
	{
		var criar = () => Criar(publicadoEm: Agora, expiraEm: Agora.AddMinutes(-1));

		criar.Should().Throw<DomainInvariantException>(
			"uma publicação que expira antes de nascer é erro de digitação, não regra de negócio");
	}

	[Fact]
	public void Construtor_ComExpiracaoIgualAEntradaNoAr_Recusa()
	{
		var criar = () => Criar(publicadoEm: Agora, expiraEm: Agora);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void EstaNoAr_Publicada_Sim() =>
		Criar(publicadoEm: Agora.AddHours(-1)).EstaNoAr(Agora).Should().BeTrue();

	[Fact]
	public void EstaNoAr_Agendada_Nao() =>
		Criar(publicadoEm: Agora.AddHours(1)).EstaNoAr(Agora).Should().BeFalse();

	[Fact]
	public void EstaNoAr_Expirada_Nao() =>
		Criar(publicadoEm: Agora.AddHours(-2), expiraEm: Agora.AddHours(-1))
			.EstaNoAr(Agora).Should().BeFalse();

	[Fact]
	public void EstaNoAr_ExpirandoExatamenteAgora_Nao() =>
		Criar(publicadoEm: Agora.AddHours(-2), expiraEm: Agora)
			.EstaNoAr(Agora).Should().BeFalse("a comparação é > e não >=");

	[Fact]
	public void EstaNoAr_Arquivada_Nao()
	{
		var publicacao = Criar(publicadoEm: Agora.AddHours(-1));

		publicacao.Arquivar();

		publicacao.EstaNoAr(Agora).Should().BeFalse();
	}

	[Fact]
	public void Editar_ComExpiracaoInvalida_Recusa()
	{
		var publicacao = Criar();

		var editar = () => publicacao.Editar("T", "C", TipoPublicacao.Aviso, Visibilidade.Empresa,
			PrioridadePublicacao.Normal, Agora, Agora.AddMinutes(-1));

		editar.Should().Throw<DomainInvariantException>("editar revalida as mesmas invariantes");
	}

	[Fact]
	public void Editar_CarimbaAtualizadoEm()
	{
		var publicacao = Criar();

		publicacao.Editar("Novo título", "Novo corpo", TipoPublicacao.Noticia, Visibilidade.Setor,
			PrioridadePublicacao.Importante, Agora, null);

		publicacao.AtualizadoEm.Should().NotBeNull();
		publicacao.Titulo.Should().Be("Novo título");
		publicacao.Visibilidade.Should().Be(Visibilidade.Setor);
	}

	private static Publicacao CriarComSetores(Visibilidade visibilidade, IReadOnlyCollection<Guid>? setores) =>
		new(Guid.NewGuid(), "Título", "Corpo", TipoPublicacao.Aviso, visibilidade,
			PrioridadePublicacao.Normal, Agora, null, "teste", setores);

	[Fact]
	public void SetoresEscolhidos_SemSetor_Lanca()
	{
		var criar = () => CriarComSetores(Visibilidade.SetoresEscolhidos, []);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void SetoresEscolhidos_51_Lanca()
	{
		var setores = Enumerable.Range(0, Publicacao.MaximoDeSetoresDoPublico + 1).Select(_ => Guid.NewGuid()).ToList();

		var criar = () => CriarComSetores(Visibilidade.SetoresEscolhidos, setores);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void SetoresEscolhidos_Repetido_Lanca()
	{
		var setor = Guid.NewGuid();

		var criar = () => CriarComSetores(Visibilidade.SetoresEscolhidos, [setor, setor]);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void SetoresEscolhidos_Validos_Guarda()
	{
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();

		var publicacao = CriarComSetores(Visibilidade.SetoresEscolhidos, [a, b]);

		publicacao.SetoresDoPublico.Select(s => s.SetorId).Should().BeEquivalentTo([a, b]);
		publicacao.SetoresDoPublico.Should().OnlyContain(s => s.PublicacaoId == publicacao.Id);
	}

	[Theory]
	[InlineData(Visibilidade.Setor)]
	[InlineData(Visibilidade.Empresa)]
	public void OutraVisibilidade_ComSetores_Lanca(Visibilidade visibilidade)
	{
		var criar = () => CriarComSetores(visibilidade, [Guid.NewGuid()]);

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Editar_TrocaOsSetoresDoPublico()
	{
		var antigo = Guid.NewGuid();
		var novo = Guid.NewGuid();
		var publicacao = CriarComSetores(Visibilidade.SetoresEscolhidos, [antigo]);

		publicacao.Editar("T", "C", TipoPublicacao.Aviso, Visibilidade.SetoresEscolhidos,
			PrioridadePublicacao.Normal, Agora, null, [novo]);

		publicacao.SetoresDoPublico.Select(s => s.SetorId).Should().BeEquivalentTo([novo]);
	}

	[Fact]
	public void Editar_ParaOutraVisibilidade_LimpaOsSetores()
	{
		var publicacao = CriarComSetores(Visibilidade.SetoresEscolhidos, [Guid.NewGuid()]);

		publicacao.Editar("T", "C", TipoPublicacao.Aviso, Visibilidade.Empresa,
			PrioridadePublicacao.Normal, Agora, null);

		publicacao.SetoresDoPublico.Should().BeEmpty();
	}

	[Fact]
	public void Editar_SetoresInvalidos_NaoMudaNada()
	{
		var antigo = Guid.NewGuid();
		var publicacao = CriarComSetores(Visibilidade.SetoresEscolhidos, [antigo]);

		var editar = () => publicacao.Editar("Outro", "C", TipoPublicacao.Aviso, Visibilidade.SetoresEscolhidos,
			PrioridadePublicacao.Normal, Agora, null, []);

		editar.Should().Throw<DomainInvariantException>();
		publicacao.Titulo.Should().Be("Título");
		publicacao.SetoresDoPublico.Select(s => s.SetorId).Should().BeEquivalentTo([antigo]);
	}

	[Fact]
	public void Documento_ComSetoresEscolhidos_Lanca()
	{
		var criar = () => new Documento(
			DonoDeDocumento.DoSetor(Guid.NewGuid()), "Política", null, "p.pdf", "application/pdf", 10,
			Visibilidade.SetoresEscolhidos, "caminho", "chave", "quem");

		criar.Should().Throw<DomainInvariantException>();
	}

	[Fact]
	public void Documento_AlterarParaSetoresEscolhidos_Lanca()
	{
		var documento = new Documento(
			DonoDeDocumento.DoSetor(Guid.NewGuid()), "Política", null, "p.pdf", "application/pdf", 10,
			Visibilidade.Setor, "caminho", "chave", "quem");

		var alterar = () => documento.AlterarVisibilidade(Visibilidade.SetoresEscolhidos);

		alterar.Should().Throw<DomainInvariantException>();
	}
}
