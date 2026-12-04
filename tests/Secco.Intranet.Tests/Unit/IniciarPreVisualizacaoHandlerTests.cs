using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Tests.Support;
using Secco.SharedKernel.Results;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Início da pré-visualização por perfis: o que grava, o que avisa e o que recusa.</summary>
public class IniciarPreVisualizacaoHandlerTests
{
	private static readonly Guid Ator = Guid.NewGuid();
	private static readonly Guid Alvo = Guid.NewGuid();

	private sealed class TrilhaObrigatoriaFalsa(Result resultado) : ITrilhaObrigatoria
	{
		public List<RegistroDeAuditoria> Registros { get; } = [];

		public Task<Result> RegistrarAsync(RegistroDeAuditoria registro, CancellationToken cancellationToken = default)
		{
			Registros.Add(registro);

			return Task.FromResult(resultado);
		}
	}

	private sealed class RepositorioEmMemoria : IPreVisualizacaoRepository
	{
		public List<PreVisualizacao> Linhas { get; } = [];

		public Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default) =>
			Task.FromResult(Linhas.FirstOrDefault(l => l.QuemVe == quemVe));

		public Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default)
		{
			Linhas.RemoveAll(l => l.QuemVe == nova.QuemVe);
			Linhas.Add(nova);

			return Task.CompletedTask;
		}

		public Task<PreVisualizacao?> RemoverDeAsync(string quemVe, CancellationToken cancellationToken = default)
		{
			var linha = Linhas.FirstOrDefault(l => l.QuemVe == quemVe);
			if (linha is not null)
			{
				Linhas.Remove(linha);
			}

			return Task.FromResult(linha);
		}
	}

	private sealed class Cenario
	{
		public GestaoDeAcessoFalsa Gestao { get; } = new();

		public TrilhaObrigatoriaFalsa Trilha { get; init; } = new(Result.Success());

		public RepositorioEmMemoria Repositorio { get; } = new();

		public FakeTimeProvider Relogio { get; } = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));

		public Guid? AtorId { get; init; } = Ator;

		public Task<Result> IniciarAsync(Guid? alvo = null) =>
			new IniciarPreVisualizacaoHandler(Gestao, Trilha, new AtorDeAcessoFalso(AtorId), Repositorio, Relogio)
				.HandleAsync(alvo ?? Alvo);
	}

	[Fact]
	public async Task HandleAsync_AlvoValido_GravaComPerfisEfetivosERegistraTrilha()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com", SituacaoDoUsuario.Ativo, "financeiro-user");
		c.Gestao.Usuarios[0] = c.Gestao.Usuarios[0] with { PerfisEfetivos = ["financeiro-user", "tenant-member"] };

		var resultado = await c.IniciarAsync();

		resultado.IsSuccess.Should().BeTrue();
		var linha = c.Repositorio.Linhas.Should().ContainSingle().Subject;
		linha.QuemVe.Should().Be(Ator.ToString());
		linha.AlvoId.Should().Be(Alvo);
		linha.ListaDePerfis().Should().BeEquivalentTo("financeiro-user", "tenant-member");
		linha.IniciadaEm.Should().Be(c.Relogio.GetUtcNow());
		var registro = c.Trilha.Registros.Should().ContainSingle().Subject;
		registro.Verbo.Should().Be(VerbosDeAuditoria.AcessoPreVisualizacaoIniciar);
		registro.RecursoId.Should().Be(Alvo.ToString());
	}

	[Fact]
	public async Task HandleAsync_SemPerfisEfetivos_UsaOsAtribuidos()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com", SituacaoDoUsuario.Ativo, "financeiro-user");

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().ListaDePerfis().Should().BeEquivalentTo("financeiro-user");
	}

	[Fact]
	public async Task HandleAsync_NomeEmBranco_RotuloEOEmail()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");
		c.Gestao.Usuarios[0] = c.Gestao.Usuarios[0] with { Nome = "  " };

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().RotuloDoAlvo.Should().Be("ana@exemplo.com");
	}

	[Fact]
	public async Task HandleAsync_ComNome_RotuloEONome()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");
		c.Gestao.Usuarios[0] = c.Gestao.Usuarios[0] with { Nome = "Ana Souza" };

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().RotuloDoAlvo.Should().Be("Ana Souza");
	}

	[Fact]
	public async Task HandleAsync_ContaAtiva_SemAviso()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().AvisoDaConta.Should().BeNull();
	}

	[Fact]
	public async Task HandleAsync_ContaDesativada_GravaOAviso()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com", SituacaoDoUsuario.Desativado);

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().AvisoDaConta.Should().Be("Conta desativada: hoje esta pessoa não consegue entrar.");
	}

	[Fact]
	public async Task HandleAsync_ContaBloqueada_GravaOAviso()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com", SituacaoDoUsuario.Bloqueado);

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().AvisoDaConta.Should()
			.Be("Conta bloqueada por tentativas de login: hoje esta pessoa não consegue entrar.");
	}

	[Fact]
	public async Task HandleAsync_VinculoSuspenso_GravaOAviso()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");
		c.Gestao.Usuarios[0] = c.Gestao.Usuarios[0] with { VinculoSuspenso = true };

		await c.IniciarAsync();

		c.Repositorio.Linhas.Single().AvisoDaConta.Should()
			.Be("Vínculo com a empresa suspenso: hoje esta pessoa não consegue entrar.");
	}

	[Fact]
	public async Task HandleAsync_TrilhaRecusada_NaoGravaEDevolveAFalha()
	{
		var c = new Cenario { Trilha = new TrilhaObrigatoriaFalsa(Result.Failure(IntranetErrors.Auditoria.TrilhaIndisponivel)) };
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");

		var resultado = await c.IniciarAsync();

		resultado.IsFailure.Should().BeTrue();
		resultado.Error.Should().Be(IntranetErrors.Auditoria.TrilhaIndisponivel);
		c.Repositorio.Linhas.Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_ASiMesmo_PreVisualizarASiMesmo()
	{
		var c = new Cenario();
		c.Gestao.ComUsuario(Ator, "eu@exemplo.com");

		var resultado = await c.IniciarAsync(Ator);

		resultado.Error.Should().Be(IntranetErrors.Acesso.PreVisualizarASiMesmo);
		c.Repositorio.Linhas.Should().BeEmpty();
		c.Trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_SemAtor_PreVisualizacaoSemIdentidade()
	{
		var c = new Cenario { AtorId = null };
		c.Gestao.ComUsuario(Alvo, "ana@exemplo.com");

		var resultado = await c.IniciarAsync();

		resultado.Error.Should().Be(IntranetErrors.Acesso.PreVisualizacaoSemIdentidade);
		c.Repositorio.Linhas.Should().BeEmpty();
		c.Trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_UsuarioInexistente_UsuarioNaoEncontrado()
	{
		var c = new Cenario();

		var resultado = await c.IniciarAsync();

		resultado.Error.Should().Be(IntranetErrors.Acesso.UsuarioNaoEncontrado);
		c.Repositorio.Linhas.Should().BeEmpty();
		c.Trilha.Registros.Should().BeEmpty();
	}
}
