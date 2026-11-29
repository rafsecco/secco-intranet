using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Votacoes;
using Secco.Intranet.Tests.Support;
using Secco.SharedKernel.Pagination;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Votar, encerrar, mudar prazo, resultado e dados do Mural, com repositórios em memória.</summary>
public class VotacaoHandlersTests
{
	private static readonly DateTimeOffset Inicio = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

	private sealed class TrilhaFalsa : ITrilhaDeAuditoria
	{
		public List<RegistroDeAuditoria> Registros { get; } = [];

		public Task RegistrarAsync(RegistroDeAuditoria registro, CancellationToken cancellationToken = default)
		{
			Registros.Add(registro);

			return Task.CompletedTask;
		}
	}

	private sealed class PublicacoesEmMemoria : IPublicacaoRepository
	{
		public Dictionary<Guid, PublicacaoComSetor> Itens { get; } = [];

		public bool GravacaoFunciona { get; set; } = true;

		public Task AddAsync(Publicacao publicacao, CancellationToken cancellationToken = default) => Task.CompletedTask;

		public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

		public Task<bool> TentarGravarAsync(CancellationToken cancellationToken = default) => Task.FromResult(GravacaoFunciona);

		public Task<PublicacaoComSetor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
			Task.FromResult(Itens.GetValueOrDefault(id));

		public Task<PagedResult<PublicacaoDto>> ListarNoMuralAsync(MuralCriteria criteria, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();

		public Task<IReadOnlyList<PublicacaoDto>> ListarDoSetorAsync(string setorSlug, CancellationToken cancellationToken = default) =>
			throw new NotSupportedException();
	}

	private sealed class VotacoesEmMemoria : IVotacaoRepository
	{
		public List<Votacao> Votacoes { get; } = [];

		public List<ParticipacaoNaVotacao> Participacoes { get; } = [];

		public List<VotoAberto> Votos { get; } = [];

		public bool GravacaoFunciona { get; set; } = true;

		public int ConsultasDoMural { get; private set; }

		public Task<T> ComVotacaoTravadaAsync<T>(Guid votacaoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default) => acao(ct);

		public Task AddAsync(Votacao votacao, CancellationToken ct = default)
		{
			Votacoes.Add(votacao);

			return Task.CompletedTask;
		}

		public void Adicionar(Votacao votacao) => Votacoes.Add(votacao);

		public void Remover(Votacao votacao) => Votacoes.Remove(votacao);

		public Task<Votacao?> GetPorPublicacaoAsync(Guid publicacaoId, CancellationToken ct = default) =>
			Task.FromResult(Votacoes.FirstOrDefault(v => v.PublicacaoId == publicacaoId));

		public Task<IReadOnlyDictionary<Guid, Votacao>> ListarPorPublicacoesAsync(IReadOnlyCollection<Guid> publicacoes, CancellationToken ct = default)
		{
			ConsultasDoMural++;

			return Task.FromResult<IReadOnlyDictionary<Guid, Votacao>>(
				Votacoes.Where(v => publicacoes.Contains(v.PublicacaoId)).ToDictionary(v => v.PublicacaoId));
		}

		public Task<ParticipacaoNaVotacao?> ParticipacaoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
			Task.FromResult(Participacoes.FirstOrDefault(p => p.VotacaoId == votacaoId && p.UsuarioId == usuarioId));

		public Task<IReadOnlySet<Guid>> VotacoesEmQueParticipouAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default)
		{
			ConsultasDoMural++;

			return Task.FromResult<IReadOnlySet<Guid>>(
				Participacoes.Where(p => p.UsuarioId == usuarioId && votacoes.Contains(p.VotacaoId)).Select(p => p.VotacaoId).ToHashSet());
		}

		public Task<VotoAberto?> VotoAbertoAsync(Guid votacaoId, Guid usuarioId, CancellationToken ct = default) =>
			Task.FromResult(Votos.FirstOrDefault(v => v.VotacaoId == votacaoId && v.UsuarioId == usuarioId));

		public Task<IReadOnlyList<VotoAberto>> VotosAbertosAsync(Guid votacaoId, CancellationToken ct = default) =>
			Task.FromResult<IReadOnlyList<VotoAberto>>(Votos.Where(v => v.VotacaoId == votacaoId).ToList());

		public Task<IReadOnlyDictionary<Guid, VotoAberto>> VotosAbertosDoUsuarioAsync(Guid usuarioId, IReadOnlyCollection<Guid> votacoes, CancellationToken ct = default)
		{
			ConsultasDoMural++;

			return Task.FromResult<IReadOnlyDictionary<Guid, VotoAberto>>(
				Votos.Where(v => v.UsuarioId == usuarioId && votacoes.Contains(v.VotacaoId)).ToDictionary(v => v.VotacaoId));
		}

		public void Adicionar(ParticipacaoNaVotacao participacao) => Participacoes.Add(participacao);

		public void Adicionar(VotoAberto voto) => Votos.Add(voto);

		public void Remover(VotoAberto voto) => Votos.Remove(voto);

		public Task<bool> TentarGravarAsync(CancellationToken ct = default) => Task.FromResult(GravacaoFunciona);

		public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
	}

	private sealed class Cenario
	{
		public FakeTimeProvider Tempo { get; } = new(Inicio);

		public PublicacoesEmMemoria Publicacoes { get; } = new();

		public VotacoesEmMemoria Votacoes { get; } = new();

		public TrilhaFalsa Trilha { get; } = new();

		public VotarHandler Votar => new(Publicacoes, Votacoes, Trilha, Tempo);

		public EncerrarVotacaoHandler Encerrar => new(Publicacoes, Votacoes, Trilha, Tempo);

		public MudarPrazoDaVotacaoHandler MudarPrazo => new(Publicacoes, Votacoes, Trilha, Tempo);

		public ObterResultadoDaVotacaoHandler Resultado => new(Publicacoes, Votacoes, Tempo);

		public MontarVotacoesDoMuralHandler Mural => new(Votacoes, Tempo);

		/// <summary>Publica uma votação (publicação + votação) no ar e a registra nos repositórios.</summary>
		public (Publicacao Publicacao, Votacao Votacao) Nova(
			bool secreta = false,
			bool multipla = false,
			DateTimeOffset? encerraEm = null,
			string dono = "financeiro",
			Visibilidade visibilidade = Visibilidade.Empresa,
			DateTimeOffset? publicadoEm = null,
			DateTimeOffset? expiraEm = null,
			bool arquivada = false,
			bool comVotacao = true)
		{
			var publicacao = new Publicacao(
				Guid.NewGuid(), "Qual dia?", null, TipoPublicacao.Votacao, visibilidade,
				PrioridadePublicacao.Normal, publicadoEm ?? Inicio.AddDays(-1), expiraEm, "quem.publicou");

			if (arquivada)
			{
				publicacao.Arquivar();
			}

			Votacao? votacao = null;

			if (comVotacao)
			{
				votacao = new Votacao(publicacao.Id, ["Segunda", "Terça", "Quarta"], secreta, multipla, encerraEm, Inicio);
				Votacoes.Votacoes.Add(votacao);
			}

			Publicacoes.Itens[publicacao.Id] = new PublicacaoComSetor(publicacao, "Financeiro", dono, null, votacao?.Id);

			return (publicacao, votacao!);
		}
	}

	private static Eleitor Leitor(Guid? id = null, bool modoAberto = false, params string[] slugs) =>
		new(id ?? Guid.NewGuid(), "Maria Teste", slugs, modoAberto);

	private static IReadOnlySet<Guid> Escolha(Votacao votacao, params int[] indices) =>
		indices.Select(i => votacao.Opcoes[i].Id).ToHashSet();

	private static Organizador Escritor(params string[] slugs) =>
		new(new HashSet<string>(slugs, StringComparer.OrdinalIgnoreCase), false);

	// --- Votar -------------------------------------------------------------------------------------

	[Fact]
	public async Task Votar_PublicacaoInexistente_NotFound()
	{
		var c = new Cenario();

		var r = await c.Votar.HandleAsync(new VotarCommand(Guid.NewGuid(), new HashSet<Guid> { Guid.NewGuid() }, Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	[Fact]
	public async Task Votar_PublicacaoSemVotacao_NotFound()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova(comVotacao: false);

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, new HashSet<Guid> { Guid.NewGuid() }, Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	[Fact]
	public async Task Votar_Agendada_NotFound()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(publicadoEm: Inicio.AddDays(1));

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	[Fact]
	public async Task Votar_Expirada_NotFound()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(expiraEm: Inicio.AddHours(1));
		c.Tempo.Advance(TimeSpan.FromHours(2));

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	[Fact]
	public async Task Votar_Arquivada_NotFound_ResultadoContinua()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(arquivada: true);

		var voto = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));
		var resultado = await c.Resultado.HandleAsync(publicacao.Id, Escritor("financeiro"));

		voto.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
		resultado.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Votar_ForaDoPublicoDoEleitor_NotFound()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(visibilidade: Visibilidade.Setor, dono: "financeiro");

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor(slugs: "rh")));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	[Fact]
	public async Task Votar_DoPublico_Aceita()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(visibilidade: Visibilidade.Setor, dono: "financeiro");

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor(slugs: "FINANCEIRO")));

		r.IsSuccess.Should().BeTrue();
		votacao.Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Votar_ModoAberto_VeTudo()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(visibilidade: Visibilidade.Setor, dono: "financeiro");

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor(modoAberto: true)));

		r.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Votar_DepoisDoPrazo_Recusa_Encerrada()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(encerraEm: Inicio.AddHours(1));
		c.Tempo.Advance(TimeSpan.FromHours(2));

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("A votação está encerrada."));
		c.Trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task Votar_MultiplaSemNenhuma_Recusa()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova(multipla: true);

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, new HashSet<Guid>(), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("Escolha pelo menos uma opção."));
	}

	[Fact]
	public async Task Votar_OpcaoDeOutraVotacao_Recusa()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();
		var (_, outra) = c.Nova();

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(outra, 0), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("Opção inválida."));
	}

	[Fact]
	public async Task Votar_Aberta_GravaParticipacaoEVotoNominal_ETroca()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova();
		var leitor = Leitor();

		(await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), leitor))).IsSuccess.Should().BeTrue();
		(await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 1), leitor))).IsSuccess.Should().BeTrue();

		c.Votacoes.Participacoes.Should().ContainSingle();
		c.Votacoes.Votos.Should().ContainSingle().Which.Opcoes.Should().Equal(votacao.Opcoes[1].Id);
		votacao.Opcoes.Select(o => o.Votos).Should().Equal(0, 1, 0);
		votacao.Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Votar_SecretaDeNovo_Recusa_JaVotou()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(secreta: true);
		var leitor = Leitor();

		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), leitor));
		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 1), leitor));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("Você já votou."));
		c.Votacoes.Votos.Should().BeEmpty("a votação secreta nunca guarda a escolha");
		votacao.Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Votar_BancoRecusaAGravacao_VotoRecusado_JaVotou()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova();
		c.Votacoes.GravacaoFunciona = false;

		var r = await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("Você já votou."));
		c.Trilha.Registros.Should().BeEmpty();
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Auditoria_SecretaEAberta_SemOpcao(bool secreta)
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(secreta: secreta);
		var escolhida = votacao.Opcoes[1];

		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 1), Leitor()));

		var registro = c.Trilha.Registros.Should().ContainSingle().Subject;
		registro.Verbo.Should().Be(VerbosDeAuditoria.VotacaoVotar);
		registro.Verbo.Should().Be("votacao.votar");
		registro.Recurso.Should().Be(RecursosDeAuditoria.Votacao);
		registro.RecursoId.Should().Be(votacao.Id.ToString());
		registro.Metadata.Should().Be($"{{\"publicacaoId\":\"{publicacao.Id}\"}}");

		foreach (var opcao in votacao.Opcoes)
		{
			registro.Metadata.Should().NotContain(opcao.Id.ToString());
			registro.Metadata.Should().NotContain(opcao.Texto);
		}

		registro.Metadata.Should().NotContain(escolhida.Id.ToString());
	}

	// --- Encerrar e prazo --------------------------------------------------------------------------

	[Fact]
	public async Task Encerrar_QuemEscreveNoSetor_Encerra_EAudita()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova();

		var r = await c.Encerrar.HandleAsync(publicacao.Id, Escritor("financeiro"));

		r.IsSuccess.Should().BeTrue();
		votacao.Encerrada(c.Tempo.GetUtcNow()).Should().BeTrue();
		c.Trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("votacao.encerrar");
	}

	[Fact]
	public async Task Encerrar_Administrador_Encerra()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();

		var r = await c.Encerrar.HandleAsync(publicacao.Id, new Organizador(new HashSet<string>(), true));

		r.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Encerrar_SemEscritaNoSetorDono_NotFound()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova();

		var r = await c.Encerrar.HandleAsync(publicacao.Id, Escritor("rh"));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
		votacao.EncerradaEm.Should().BeNull();
	}

	[Fact]
	public async Task Encerrar_JaEncerrada_Recusa()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();
		await c.Encerrar.HandleAsync(publicacao.Id, Escritor("financeiro"));

		var r = await c.Encerrar.HandleAsync(publicacao.Id, Escritor("financeiro"));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("A votação está encerrada."));
	}

	[Fact]
	public async Task MudarPrazo_NoFuturo_Muda_EAudita()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(encerraEm: Inicio.AddDays(1));
		var novo = Inicio.AddDays(5);

		var r = await c.MudarPrazo.HandleAsync(publicacao.Id, novo, Escritor("financeiro"));

		r.IsSuccess.Should().BeTrue();
		votacao.EncerraEm.Should().Be(novo);
		c.Trilha.Registros.Should().ContainSingle().Which.Verbo.Should().Be("votacao.prazo");
	}

	[Fact]
	public async Task MudarPrazo_NoPassado_Recusa()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();

		var r = await c.MudarPrazo.HandleAsync(publicacao.Id, Inicio.AddHours(-1), Escritor("financeiro"));

		r.Error.Should().Be(IntranetErrors.Votacoes.VotoRecusado("O prazo da votação precisa estar no futuro."));
	}

	[Fact]
	public async Task MudarPrazo_SemEscritaNoSetorDono_NotFound()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();

		var r = await c.MudarPrazo.HandleAsync(publicacao.Id, Inicio.AddDays(2), Escritor("rh"));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	// --- Resultado ---------------------------------------------------------------------------------

	[Fact]
	public async Task Resultado_Aberta_TrazQuemVotou_Secreta_NaoTraz()
	{
		var c = new Cenario();
		var (abertaPub, aberta) = c.Nova();
		var (secretaPub, secreta) = c.Nova(secreta: true);

		await c.Votar.HandleAsync(new VotarCommand(abertaPub.Id, Escolha(aberta, 0), Leitor()));
		await c.Votar.HandleAsync(new VotarCommand(secretaPub.Id, Escolha(secreta, 0), Leitor()));

		var daAberta = (await c.Resultado.HandleAsync(abertaPub.Id, Escritor("financeiro"))).Value;
		var daSecreta = (await c.Resultado.HandleAsync(secretaPub.Id, Escritor("financeiro"))).Value;

		daAberta.Opcoes[0].QuemVotou.Should().Equal("Maria Teste");
		daAberta.Opcoes[1].QuemVotou.Should().BeEmpty();
		daAberta.Participantes.Should().Be(1);
		daAberta.Pergunta.Should().Be("Qual dia?");
		daAberta.SetorSlug.Should().Be("financeiro");
		daSecreta.Opcoes.Should().OnlyContain(o => o.QuemVotou == null);
		daSecreta.Opcoes[0].Votos.Should().Be(1);
	}

	[Fact]
	public async Task Resultado_SemEscritaNoSetorDono_NotFound()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();

		var r = await c.Resultado.HandleAsync(publicacao.Id, Escritor("rh"));

		r.Error.Should().Be(IntranetErrors.Votacoes.NotFound);
	}

	// --- Mural -------------------------------------------------------------------------------------

	[Fact]
	public async Task Mural_Aberta_ContagemSoDepoisDeVotar()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova();
		var leitor = Leitor();
		var outro = Leitor();
		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 2), outro));

		var antes = (await c.Mural.HandleAsync([publicacao.Id], leitor))[publicacao.Id];
		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), leitor));
		var depois = (await c.Mural.HandleAsync([publicacao.Id], leitor))[publicacao.Id];

		antes.JaVotou.Should().BeFalse();
		antes.PodeVotar.Should().BeTrue();
		antes.Opcoes.Should().OnlyContain(o => o.Votos == null);
		antes.Participantes.Should().Be(1);
		depois.JaVotou.Should().BeTrue();
		depois.PodeVotar.Should().BeTrue("na votação aberta o voto pode ser trocado");
		depois.MinhasOpcoes.Should().BeEquivalentTo([votacao.Opcoes[0].Id]);
		depois.Opcoes.Select(o => o.Votos).Should().Equal(1, 0, 1);
	}

	[Fact]
	public async Task Mural_Aberta_Encerrada_MostraContagemAQuemNaoVotou()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(encerraEm: Inicio.AddHours(1));
		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), Leitor()));
		c.Tempo.Advance(TimeSpan.FromHours(2));

		var dto = (await c.Mural.HandleAsync([publicacao.Id], Leitor()))[publicacao.Id];

		dto.Encerrada.Should().BeTrue();
		dto.PodeVotar.Should().BeFalse();
		dto.Opcoes.Select(o => o.Votos).Should().Equal(1, 0, 0);
	}

	[Fact]
	public async Task Mural_Secreta_NuncaContagem_EncerradaTambem()
	{
		var c = new Cenario();
		var (publicacao, votacao) = c.Nova(secreta: true, encerraEm: Inicio.AddHours(1));
		var leitor = Leitor();
		await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), leitor));

		var votou = (await c.Mural.HandleAsync([publicacao.Id], leitor))[publicacao.Id];
		c.Tempo.Advance(TimeSpan.FromHours(2));
		var encerrada = (await c.Mural.HandleAsync([publicacao.Id], leitor))[publicacao.Id];

		votou.JaVotou.Should().BeTrue();
		votou.PodeVotar.Should().BeFalse();
		votou.MinhasOpcoes.Should().BeEmpty("a secreta não guarda a escolha");
		votou.Opcoes.Should().OnlyContain(o => o.Votos == null);
		encerrada.Encerrada.Should().BeTrue();
		encerrada.Opcoes.Should().OnlyContain(o => o.Votos == null);
		encerrada.Participantes.Should().Be(1);
	}

	[Fact]
	public async Task Mural_PublicacaoSemVotacao_FicaDeFora()
	{
		var c = new Cenario();
		var (comVotacao, _) = c.Nova();
		var (semVotacao, _) = c.Nova(comVotacao: false);

		var r = await c.Mural.HandleAsync([comVotacao.Id, semVotacao.Id], Leitor());

		r.Keys.Should().BeEquivalentTo([comVotacao.Id]);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(40)]
	public async Task Mural_QuantidadeDeConsultasNaoDependeDoNumeroDePublicacoes(int quantidade)
	{
		var c = new Cenario();
		var leitor = Leitor();
		var ids = new List<Guid>();

		for (var i = 0; i < quantidade; i++)
		{
			var (publicacao, votacao) = c.Nova(secreta: i % 2 == 0);
			ids.Add(publicacao.Id);
			await c.Votar.HandleAsync(new VotarCommand(publicacao.Id, Escolha(votacao, 0), leitor));
		}

		var antes = c.Votacoes.ConsultasDoMural;
		var r = await c.Mural.HandleAsync(ids, leitor);

		r.Should().HaveCount(quantidade);
		(c.Votacoes.ConsultasDoMural - antes).Should().Be(3, "uma consulta para as votações, uma para as participações e uma para os votos abertos");
	}

	// --- Edição concorrente ------------------------------------------------------------------------

	[Fact]
	public async Task Editar_VotoEntrouDuranteAEdicao_MudouDuranteAEdicao()
	{
		var c = new Cenario();
		var (publicacao, _) = c.Nova();
		c.Publicacoes.GravacaoFunciona = false;

		var handler = new EditarPublicacaoHandler(
			c.Publicacoes, new IntranetOptions(), c.Trilha, new ProcessadorDeImagemFalso(), new ArquivoStoreFalso(),
			new ImagemNoTextoRepositorioFalso(), new LoggerCapturador<EditarPublicacaoHandler>(),
			new SetorRepositorioVazioFalso(), c.Votacoes, c.Tempo);

		var r = await handler.HandleAsync(new EditarPublicacaoCommand(
			publicacao.Id, new HashSet<string>(["financeiro"]), true, "Qual dia?", null, TipoPublicacao.Votacao,
			Visibilidade.Empresa, PrioridadePublicacao.Normal, Inicio.AddDays(-1), null,
			Votacao: new DadosDaVotacao(["Segunda", "Terça", "Quarta"], false, false, null)));

		r.Error.Should().Be(IntranetErrors.Votacoes.MudouDuranteAEdicao);
		c.Trilha.Registros.Should().BeEmpty("a edição não foi gravada");
	}
}
