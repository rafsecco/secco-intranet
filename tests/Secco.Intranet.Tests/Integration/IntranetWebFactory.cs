using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Infrastructure;
using Secco.Intranet.Infrastructure.Access;
using Secco.Intranet.Infrastructure.Armazenamento;
using Secco.Intranet.Infrastructure.Auditoria;
using Secco.Intranet.Infrastructure.Diretorio;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Web.Authentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Authorization;
using Secco.SDK.EntityFrameworkCore.Migrations;
using Secco.SDK.Testing;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Sobe o monolito real (<c>Secco.Intranet.Web</c>, ADR-0002) sobre a base de factories da
/// plataforma (ADR-0027), com dois tenants apontando para bancos distintos (ADR-0005).
/// </summary>
/// <remarks>
/// <para>
/// Herdar de <see cref="SeccoApiFactory{TProgram}"/> traz a instância de SQL Server — um container
/// por processo de teste, dividido por todas as factories, ou servidor externo via
/// <c>SECCO_TEST_SQLSERVER</c>, com sufixo de execução por instância (ADR-0063 da plataforma) —, a trava de
/// migration e a montagem do catálogo de tenants. A ADR-0027 é explícita
/// em que produto novo herde daqui em vez de manter a própria cópia.
/// </para>
/// <para>
/// Um descasamento a registrar: a base foi desenhada para resource server JWT, e a Intranet é
/// um relying party de cookie (ADR-0023) — ela nunca chama <c>AddSeccoAuthentication()</c>.
/// Por isso o <see cref="Audience"/> abaixo e as chaves <c>Secco:Authentication:*</c> que a base
/// injeta não são lidos por ninguém aqui; existem para satisfazer o contrato da classe base.
/// Os testes deste produto não usam <c>CreateToken</c>: a autenticação não é registrada no
/// ambiente <c>Testing</c>, e o host roda em modo aberto.
/// </para>
/// </remarks>
public sealed class IntranetWebFactory : SeccoApiFactory<Program>
{
	/// <summary>
	/// Raiz do armazenamento de documentos desta instância. Sai do diretório de saída da
	/// compilação de propósito: arquivo de teste não deve sujar o bin do produto.
	/// </summary>
	private readonly string _raizDeArquivos = Path.Combine(
		Path.GetTempPath(), "secco-intranet-testes", Guid.NewGuid().ToString("N"));

	/// <summary>
	/// Chave mestra desta instância. Fora de Development a chave embutida é recusada, e o ambiente
	/// Testing não é exceção: a fábrica configura uma chave como faria um deploy.
	/// </summary>
	private readonly string _chaveMestra = Convert.ToBase64String(
		System.Security.Cryptography.RandomNumberGenerator.GetBytes(ChaveMestraOptions.TamanhoEmBytes));

	/// <summary>Identificador do tenant "Alfa" usado nos testes.</summary>
	public Guid TenantAlfa { get; } = Guid.NewGuid();

	/// <summary>Identificador do tenant "Beta" usado nos testes.</summary>
	public Guid TenantBeta { get; } = Guid.NewGuid();

	/// <summary>
	/// Gestão de acesso que o host devolve. Nula, vale o comportamento real do ambiente Testing
	/// (SecureGate não configurado → <see cref="GestaoDeAcessoIndisponivel"/>). Os testes de tela
	/// atribuem um dublê aqui; a fábrica é por classe de teste, e os testes de uma classe rodam em série.
	/// </summary>
	public IGestaoDeAcesso? GestaoDeAcesso { get; set; }

	/// <summary>
	/// Fonte de usuários do diretório que o host devolve. Nula, vale o comportamento real do ambiente
	/// Testing (<see cref="UsuariosParaDiretorioIndisponivel"/>).
	/// </summary>
	public IUsuariosParaDiretorio? UsuariosDoDiretorio { get; set; }

	/// <summary>
	/// Processador de imagem que o host devolve. Nulo, vale um <see cref="ProcessadorDeImagemFalso"/> novo
	/// (bytes fixos, sem decodificar nada): os testes de rota não dependem da biblioteca de imagem.
	/// </summary>
	public IProcessadorDeImagem? ProcessadorDeImagem { get; set; }

	/// <summary>
	/// Armazenamento de arquivos que o host devolve. Nulo, vale o armazenamento real (sistema de arquivos
	/// sob a raiz temporária da fábrica).
	/// </summary>
	public IArquivoStore? ArquivoStore { get; set; }

	/// <summary>
	/// Trilha obrigatória (fail-closed) que o host devolve. Nula, vale a que o ambiente Testing sem
	/// LogStream escolhe de verdade (<see cref="TrilhaObrigatoriaDeDesenvolvimento"/>, ADR-0013). Os
	/// testes de exportação atribuem um dublê que recusa ou que guarda os registros.
	/// </summary>
	public ITrilhaObrigatoria? TrilhaObrigatoria { get; set; }

	/// <summary>
	/// Resolvedor de permissão que o host devolve. Nulo, vale <see cref="ResolvedorPadrao"/> — as
	/// permissões que <c>diretorio-user</c>/<c>diretorio-admin</c> sempre têm na vida real
	/// (garantidas por <c>CriarPerfilHandler</c>/<c>ReconciliarPermissoesHandler</c>, Task 6/8),
	/// e nenhuma outra. Testes que precisam de permissão de setor ou de um cenário sem nenhuma
	/// permissão atribuem um dublê próprio aqui; a fábrica é por classe de teste, e os testes de
	/// uma classe rodam em série.
	/// </summary>
	public IPermissionResolver? ResolvedorDePermissoes { get; set; }

	/// <summary>
	/// Mapeamento que todo perfil do produto sempre tem, fora de qualquer cenário de teste
	/// específico — o mesmo que a criação de <c>diretorio-admin</c>/<c>diretorio-user</c> já
	/// garante em produção. Sem isso, todo teste de tela do Diretório escrito antes do modelo de
	/// permissões (que atribui a Role e espera acesso) precisaria montar o próprio resolvedor.
	/// </summary>
	private static PermissionResolverDeTeste ResolvedorPadrao() => new PermissionResolverDeTeste()
		.ComPermissao("diretorio-user", IntranetPermissoes.Diretorio.Read)
		.ComPermissao("diretorio-admin", IntranetPermissoes.Diretorio.Read)
		.ComPermissao("diretorio-admin", IntranetPermissoes.Diretorio.Manage);

	/// <summary>
	/// Encaminha para <see cref="IntranetWebFactory.ResolvedorDePermissoes"/> (ou
	/// <see cref="ResolvedorPadrao"/>) a cada chamada — nunca guarda um resultado, porque quem
	/// guarda é o <c>CachedPermissionResolver</c> do SDK, por cima deste. Existe só para o
	/// registro de DI ser um objeto estável (a fábrica de <c>AddSingleton</c> só roda uma vez);
	/// a leitura de verdade acontece em <see cref="ResolveAsync"/>, a cada requisição.
	/// </summary>
	private sealed class ResolvedorDePermissoesIndireto(IntranetWebFactory fabrica) : IPermissionResolver
	{
		public ValueTask<IReadOnlySet<string>> ResolveAsync(Guid tenantId, string role, CancellationToken cancellationToken = default) =>
			(fabrica.ResolvedorDePermissoes ?? ResolvedorPadrao()).ResolveAsync(tenantId, role, cancellationToken);
	}

	/// <inheritdoc />
	protected override string Audience => "secco-intranet";

	/// <inheritdoc />
	protected override void ConfigureTestConfiguration(IDictionary<string, string?> settings)
	{
		AddTenant(settings, TenantAlfa, GetConnectionStringFor("intranet_alfa"));
		AddTenant(settings, TenantBeta, GetConnectionStringFor("intranet_beta"));

		settings["Intranet:Documentos:Armazenamento:Raiz"] = _raizDeArquivos;
		settings["Intranet:Documentos:Chave:ChaveAtiva"] = _chaveMestra;

		// O worker dos prazos de processo roda um ciclo ao subir e abriria o banco do tenant em corrida
		// com a migração dos testes; os testes dele chamam ExecutarUmCicloAsync direto.
		settings["Intranet:Processos:IntervaloEmMinutos"] = "0";
	}

	/// <inheritdoc />
	protected override void ConfigureTestServices(IServiceCollection services)
	{
		// O host de testes roda sem SecureGate de propósito (autorização real sobre claims falsas), e
		// fora de Development a guarda recusaria subir assim. Ela sai aqui, no código de teste, e não
		// por uma exceção de ambiente no produto; StartupSecureGateTests a devolve para testá-la.
		foreach (var guarda in services.Where(descritor => descritor.ImplementationType == typeof(ValidacaoSecureGateHostedService)).ToList())
		{
			services.Remove(guarda);
		}


		services.AddSingleton<IStartupFilter, RolesDeTesteStartupFilter>();
		// É assim que o "projeto externo" é simulado: o assembly de testes entra como application part,
		// e os IItemDeMenuPrincipal públicos dele são descobertos pelo catálogo como seriam os de um
		// projeto referenciado.
		services.AddMvcCore().ConfigureApplicationPartManager(manager =>
			manager.ApplicationParts.Add(new AssemblyPart(typeof(IntranetWebFactory).Assembly)));
		services.AddScoped<IGestaoDeAcesso>(serviceProvider =>
			GestaoDeAcesso ?? ActivatorUtilities.CreateInstance<GestaoDeAcessoIndisponivel>(serviceProvider));
		services.AddScoped<IUsuariosParaDiretorio>(_ => UsuariosDoDiretorio ?? new UsuariosParaDiretorioIndisponivel());
		services.AddScoped<IProcessadorDeImagem>(_ => ProcessadorDeImagem ?? new ProcessadorDeImagemFalso());
		services.AddScoped<IArquivoStore>(serviceProvider =>
			ArquivoStore ?? ActivatorUtilities.CreateInstance<SistemaArquivosArquivoStore>(serviceProvider));
		services.AddScoped<ITrilhaObrigatoria>(serviceProvider =>
			TrilhaObrigatoria ?? ActivatorUtilities.CreateInstance<TrilhaObrigatoriaDeDesenvolvimento>(serviceProvider));
		// AddSingleton com fábrica materializa UMA vez e reusa para sempre nesta fábrica de
		// testes (o host é construído uma vez por classe) — se registrássemos o valor de
		// ResolvedorDePermissoes direto, a primeira resolução (de qualquer teste da classe)
		// prenderia esse valor para todos os testes seguintes, mesmo que a propriedade mude
		// depois. Este proxy nunca é substituído; ele só lê a propriedade a cada chamada.
		services.AddSingleton<IPermissionResolver>(new ResolvedorDePermissoesIndireto(this));
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);

		if (!disposing || !Directory.Exists(_raizDeArquivos))
		{
			return;
		}

		try
		{
			Directory.Delete(_raizDeArquivos, recursive: true);
		}
		catch (IOException)
		{
			// Limpeza é best-effort: um arquivo ainda aberto não pode derrubar a suíte.
		}
		catch (UnauthorizedAccessException)
		{
			// Idem.
		}
	}

	/// <inheritdoc />
	protected override async Task MigrateAsync(IServiceProvider services)
	{
		// O mesmo caminho do verbo migrate, que devolve false em vez de lançar
		if (!await services.RunSeccoMigrationsAsync())
		{
			throw new InvalidOperationException("Migrations dos tenants de teste falharam; ver o log.");
		}
	}
}
