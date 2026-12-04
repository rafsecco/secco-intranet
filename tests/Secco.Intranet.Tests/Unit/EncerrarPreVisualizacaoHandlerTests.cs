using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Tests.Support;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Fim da pré-visualização: remove a linha de quem vê e registra o motivo só se havia o que encerrar.</summary>
public class EncerrarPreVisualizacaoHandlerTests
{
	private static readonly Guid Ator = Guid.NewGuid();
	private static readonly Guid Alvo = Guid.NewGuid();

	private sealed class RepositorioEmMemoria : IPreVisualizacaoRepository
	{
		public List<PreVisualizacao> Linhas { get; } = [];

		public Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default) =>
			Task.FromResult(Linhas.FirstOrDefault(l => l.QuemVe == quemVe));

		public Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default)
		{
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

	[Fact]
	public async Task HandleAsync_ComLinha_RemoveERegistraOMotivo()
	{
		var repositorio = new RepositorioEmMemoria();
		repositorio.Linhas.Add(PreVisualizacao.Iniciar(
			Ator.ToString(), Alvo, "Ana", ["financeiro-user"], null, new FakeTimeProvider().GetUtcNow()));
		var trilha = new TrilhaDeAcessoFalsa();

		await new EncerrarPreVisualizacaoHandler(repositorio, trilha, new AtorDeAcessoFalso(Ator))
			.HandleAsync(MotivoDoFimDaPreVisualizacao.Expirou);

		repositorio.Linhas.Should().BeEmpty();
		var registro = trilha.Registros.Should().ContainSingle().Subject;
		registro.Verbo.Should().Be(VerbosDeAuditoria.AcessoPreVisualizacaoEncerrar);
		registro.RecursoId.Should().Be(Alvo.ToString());
		registro.Metadata.Should().Contain("\"motivo\":\"expirou\"");
	}

	[Fact]
	public async Task HandleAsync_SemLinha_NaoRegistra()
	{
		var trilha = new TrilhaDeAcessoFalsa();

		await new EncerrarPreVisualizacaoHandler(new RepositorioEmMemoria(), trilha, new AtorDeAcessoFalso(Ator))
			.HandleAsync(MotivoDoFimDaPreVisualizacao.Saiu);

		trilha.Registros.Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_SemAtor_NaoFazNada()
	{
		var repositorio = new RepositorioEmMemoria();
		repositorio.Linhas.Add(PreVisualizacao.Iniciar(
			Ator.ToString(), Alvo, "Ana", ["x"], null, new FakeTimeProvider().GetUtcNow()));
		var trilha = new TrilhaDeAcessoFalsa();

		await new EncerrarPreVisualizacaoHandler(repositorio, trilha, new AtorDeAcessoFalso(null))
			.HandleAsync(MotivoDoFimDaPreVisualizacao.Saiu);

		repositorio.Linhas.Should().HaveCount(1);
		trilha.Registros.Should().BeEmpty();
	}
}
