using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Infrastructure.Processos;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Authorization;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>Quem recebe o aviso de uma etapa: a regra de escrita no setor, aplicada a quem não está logado.</summary>
public class PessoasComEscritaNoSetorTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>
{
	private sealed class TenantFixo(Guid? tenantId) : ITenantContext
	{
		public Guid? TenantId { get; } = tenantId;

		public bool IsResolved => TenantId is not null;
	}

	private sealed class DiretorioFixo(params UsuarioDoTenant[] usuarios) : IDiretorioDeUsuarios
	{
		public Task<IReadOnlyList<UsuarioDoTenant>> ListarDoTenantAtualAsync(CancellationToken cancellationToken = default) =>
			Task.FromResult<IReadOnlyList<UsuarioDoTenant>>(usuarios);
	}

	private sealed class ResolvedorContador(IPermissionResolver interno) : IPermissionResolver
	{
		public List<string> Consultas { get; } = [];

		public ValueTask<IReadOnlySet<string>> ResolveAsync(Guid tenantId, string role, CancellationToken cancellationToken = default)
		{
			Consultas.Add(role);

			return interno.ResolveAsync(tenantId, role, cancellationToken);
		}
	}

	private readonly SetoresFalsos _setores = new();

	private static UsuarioDoTenant Usuario(string email, params string[] roles) => new(Guid.NewGuid(), email, roles);

	private PessoasComEscritaNoSetor Criar(IPermissionResolver resolvedor, UsuarioDoTenant[] usuarios, Guid? tenant = null) =>
		new(_setores, new DiretorioFixo(usuarios), resolvedor, new TenantFixo(tenant ?? Guid.NewGuid()));

	[Fact]
	public async Task PessoasComEscrita_RolesDoSetorEGlobais()
	{
		var rh = _setores.Com("Recursos Humanos", "rh");
		var escritorDoSetor = Usuario("a@empresa.com", "rh-admin");
		var escritorGlobal = Usuario("b@empresa.com", "gestao");
		var soLeitor = Usuario("c@empresa.com", "rh-user");
		var escritorDeOutroSetor = Usuario("d@empresa.com", "ti-admin");
		var soIntranetAdmin = Usuario("e@empresa.com", "intranet-admin");
		var semRole = Usuario("f@empresa.com");
		var duasRoles = Usuario("g@empresa.com", "rh-user", "rh-admin");
		var resolvedor = new PermissionResolverDeTeste()
			.ComPermissao("rh-admin", IntranetPermissoes.Setor.Write("rh"))
			.ComPermissao("rh-user", IntranetPermissoes.Setor.Read("rh"))
			.ComPermissao("ti-admin", IntranetPermissoes.Setor.Write("ti"))
			.ComPermissao("gestao", "setores:write")
			.ComPermissao("intranet-admin", "setores:read");

		var pessoas = await Criar(resolvedor, [escritorDoSetor, escritorGlobal, soLeitor, escritorDeOutroSetor, soIntranetAdmin, semRole, duasRoles])
			.ListarAsync(rh.Id);

		pessoas.Select(p => p.UsuarioId).Should().BeEquivalentTo([escritorDoSetor.Id, escritorGlobal.Id, duasRoles.Id]);
		pessoas.Should().OnlyContain(p => p.Email == null);
	}

	[Fact]
	public async Task PessoasComEscrita_ResolveCadaRoleUmaVezPorChamada()
	{
		var rh = _setores.Com("Recursos Humanos", "rh");
		var contador = new ResolvedorContador(new PermissionResolverDeTeste().ComPermissao("rh-admin", IntranetPermissoes.Setor.Write("rh")));
		var usuarios = Enumerable.Range(0, 5).Select(i => Usuario($"u{i}@empresa.com", "rh-admin", "rh-user")).ToArray();

		var pessoas = await Criar(contador, usuarios).ListarAsync(rh.Id);

		pessoas.Should().HaveCount(5);
		contador.Consultas.Should().Equal("rh-admin");
	}

	[Fact]
	public async Task PessoasComEscrita_SetorInexistenteOuTenantNaoResolvido_NaoAvisaNinguem()
	{
		var rh = _setores.Com("Recursos Humanos", "rh");
		var resolvedor = new PermissionResolverDeTeste().ComPermissao("rh-admin", IntranetPermissoes.Setor.Write("rh"));
		var usuarios = new[] { Usuario("a@empresa.com", "rh-admin") };

		var semSetor = await Criar(resolvedor, usuarios).ListarAsync(Guid.NewGuid());
		var semTenant = await new PessoasComEscritaNoSetor(_setores, new DiretorioFixo(usuarios), resolvedor, new TenantFixo(null))
			.ListarAsync(rh.Id);

		semSetor.Should().BeEmpty();
		semTenant.Should().BeEmpty();
	}

	[Fact]
	public async Task Registro_PorTenant_UsaAsImplementacoesReais()
	{
		await using var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		escopo.ServiceProvider.GetRequiredService<IPessoasComEscritaNoSetor>().Should().BeOfType<PessoasComEscritaNoSetor>();
		escopo.ServiceProvider.GetRequiredService<IAvisosDeProcesso>().Should().BeOfType<AvisosDeProcesso>();
	}
}
