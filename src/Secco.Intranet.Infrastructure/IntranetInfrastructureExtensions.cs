using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Inventario;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Publicacoes.Notificacao;
using Secco.Intranet.Application.Salas;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Vencimentos;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Infrastructure.Access;
using Secco.Intranet.Infrastructure.Armazenamento;
using Secco.Intranet.Infrastructure.Auditoria;
using Secco.Intranet.Infrastructure.Contexts;
using Secco.Intranet.Infrastructure.Diretorio;
using Secco.Intranet.Infrastructure.Notificacao;
using Secco.Intranet.Infrastructure.Processos;
using Secco.Intranet.Infrastructure.Repositories;
using Secco.Intranet.Infrastructure.Salas;
using Secco.Intranet.Infrastructure.Seeding;
using Secco.Intranet.Infrastructure.Vencimentos;
using Secco.LogStream.Client;
using Secco.NotificationHub.Client;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SDK.ClientCredentials;
using Secco.SDK.EntityFrameworkCore.Cryptography;
using Secco.SDK.EntityFrameworkCore.Migrations;
using Secco.SDK.EntityFrameworkCore.Seeding;
using Secco.SDK.Imaging;
using Secco.SecureGate.Client.Administration;
using Secco.SecureGate.Client.Catalog;
using Secco.SecureGate.Client.Permissions;

namespace Secco.Intranet.Infrastructure;

/// <summary>Composição de DI da camada de infraestrutura.</summary>
public static class IntranetInfrastructureExtensions
{
	/// <summary>
	/// Registra o <see cref="IntranetDbContext"/> apontando para o banco do tenant da
	/// requisição atual (ADR-0005): a connection string vem do <see cref="ITenantConnectionFactory"/>
	/// — jamais fixa. Requer <c>AddSeccoTenancy()</c> (via <c>AddSeccoPlatform()</c>).
	/// </summary>
	/// <param name="services">Coleção de serviços da aplicação.</param>
	/// <param name="configuration">
	/// Configuração da aplicação. Necessária porque as extensões de client da plataforma
	/// montam o <c>HttpClient</c> no momento do registro e recusam URL vazia — então a decisão
	/// de registrar ou não precisa ser tomada aqui, e não na resolução. O resto das options
	/// continua com bind lazy, para fontes acrescentadas por teste serem respeitadas.
	/// </param>
	public static IServiceCollection AddIntranetInfrastructure(
		this IServiceCollection services,
		IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configuration);

		var notificacaoOptions = new NotificacaoOptions();
		configuration.GetSection(NotificacaoOptions.SectionKey).Bind(notificacaoOptions);

		var auditoriaOptions = new AuditoriaOptions();
		configuration.GetSection(AuditoriaOptions.SectionKey).Bind(auditoriaOptions);

		// Bind LAZY (do IConfiguration do DI): fontes adicionadas por testes/hosting tardio são respeitadas
		services.AddSingleton(sp => BindSection(sp, "Intranet:Database", new IntranetDatabaseOptions()));
		services.AddSingleton(sp => BindSection(sp, "Intranet:Limits", new IntranetOptions()));
		services.AddSingleton(sp => BindSection(sp, DocumentoOptions.SectionKey, new DocumentoOptions()));
		services.AddSingleton(sp => BindSection(sp, ArquivoStoreOptions.SectionKey, new ArquivoStoreOptions()));
		services.AddSingleton(sp => BindSection(sp, ChaveMestraOptions.SectionKey, new ChaveMestraOptions()));
		services.AddSingleton(sp => BindSection(sp, NotificacaoOptions.SectionKey, new NotificacaoOptions()));
		services.AddSingleton(sp => BindSection(sp, AuditoriaOptions.SectionKey, new AuditoriaOptions()));
		services.AddSingleton(sp => BindSection(sp, VencimentosOptions.SectionKey, new VencimentosOptions()));
		services.AddSingleton(sp => BindSection(sp, SalasOptions.SectionKey, new SalasOptions()));
		services.AddSingleton(sp => BindSection(sp, ProcessosOptions.SectionKey, new ProcessosOptions()));

		// A cifragem de arquivo (SDK, em envelope) nao depende do tenant: uma instancia serve a aplicacao toda.
		services.AddSingleton<ISeccoFileCipher>(sp => CifradorDeArquivos.Criar(
			sp.GetRequiredService<ChaveMestraOptions>(), sp.GetRequiredService<IHostEnvironment>()));
		services.AddSingleton<ReembrulhoDeChavesDeArquivo>();

		// Ja o armazenamento depende: o caminho sai do tenant da requisicao (ADR-0005).
		services.AddScoped<IArquivoStore, SistemaArquivosArquivoStore>();

		// Foto do colaborador: validacao, recorte e reducao pela SDK (ADR-0042 da plataforma).
		services.AddSeccoImaging("Intranet:Imaging");
		services.AddSingleton<IProcessadorDeImagem, ProcessadorDeImagemDaSdk>();

		// Chave ausente ou malformada derruba o startup, nao o primeiro upload (ADR-0020).
		services.AddHostedService<ValidacaoChaveMestraHostedService>();

		// Processo controlado (verbo migrate) e migração do tenant novo no primeiro uso (ADR-0038
		// da plataforma)
		services.AddScoped<ISeccoDatabaseMigrator, IntranetTenantMigrator>();
		services.AddSeccoTenantMigrations((serviceProvider, connectionString) =>
			// Sem interceptor: este contexto só serve para migrar
			new IntranetDbContext(IntranetDatabaseProviderConfigurator.CreateOptions(
				serviceProvider.GetRequiredService<IntranetDatabaseOptions>().Provider, connectionString)));

		services.AddDbContext<IntranetDbContext>((serviceProvider, options) =>
		{
			var connectionFactory = serviceProvider.GetRequiredService<ITenantConnectionFactory>();
			var databaseOptions = serviceProvider.GetRequiredService<IntranetDatabaseOptions>();

			// O catálogo padrão resolve de forma síncrona (ValueTask já concluída)
			var connectionString = connectionFactory.GetConnectionStringAsync().AsTask().GetAwaiter().GetResult();

			IntranetDatabaseProviderConfigurator.Configure(options, databaseOptions.Provider, connectionString);

			options.AddInterceptors(serviceProvider.GetRequiredService<SeccoTenantMigrationInterceptor<IntranetDbContext>>());
		});

		services.AddScoped<ISetorRepository, SetorRepository>();
		services.AddScoped<IBibliotecaRepository, BibliotecaRepository>();
		services.AddScoped<IItemMenuRepository, ItemMenuRepository>();
		services.AddScoped<IPosicaoMenuRepository, PosicaoMenuRepository>();
		services.AddScoped<IPreVisualizacaoRepository, PreVisualizacaoRepository>();
		services.AddScoped<ILinkDoMenuPrincipalRepository, LinkDoMenuPrincipalRepository>();
		services.AddScoped<IDocumentoRepository, DocumentoRepository>();
		services.AddScoped<IPublicacaoRepository, PublicacaoRepository>();
		services.AddScoped<IImagemNoTextoRepository, ImagemNoTextoRepository>();
		services.AddScoped<IItemInventarioRepository,ItemInventarioRepository>();
		services.AddScoped<IPerfilColaboradorRepository, PerfilColaboradorRepository>();
		services.AddScoped<IItemVencimentoRepository, ItemVencimentoRepository>();
		services.AddScoped<ISalaRepository, SalaRepository>();
		services.AddScoped<IReservaRepository, ReservaRepository>();
		services.AddScoped<IModeloDeProcessoRepository, ModeloDeProcessoRepository>();
		services.AddScoped<ICasoDeProcessoRepository, CasoDeProcessoRepository>();
		services.AddScoped<IVotacaoRepository, VotacaoRepository>();

		// Espelhamento das reservas na agenda externa: desligado sem provedor configurado.
		services.AddAgendaExterna(configuration);

		// Guarda dupla da ADR-0019 (Development + flag) e aplicada pelo SeedSeccoDataAsync.
		services.AddScoped<IDevelopmentDataSeeder, SetoresDesenvolvimentoSeeder>();
		services.AddScoped<IDevelopmentDataSeeder, PublicacoesDesenvolvimentoSeeder>();

		// Composição lazy por configuração (mesmo padrão de AddSecureGateTenantCatalog na
		// plataforma): AddSecureGateTenantManagementClient() já é seguro chamar sempre — o
		// HttpClient só ganha BaseAddress/handler de autenticação quando a seção Secco:SecureGate
		// está configurada (ver Secco.SecureGate.Client). Pede o scope securegate:tenant-manage
		// com a credencial da subseção Secco:SecureGate:TenantManagement (ADR-0052 da plataforma):
		// administra só o tenant da Intranet, sem securegate:admin. A escolha do adapter (real vs.
		// indisponível) acontece na RESOLUÇÃO, em SecureGateTenantManagement.EstaDisponivel.
		services.AddSecureGateTenantManagementClient();

		// Catálogo de permissões da Intranet, publicado pelo seed de referência que o migrate roda
		// (ADR-0039 da plataforma). Sem a seção Secco:SecureGate o publicador só registra o pulo; com
		// ela, falha visível — sem catálogo, as permissões novas da Intranet seriam recusadas.
		services.AddSecureGatePermissionCatalogPublisher();
		services.AddSeccoReferenceSeeder(
			(serviceProvider, cancellationToken) => serviceProvider
				.GetRequiredService<ISecureGatePermissionCatalogPublisher>()
				.PublishAsync(IntranetPermissoes.Produto, IntranetPermissoes.Catalog, cancellationToken),
			order: int.MaxValue);
		services.AddScoped<ISetorAccessProvisioner>(serviceProvider =>
		{
			return SecureGateTenantManagement.EstaDisponivel(serviceProvider)
				? ActivatorUtilities.CreateInstance<SecureGateSetorAccessProvisioner>(serviceProvider)
				: ActivatorUtilities.CreateInstance<NullSetorAccessProvisioner>(serviceProvider);
		});

		// A extensão do pacote monta o client inteiro — URL, credenciais e scope do produto
		// (secco-platform#25). As credenciais caem no Secco:SecureGate por padrão, e o scope
		// vem do próprio pacote: o adotante não precisa conhecer o valor, e não pode errá-lo.
		// A chamada é condicional porque a extensão lança com BaseUrl vazia, e sem Hub
		// configurado o produto resolve os adaptadores no-op.
		if (!string.IsNullOrWhiteSpace(notificacaoOptions.HubUrl))
		{
			services.AddNotificationHubClient(opcoes => opcoes.BaseUrl = notificacaoOptions.HubUrl);

			// Sem Hub não há para onde enviar o aviso: o worker só existe com Hub configurado.
			services.AddHostedService<VencimentosWorker>();
		}
		else
		{
			services.AddHostedService<AvisoDeVencimentoDesligadoHostedService>();
		}

		services.AddScoped<IPessoasComEscritaNoSetor, PessoasComEscritaNoSetor>();
		services.AddHostedService<PrazosDeProcessoWorker>();

		services.AddScoped<IDiretorioDeUsuarios>(serviceProvider =>
		{
			return SecureGateTenantManagement.EstaDisponivel(serviceProvider)
				? ActivatorUtilities.CreateInstance<SecureGateDiretorioDeUsuarios>(serviceProvider)
				: ActivatorUtilities.CreateInstance<DiretorioVazio>(serviceProvider);
		});

		services.AddScoped(CriarGestaoDeAcesso);
		AddLeitorDoDiretorio(services);

		services.AddMemoryCache();
		services.AddScoped<IDevelopmentDataSeeder, DiretorioDesenvolvimentoSeeder>();
		services.AddScoped<IUsuariosParaDiretorio>(CriarUsuariosParaDiretorio);

		services.AddScoped<INotificadorDeMensagens>(serviceProvider =>
			string.IsNullOrWhiteSpace(serviceProvider.GetRequiredService<NotificacaoOptions>().HubUrl)
				? ActivatorUtilities.CreateInstance<NotificadorSilencioso>(serviceProvider)
				: ActivatorUtilities.CreateInstance<NotificationHubNotificador>(serviceProvider));

		services.AddScoped<ICaixaDeNotificacoes>(serviceProvider =>
			string.IsNullOrWhiteSpace(serviceProvider.GetRequiredService<NotificacaoOptions>().HubUrl)
				? ActivatorUtilities.CreateInstance<CaixaVazia>(serviceProvider)
				: ActivatorUtilities.CreateInstance<NotificationHubCaixaDeNotificacoes>(serviceProvider));

		services.AddScoped<IConsultaDeEntregas>(serviceProvider =>
			string.IsNullOrWhiteSpace(serviceProvider.GetRequiredService<NotificacaoOptions>().HubUrl)
				? ActivatorUtilities.CreateInstance<ConsultaDeEntregasVazia>(serviceProvider)
				: ActivatorUtilities.CreateInstance<NotificationHubConsultaDeEntregas>(serviceProvider));

		// Mesma história do Hub: a extensão do pacote resolve URL, credenciais e scope.
		if (!string.IsNullOrWhiteSpace(auditoriaOptions.LogStreamUrl))
		{
			services.AddLogStreamClient(opcoes => opcoes.BaseUrl = auditoriaOptions.LogStreamUrl);
		}

		services.AddScoped<ITrilhaDeAuditoria>(serviceProvider =>
			string.IsNullOrWhiteSpace(serviceProvider.GetRequiredService<AuditoriaOptions>().LogStreamUrl)
				? ActivatorUtilities.CreateInstance<TrilhaSilenciosa>(serviceProvider)
				: ActivatorUtilities.CreateInstance<LogStreamTrilhaDeAuditoria>(serviceProvider));

		// Trilha fail-closed da exportação (ADR-0013): escolhe também pelo ambiente, ao contrário da
		// de cima. Não unificar os dois critérios.
		services.AddScoped<ITrilhaObrigatoria>(serviceProvider =>
			EscolhaDaTrilhaObrigatoria.Para(
				serviceProvider.GetRequiredService<AuditoriaOptions>().LogStreamUrl,
				serviceProvider.GetRequiredService<IHostEnvironment>()) switch
			{
				ModoDaTrilhaObrigatoria.LogStream => ActivatorUtilities.CreateInstance<LogStreamTrilhaObrigatoria>(serviceProvider),
				ModoDaTrilhaObrigatoria.Desenvolvimento => ActivatorUtilities.CreateInstance<TrilhaObrigatoriaDeDesenvolvimento>(serviceProvider),
				_ => ActivatorUtilities.CreateInstance<TrilhaObrigatoriaIndisponivel>(serviceProvider),
			});

		return services;
	}

	/// <summary>
	/// Escolhe o adapter da gestão de acesso pela mesma configuração do client administrativo:
	/// com <c>Secco:SecureGate</c> e <c>Secco:SecureGate:TenantManagement:ClientId</c> presentes,
	/// o real; sem eles, o que responde "não configurado".
	/// </summary>
	private static IUsuariosParaDiretorio CriarUsuariosParaDiretorio(IServiceProvider serviceProvider)
	{
		if (SecureGateTenantManagement.EstaDisponivel(serviceProvider))
		{
			return ActivatorUtilities.CreateInstance<UsuariosParaDiretorioDoSecureGate>(serviceProvider);
		}

		return serviceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment()
			? new UsuariosParaDiretorioDeDesenvolvimento()
			: new UsuariosParaDiretorioIndisponivel();
	}

	/// <summary>
	/// Leitor do diretório do SecureGate (<c>directory:read</c>): <c>HttpClient</c> nomeado e token
	/// store próprios, separados do client de <c>securegate:tenant-manage</c>, para o token deste
	/// carregar só o scope de leitura. URL e credenciais são as que o client de gestão já usa.
	/// </summary>
	private static void AddLeitorDoDiretorio(IServiceCollection services)
	{
		var tokenStore = new SeccoAccessTokenStore();

		services.AddHttpClient(LeitorDoDiretorioDoSecureGate.NomeDoHttpClient)
			.ConfigureHttpClient((serviceProvider, client) =>
			{
				var baseUrl = serviceProvider.GetRequiredService<SecureGateClientCredentialsOptions>().BaseUrl;

				if (!string.IsNullOrWhiteSpace(baseUrl))
				{
					client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
				}
			})
			.ConfigureAdditionalHttpMessageHandlers((handlers, serviceProvider) =>
			{
				if (!SecureGateTenantManagement.EstaDisponivel(serviceProvider))
				{
					return;
				}

				var baseUrl = serviceProvider.GetRequiredService<SecureGateClientCredentialsOptions>().BaseUrl!;
				var secao = serviceProvider.GetRequiredService<IConfiguration>().GetSection("Secco:SecureGate:TenantManagement");

				handlers.Add(LeitorDoDiretorioDoSecureGate.CriarHandler(
					baseUrl, secao["ClientId"] ?? string.Empty, secao["ClientSecret"] ?? string.Empty, tokenStore));
			});

		services.AddScoped<ILeitorDoDiretorio>(serviceProvider => new LeitorDoDiretorioDoSecureGate(
			serviceProvider.GetRequiredService<IHttpClientFactory>()
				.CreateClient(LeitorDoDiretorioDoSecureGate.NomeDoHttpClient)));
	}

	private static IGestaoDeAcesso CriarGestaoDeAcesso(IServiceProvider serviceProvider)
	{
		return SecureGateTenantManagement.EstaDisponivel(serviceProvider)
			? ActivatorUtilities.CreateInstance<SecureGateGestaoDeAcesso>(serviceProvider)
			: ActivatorUtilities.CreateInstance<GestaoDeAcessoIndisponivel>(serviceProvider);
	}

	private static TOptions BindSection<TOptions>(IServiceProvider serviceProvider, string sectionKey, TOptions options)
		where TOptions : class
	{
		serviceProvider.GetRequiredService<IConfiguration>().GetSection(sectionKey).Bind(options);
		return options;
	}
}
