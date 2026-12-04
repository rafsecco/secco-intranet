using System.Security.Claims;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Tests.Support;
using Secco.Intranet.Web.PreVisualizacao;
using Secco.SharedKernel.Constants;
using Xunit;

namespace Secco.Intranet.Tests.Unit;

/// <summary>Troca de perfis do <c>intranet-admin</c> pelos do alvo durante a pré-visualização.</summary>
public sealed class PreVisualizacaoMiddlewareTests
{
	private static readonly Guid Admin = Guid.NewGuid();
	private static readonly Guid Alvo = Guid.NewGuid();
	private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));
	private readonly RepositorioFalso _repositorio = new();
	private readonly TrilhaDeAcessoFalsa _trilha = new();

	private static DefaultHttpContext Contexto(string metodo, string caminho, params string[] roles)
	{
		var claims = new List<Claim> { new(SeccoClaims.Subject, Admin.ToString()), new("name", "Ana") };
		claims.AddRange(roles.Select(r => new Claim(SeccoClaims.Role, r)));
		var contexto = new DefaultHttpContext
		{
			User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Teste", "name", SeccoClaims.Role)),
		};
		contexto.Request.Method = metodo;
		contexto.Request.Path = caminho;

		return contexto;
	}

	private PreVisualizacao Linha(TimeSpan deslocamento, params string[] perfis) =>
		PreVisualizacao.Iniciar(Admin.ToString(), Alvo, "Bia", perfis, "aviso", _relogio.GetUtcNow() + deslocamento);

	private async Task<ClaimsPrincipal?> Executar(DefaultHttpContext contexto)
	{
		ClaimsPrincipal? visto = null;
		var middleware = new PreVisualizacaoMiddleware(c =>
		{
			visto = c.User;

			return Task.CompletedTask;
		});
		contexto.RequestServices = new ServiceCollection()
			.AddSingleton<IPreVisualizacaoRepository>(_repositorio)
			.AddSingleton<TimeProvider>(_relogio)
			.AddSingleton(new EncerrarPreVisualizacaoHandler(_repositorio, _trilha, new AtorDeAcessoFalso(Admin)))
			.BuildServiceProvider();

		await middleware.InvokeAsync(contexto);

		return visto;
	}

	[Fact]
	public async Task Invoke_AdminComLinhaVigente_TrocaAsRolesEMantemOSub()
	{
		_repositorio.Linha = Linha(TimeSpan.Zero, "financeiro-admin", "rh-user");
		var contexto = Contexto("GET", "/", "intranet-admin");

		var visto = await Executar(contexto);

		visto!.FindAll(SeccoClaims.Role).Select(c => c.Value).Should().BeEquivalentTo("financeiro-admin", "rh-user");
		visto.FindFirst(SeccoClaims.Subject)!.Value.Should().Be(Admin.ToString());
		visto.FindFirst("name")!.Value.Should().Be("Ana");
		contexto.Features.Get<PreVisualizacaoAtiva>()!.AlvoId.Should().Be(Alvo);
	}

	[Fact]
	public async Task Invoke_SemIntranetAdmin_NaoConsultaORepositorio()
	{
		_repositorio.Linha = Linha(TimeSpan.Zero, "rh-user");
		var contexto = Contexto("GET", "/", "financeiro-admin");

		var visto = await Executar(contexto);

		visto!.FindAll(SeccoClaims.Role).Select(c => c.Value).Should().BeEquivalentTo("financeiro-admin");
		_repositorio.Consultas.Should().Be(0);
		contexto.Features.Get<PreVisualizacaoAtiva>().Should().BeNull();
	}

	[Fact]
	public async Task Invoke_LinhaVencida_EncerraComExpirouESegueSemModo()
	{
		_repositorio.Linha = Linha(-PreVisualizacao.Duracao - TimeSpan.FromSeconds(1), "rh-user");
		var contexto = Contexto("GET", "/", "intranet-admin");

		var visto = await Executar(contexto);

		visto!.FindAll(SeccoClaims.Role).Select(c => c.Value).Should().BeEquivalentTo("intranet-admin");
		_repositorio.Linha.Should().BeNull();
		_trilha.Registros.Should().ContainSingle();
		contexto.Features.Get<PreVisualizacaoAtiva>().Should().BeNull();
	}

	[Fact]
	public async Task Invoke_RotaDeSaida_DefineAFeatureSemTrocar()
	{
		_repositorio.Linha = Linha(TimeSpan.Zero, "rh-user");
		var contexto = Contexto("POST", PreVisualizacaoMiddleware.RotaDeSaida.ToUpperInvariant(), "intranet-admin");

		var visto = await Executar(contexto);

		visto!.FindAll(SeccoClaims.Role).Select(c => c.Value).Should().BeEquivalentTo("intranet-admin");
		contexto.Features.Get<PreVisualizacaoAtiva>()!.AlvoId.Should().Be(Alvo);
		contexto.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
	}

	[Fact]
	public async Task Invoke_PerfisVazios_FicaSemNenhumaRole()
	{
		_repositorio.Linha = Linha(TimeSpan.Zero);
		var contexto = Contexto("GET", "/", "intranet-admin");

		var visto = await Executar(contexto);

		visto!.FindAll(SeccoClaims.Role).Should().BeEmpty();
		contexto.Features.Get<PreVisualizacaoAtiva>()!.Perfis.Should().BeEmpty();
	}

	[Fact]
	public async Task Invoke_EscritaForaDoMvc_Devolve403SemChamarNext()
	{
		_repositorio.Linha = Linha(TimeSpan.Zero, "rh-user");
		var contexto = Contexto("POST", "/api/qualquer", "intranet-admin");

		var visto = await Executar(contexto);

		visto.Should().BeNull();
		contexto.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
	}

	private sealed class RepositorioFalso : IPreVisualizacaoRepository
	{
		public PreVisualizacao? Linha { get; set; }

		public int Consultas { get; private set; }

		public Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default)
		{
			Consultas++;

			return Task.FromResult(Linha);
		}

		public Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default)
		{
			Linha = nova;

			return Task.CompletedTask;
		}

		public Task<PreVisualizacao?> RemoverDeAsync(string quemVe, CancellationToken cancellationToken = default)
		{
			var removida = Linha;
			Linha = null;

			return Task.FromResult(removida);
		}
	}
}
