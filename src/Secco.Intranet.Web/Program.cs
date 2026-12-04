using Secco.Intranet.Application;
using Secco.Intranet.Application.Auditoria;
using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Infrastructure;
using Secco.Intranet.Web;
using Secco.Intranet.Web.Auditoria;
using Secco.Intranet.Web.Authentication;
using Secco.Intranet.Web.Conteudo;
using Secco.Intranet.Web.Diretorio;
using Secco.Intranet.Web.Exportacao;
using Secco.Intranet.Web.Hosting;
using Secco.Intranet.Web.Navigation;
using Secco.Intranet.Web.PreVisualizacao;
using Secco.Intranet.Web.Tenancy;
using Secco.Intranet.Web.Theming;
using Secco.SDK.AspNetCore.Extensions;
using Secco.SDK.AspNetCore.HealthChecks;
using Secco.SDK.EntityFrameworkCore.Migrations;
using Secco.SDK.Logging;

// Raiz de composição do monolito (ADR-0002): Secco.Intranet.Web (MVC) consome a
// Application layer diretamente, em processo — sem uma Api HTTP separada. A autenticação é
// um relying party OIDC contra o Secco.SecureGate (ADR-0023), registrada de forma LAZY por
// configuração via AddIntranetAuthentication() — presente a seção Secco:SecureGate:Authority,
// vira relying party de verdade; ausente, segue no modo aberto de DEV local/Testing (ver
// Secco.Intranet.Web.Authentication.IntranetAuthenticationExtensions). Por isso as extensões
// individuais do SDK são usadas em vez de AddSeccoPlatform()/UseSeccoPlatform() — essas
// exigem a seção Secco:Authentication (fail-fast) porque assumem um resource server JWT, e a
// Intranet é um cliente humano (cookie de sessão), não um resource server.

// HEALTHCHECK do container (ADR-0062 da plataforma): `dotnet Secco.Intranet.Web.dll healthcheck`
// consulta /health/ready do próprio processo e sai antes de montar o host.
if (SeccoHealthCheckCommand.IsHealthCheck(args))
{
	return await SeccoHealthCheckCommand.RunAsync();
}

var builder = WebApplication.CreateBuilder(args);

// Pré-visualização "acessar como": o filtro recusa toda escrita e todo download com o modo ligado.
builder.Services.AddControllersWithViews(opcoes => opcoes.Filters.Add<SomenteLeituraNaPreVisualizacaoFilter>());

// Datas nos formulários no padrão da cultura configurada (Intranet:Formatos:Cultura, padrão pt-BR).
builder.Services.AddIntranetFormatos(builder.Configuration);

// A página do setor mora na raiz (/{slug}/…): a restrição recusa os slugs reservados, que vêm
// das rotas registradas — uma RCL referenciada reserva os dela sem editar o core.
builder.Services.AddSingleton<ISlugsReservados, SlugsReservadosDasRotas>();
builder.Services.AddSingleton<ISlugsReservadosDeBiblioteca, SlugsReservadosDeBibliotecaDasRotas>();
builder.Services.Configure<RouteOptions>(opcoes =>
	opcoes.ConstraintMap[SlugDeSetorRouteConstraint.Nome] = typeof(SlugDeSetorRouteConstraint));

// Sistema de temas (ADR-0003/ADR-0004): o expander da precedencia as views do tema ativo.
builder.Services.AddIntranetTheming();
// Itens extras do menu principal (ADR-0011 da Intranet): o catalogo le as application
// parts no primeiro uso, entao uma RCL externa so precisa estar referenciada.
builder.Services.AddSingleton<CatalogoDeItensDoMenuPrincipal>();
builder.Services.AddSingleton<IRenderizadorMarkdown, RenderizadorMarkdown>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAtorAtual, AtorDoHttpContext>();
builder.Services.AddScoped<IPermissoesDeSetor, PermissoesDeSetor>();
builder.Services.AddScoped<AcessoAoRecursoDoSetor>();
builder.Services.AddScoped<Secco.Intranet.Web.Processos.QuemAgeDaRequisicao>();
builder.Services.AddScoped<Secco.Intranet.Web.Votacoes.EleitorDaRequisicao>();
builder.Services.AddScoped<IPermissoesDeBiblioteca, PermissoesDeBiblioteca>();
builder.Services.AddScoped<AcessoABiblioteca>();

// Cross-cutting individual do SDK (ADR-0004): correlação, tenancy (ADR-0005) e health
// checks. Sem AddSeccoAuthentication() — ver comentário acima (autorização por permissão,
// AddSeccoAuthorization(), é registrada abaixo, incondicional).
builder.Services.AddSeccoCorrelation();
builder.Services.AddSeccoTenancy();
builder.Services.AddSeccoHealthChecks();

// Sink ILogger -> LogStream (ADR-0006): presente a seção Secco:LogStream, o log vai para lá;
// ausente, o ILogger local segue sozinho.
builder.Services.AddLogStream(opcoes =>
{
    opcoes.ServiceName = "intranet";

    // O Enabled do pacote vem true por padrão, e aí o validador passa a exigir BaseUrl,
    // credenciais e scope — sem a seção, a aplicação nem subiria. Desligar aqui é o que
    // torna o envio opcional de verdade.
    if (string.IsNullOrWhiteSpace(opcoes.BaseUrl))
    {
        opcoes.Enabled = false;
    }
});

// Dados de DEV em caminho relativo ao content root e chaves do DataProtection em pasta (ADR-0014).
builder.Configuration.ResolverCaminhosDeDados(builder.Environment.ContentRootPath);
builder.Services.AddIntranetProtecaoDeDados(builder.Configuration);

builder.Services.AddIntranetApplication();
builder.Services.AddIntranetInfrastructure(builder.Configuration);
// Exportação Excel/PDF para RCLs (ADR-0013): SDK, trilha fail-closed e limite por pessoa.
builder.Services.AddIntranetExportacao();
builder.Services.AddIntranetAuthentication(builder.Configuration, builder.Environment);

// Secco:SecureGate:Authority ausente derruba o startup em Production, nao so deixa os
// controllers caírem no modo aberto de Development sem ninguém notar (ADR-0020).
builder.Services.AddHostedService<ValidacaoSecureGateHostedService>();

// ADR-0021: autorização por permissão, incondicional — o ambiente Testing não configura
// SecureGate, mas precisa da policy dinâmica rodando de verdade (mesmo padrão dos gates por nome
// de Role de hoje, com claims falsas e autorização real). Sem SecureGate real, o próprio
// AddSeccoAuthorization() já registra um resolvedor por configuração (nega tudo por padrão).
builder.Services.AddSeccoAuthorization();

// Proxy reverso (ADR-0062 da plataforma): Secco:ReverseProxy:Enabled, com KnownNetworks
// obrigatório quando ligado (a aplicação não sobe sem ele). Só X-Forwarded-For/-Proto, um salto,
// e só vindos das redes listadas.
builder.Services.AddSeccoForwardedHeaders();

// Cabeçalhos de segurança (ADR-0057 da plataforma): CSP sem script nem estilo inline, nosniff,
// Referrer-Policy, Permissions-Policy, frame-ancestors e HSTS. Ver IntranetSecurityHeadersExtensions.
builder.Services.AddIntranetSecurityHeaders();

// Botão de chat do Diretório (Intranet:Chat:*): só monta o endereço do provedor, nunca o chama.
builder.Services.AddIntranetChat(builder.Configuration);

var app = builder.Build();

// Processo controlado (ADR-0005; ADR-0038 da plataforma): `dotnet Secco.Intranet.Web.dll migrate`
// aplica as migrations de todos os tenants do catálogo e o seed de referência, e sai sem subir o
// servidor. O deploy o executa antes de subir a versão nova.
if (SeccoCommands.IsMigrate(args))
{
	return await app.Services.RunSeccoMigrationsAsync() ? 0 : 1;
}

// Primeiro do pipeline (ADR-0020): esquema e IP do cliente corrigidos antes de qualquer decisão
// por eles, inclusive o HSTS dos cabeçalhos de segurança. Desligado, não faz nada.
app.UseSeccoForwardedHeaders();

// Logo depois: os cabeçalhos saem no OnStarting, inclusive na página de erro e no 404 do
// UseStatusCodePages. O HSTS também vem daqui, por isso não há UseHsts().
app.UseSeccoSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
	// ADR-0020: nunca expor stack trace/detalhe interno fora de Development.
	app.UseExceptionHandler("/Home/Error");
}

app.UseStatusCodePages();
app.UseStaticFiles();
app.UseRouting();

app.UseSeccoCorrelation();

if (IntranetAuthenticationExtensions.IsConfigured(app.Configuration))
{
	app.UseAuthentication();
}

if (app.Environment.IsDevelopment())
{
	// Suprimento interino de tenant para navegação manual em DEV (ADR-0020: nunca em
	// produção — ver comentário na própria classe). Precisa vir antes de
	// UseSeccoTenancy(), que é quem efetivamente resolve o TenantContext do escopo. Com a
	// autenticação configurada, a claim tenant_id normalmente já vem do cookie — este
	// middleware vira no-op nesse caso (só age quando a requisição não carrega a claim).
	app.UseMiddleware<DevelopmentTenantMiddleware>();
}

app.UseSeccoTenancy();

// Pré-visualização "acessar como" (ADR-0060 da plataforma): troca os perfis do intranet-admin pelos do alvo.
// Antes da autorização, que decide com os perfis já trocados; roda mesmo sem autenticação configurada.
app.UseMiddleware<PreVisualizacaoMiddleware>();

if (IntranetAuthenticationExtensions.IsConfigured(app.Configuration))
{
	app.UseAuthorization();
}

// Limite de exportação por pessoa (ADR-0013): depois da autenticação e da tenancy, para a partição
// enxergar o sub. Só age nas rotas com [EnableRateLimiting(PoliticaDeExportacao.Nome)].
app.UseRateLimiter();

app.MapSeccoHealthChecks();

// O navegador pede /favicon.ico na raiz quando a resposta não declara ícone (a foto servida
// direto, as páginas de erro em texto puro). O ícone é do tema — cada um tem a sua cor —, então a
// raiz aponta para o SVG do tema ativo, sem exigir login: senão o ícone viraria desafio de login.
app.MapGet("/favicon.ico", (HttpContext http, ThemeOptions tema) =>
		Results.Redirect($"{http.Request.PathBase}/_content/Secco.Intranet.Themes.{tema.Nome}/favicon.svg"))
	.AllowAnonymous()
	.ExcludeFromDescription();

app.MapControllerRoute(
	name: "default",
	pattern: "{controller=Mural}/{action=Index}/{id?}");

if (app.Environment.IsDevelopment())
{
	// Em DEV, o mesmo código do verbo migrate: F5 continua automático. Fora daqui, o tenant novo
	// migra no primeiro uso, e o resto é o verbo, nunca efeito colateral de startup.
	await app.Services.RunSeccoMigrationsAsync();
}

await app.RunAsync();
return 0;

/// <summary>Ponto de entrada exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
