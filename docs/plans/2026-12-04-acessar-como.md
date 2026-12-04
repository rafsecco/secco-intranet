# "Acessar como" (pré-visualização por perfis) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** O `intranet-admin` vê a intranet com os perfis efetivos de outra pessoa, em modo só leitura, com faixa visível, expiração de 30 min e trilha de início e fim.

**Architecture:** O estado do modo mora numa tabela do tenant (`tb_pre_visualizacoes`), uma linha por quem pré-visualiza. Um middleware, depois da tenancy e antes da autorização, troca as claims `role` do usuário pelos perfis do alvo. Um filtro global do MVC recusa escrita e download com uma página do tema. A faixa é um view component do core com markup em cada tema.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core (SQL Server e PostgreSQL), xUnit + AwesomeAssertions, `Secco.SecureGate.Client` 0.27.0.

**Spec:** [`docs/specs/2026-12-04-acessar-como-design.md`](../specs/2026-12-04-acessar-como-design.md)

## Global Constraints

- Expiração absoluta de **30 minutos** a partir do início, sem renovação.
- Só `intranet-admin` inicia o modo e só a quem tem `intranet-admin` o modo se aplica.
- Trilha de início **fail-closed** (`ITrilhaObrigatoria`); trilha de fim **fail-open** (`ITrilhaDeAuditoria`).
- Verbos: `acesso.pre-visualizacao-iniciar` e `acesso.pre-visualizacao-encerrar`; recurso `acesso` (`RecursosDeAuditoria.Acesso`); id do recurso = id do alvo.
- Nada do modo no cookie, em header ou em parâmetro, exceto o id do alvo no `POST` de início.
- Banco: notação húngara pela convention (ADR-0017 da plataforma, skill `secco-db-naming`). Migration em par: `src/Secco.Intranet.Migrations.SqlServer` e `src/Secco.Intranet.Migrations.Postgres`.
- Views sem script nem estilo inline (CSP, ADR-0057 da plataforma). Dark/light nos dois temas.
- Indentação: tabs em `.cs`/`.cshtml`; espaços 2 em `.scss`/`.json`. Testes `Metodo_Cenario_Resultado`; AwesomeAssertions.
- Antes de cada commit: `git branch --show-current` deve dizer `acessar-como`.

## Review Focus

1. **`POST` sem token antifalsificação durante o modo** deve dar `403` do filtro, nunca `400` do antifalsificação. Teste na Task 4.
2. **Quem perdeu o `intranet-admin` com uma linha ainda vigente** não pode ficar com os perfis do alvo. Teste na Task 4.
3. **Exportação de RCL** (rota com `EnableRateLimiting(PoliticaDeExportacao.Nome)`) é recusada no modo, mesmo sem `[BloqueadoNaPreVisualizacao]`. Teste na Task 4.
4. **Alvo com nome em branco** usa o e-mail na faixa; alvo desativado, bloqueado ou com vínculo suspenso mostra o aviso. Teste na Task 2.
5. **Segundo início com uma linha já existente** substitui a anterior, sem violar o índice único. Teste na Task 1.

---

### Task 1: Entidade, mapeamento, repositório e migration

**Files:**
- Create: `src/Secco.Intranet.Domain/Acesso/PreVisualizacao.cs`
- Create: `src/Secco.Intranet.Application/Acesso/IPreVisualizacaoRepository.cs`
- Create: `src/Secco.Intranet.Infrastructure/Mappings/PreVisualizacaoConfiguration.cs`
- Create: `src/Secco.Intranet.Infrastructure/Repositories/PreVisualizacaoRepository.cs`
- Modify: `src/Secco.Intranet.Infrastructure/Contexts/IntranetDbContext.cs` (DbSet `PreVisualizacoes`)
- Modify: `src/Secco.Intranet.Infrastructure/IntranetInfrastructureExtensions.cs` (registro scoped, ao lado de `IPosicaoMenuRepository`)
- Create: migration `PreVisualizacoes` nos dois projetos de migration
- Test: `tests/Secco.Intranet.Tests/Unit/PreVisualizacaoTests.cs`, `tests/Secco.Intranet.Tests/Integration/PreVisualizacaoRepositoryTests.cs`

**Interfaces:**
- Produces (Domain, namespace `Secco.Intranet.Domain.Acesso`):
  - `public sealed class PreVisualizacao : BaseEntity`
  - `public static readonly TimeSpan Duracao = TimeSpan.FromMinutes(30);`
  - `public static PreVisualizacao Iniciar(string quemVe, Guid alvoId, string rotuloDoAlvo, IReadOnlyCollection<string> perfis, string? avisoDaConta, DateTimeOffset agora)`: lança `ArgumentException` para `quemVe`/`rotuloDoAlvo` em branco e para perfil com vírgula; `ExpiraEm = agora + Duracao`.
  - Propriedades: `string QuemVe` (máx. 64), `Guid AlvoId`, `string RotuloDoAlvo` (máx. 256), `string Perfis` (perfis unidos por `,`, máx. 4000), `string? AvisoDaConta` (máx. 200), `DateTimeOffset IniciadaEm`, `DateTimeOffset ExpiraEm`.
  - `public IReadOnlyList<string> ListaDePerfis()` e `public bool Vencida(DateTimeOffset agora) => agora >= ExpiraEm;`
- Produces (Application, `Secco.Intranet.Application.Acesso`):
  - `public interface IPreVisualizacaoRepository`
  - `Task<PreVisualizacao?> ObterDeAsync(string quemVe, CancellationToken cancellationToken = default);` (desrastreada)
  - `Task SubstituirAsync(PreVisualizacao nova, CancellationToken cancellationToken = default);` — apaga a de `nova.QuemVe` e grava a nova num só `SaveChangesAsync`.
  - `Task<PreVisualizacao?> RemoverDeAsync(string quemVe, CancellationToken cancellationToken = default);` — devolve a removida, ou `null`.
- Mapeamento: índice único em `QuemVe`.

- [ ] **Step 1: Testes da entidade** (`PreVisualizacaoTests`):
  - `Iniciar_DadosValidos_ExpiraEmTrintaMinutos`: `ExpiraEm == agora.AddMinutes(30)`, `ListaDePerfis()` igual à entrada (`["financeiro-user", "tenant-member"]`).
  - `Iniciar_SemPerfis_ListaVazia`: `ListaDePerfis()` vazia, sem lançar.
  - `Iniciar_PerfilComVirgula_Lanca`, `Iniciar_QuemVeEmBranco_Lanca`.
  - `Vencida_NoInstanteDeExpirar_True` e `Vencida_UmTickAntes_False`.
- [ ] **Step 2:** Rodar `dotnet test --filter PreVisualizacaoTests` → FAIL (tipo inexistente).
- [ ] **Step 3:** Implementar entidade, porta, mapeamento (molde de `PosicaoMenuConfiguration`), repositório (molde de `PosicaoMenuRepository`), DbSet e registro.
- [ ] **Step 4: Testes do repositório contra o banco do `IntranetWebFactory`** (`PreVisualizacaoRepositoryTests`, `IClassFixture<IntranetWebFactory>`, `EnsureDatabaseMigratedAsync` no `InitializeAsync`, repositório resolvido num escopo com o tenant Alfa, como os outros testes de repositório):
  - `SubstituirAsync_SegundoInicioDoMesmoQuemVe_FicaSoONovo` (Review Focus 5): duas chamadas com alvos diferentes → `ObterDeAsync` devolve o segundo alvo.
  - `RemoverDeAsync_SoRemoveODeQuemVe`: linhas de `a` e `b`; remover `a` devolve a de `a`, e `b` continua.
  - `RemoverDeAsync_SemLinha_Null`.
- [ ] **Step 5: Migration em par:**
  `dotnet ef migrations add PreVisualizacoes --project src/Secco.Intranet.Migrations.SqlServer --output-dir Migrations` e o mesmo com `src/Secco.Intranet.Migrations.Postgres`. Conferir que só nasce `tb_pre_visualizacoes`, com o índice único, e nada mais muda.
- [ ] **Step 6:** `dotnet test --filter "PreVisualizacaoTests|PreVisualizacaoRepositoryTests"` → PASS. Rodar também os testes de migration (`--filter Migra`) → PASS.
- [ ] **Step 7: Commit** `feat(acesso): estado da pre-visualizacao por perfis no banco do tenant`.

### Task 2: Detalhe do usuário com perfis efetivos e casos de uso de início e fim

**Files:**
- Modify: `src/Secco.Intranet.Application/Acesso/AcessoDtos.cs` (`UsuarioDetalheDto`)
- Modify: `src/Secco.Intranet.Infrastructure/Access/SecureGateGestaoDeAcesso.cs:101-120`
- Modify: `tests/Secco.Intranet.Tests/Support/DublesDeAcesso.cs` (`ComUsuario` e o que mais construir o DTO)
- Modify: `src/Secco.Intranet.Application/Auditoria/VerbosDeAuditoria.cs`, `src/Secco.Intranet.Application/IntranetErrors.cs`, `src/Secco.Intranet.Application/IntranetApplicationExtensions.cs`
- Create: `src/Secco.Intranet.Application/Acesso/IniciarPreVisualizacaoHandler.cs`, `src/Secco.Intranet.Application/Acesso/EncerrarPreVisualizacaoHandler.cs`
- Test: `tests/Secco.Intranet.Tests/Unit/IniciarPreVisualizacaoHandlerTests.cs`, `tests/Secco.Intranet.Tests/Unit/EncerrarPreVisualizacaoHandlerTests.cs`

**Interfaces:**
- Consumes: `PreVisualizacao`, `IPreVisualizacaoRepository` (Task 1).
- Produces:
  - `UsuarioDetalheDto` ganha, **no fim e com padrão** (o record é posicional e tem construtores nos testes): `IReadOnlyList<string>? PerfisEfetivos = null, string? Nome = null, bool VinculoSuspenso = false`. O mapeamento preenche com `u.EffectiveRoles`, `u.DisplayName` e `u.Membership == "Suspended"`.
  - `VerbosDeAuditoria.AcessoPreVisualizacaoIniciar = "acesso.pre-visualizacao-iniciar"` e `AcessoPreVisualizacaoEncerrar = "acesso.pre-visualizacao-encerrar"`.
  - `IntranetErrors.Acesso.PreVisualizarASiMesmo` (Validation, "Para ver a intranet como você mesmo, basta sair da pré-visualização.") e `IntranetErrors.Acesso.PreVisualizacaoSemIdentidade` (Validation, "Não foi possível identificar quem está pedindo a pré-visualização.").
  - `public enum MotivoDoFimDaPreVisualizacao { Saiu = 1, Expirou = 2 }` (serializado como `saiu`/`expirou` na metadata).
  - `public sealed class IniciarPreVisualizacaoHandler(IGestaoDeAcesso gestao, ITrilhaObrigatoria trilha, IAtorAtual ator, IPreVisualizacaoRepository repositorio, TimeProvider relogio)` com `Task<Result> HandleAsync(Guid usuarioId, CancellationToken cancellationToken = default)`.
  - `public sealed class EncerrarPreVisualizacaoHandler(IPreVisualizacaoRepository repositorio, ITrilhaDeAuditoria trilha, IAtorAtual ator)` com `Task HandleAsync(MotivoDoFimDaPreVisualizacao motivo, CancellationToken cancellationToken = default)`: remove a linha do `sub` do ator; se removeu, registra o fim com `{ usuarioId, motivo }`; sem ator ou sem linha, não faz nada.
  - Ambos registrados como scoped.

Regras do início, nesta ordem: ator nulo → `PreVisualizacaoSemIdentidade`; alvo = ator (`RegrasDeIntranetAdmin.EhOProprio`) → `PreVisualizarASiMesmo`; falha do `ObterUsuarioAsync` → a mesma falha; perfis = `PerfisEfetivos ?? Perfis`; rótulo = `Nome` se não estiver em branco, senão `Email`; aviso da conta:

| Condição | Texto |
|---|---|
| `Situacao == Desativado` | `Conta desativada: hoje esta pessoa não consegue entrar.` |
| `Situacao == Bloqueado` | `Conta bloqueada por tentativas de login: hoje esta pessoa não consegue entrar.` |
| `VinculoSuspenso` | `Vínculo com a empresa suspenso: hoje esta pessoa não consegue entrar.` |
| demais | `null` |

Depois a trilha obrigatória (`{ usuarioId, email, perfis }`); se falhar, devolve a falha **sem gravar**; se passar, `SubstituirAsync` e `Result.Success()`.

- [ ] **Step 1: Testes do início** (dublês `GestaoDeAcessoFalsa`, `AtorDeAcessoFalso`, uma trilha obrigatória falsa como a de `TrilhaDeExportacaoTests`, repositório em memória local ao teste, `FakeTimeProvider` ou equivalente já usado no projeto):
  - `HandleAsync_AlvoValido_GravaComPerfisEfetivosERegistraTrilha`: `PerfisEfetivos = ["financeiro-user","tenant-member"]` → linha gravada com esses perfis, trilha com o verbo `acesso.pre-visualizacao-iniciar` e `RecursoId == alvo`.
  - `HandleAsync_SemPerfisEfetivos_UsaOsAtribuidos`.
  - `HandleAsync_NomeEmBranco_RotuloEOEmail` e `HandleAsync_ComNome_RotuloEONome` (Review Focus 4).
  - `HandleAsync_ContaDesativada_GravaOAviso`, idem bloqueada e vínculo suspenso, com os textos da tabela.
  - `HandleAsync_TrilhaRecusada_NaoGravaEDevolveAFalha`.
  - `HandleAsync_ASiMesmo_PreVisualizarASiMesmo`, `HandleAsync_SemAtor_PreVisualizacaoSemIdentidade`, `HandleAsync_UsuarioInexistente_UsuarioNaoEncontrado` (nenhum dos três grava nem registra).
- [ ] **Step 2: Testes do fim:** `HandleAsync_ComLinha_RemoveERegistraOMotivo` (metadata contém `"motivo":"expirou"` para `Expirou`), `HandleAsync_SemLinha_NaoRegistra`.
- [ ] **Step 3:** Rodar os testes → FAIL.
- [ ] **Step 4:** Implementar DTO, mapeamento, dublês, verbos, erros, handlers e registro.
- [ ] **Step 5:** `dotnet build` sem avisos e `dotnet test --filter "PreVisualizacao|Acesso"` → PASS.
- [ ] **Step 6: Commit** `feat(acesso): iniciar e encerrar a pre-visualizacao com trilha`.

### Task 3: Middleware de troca de perfis

**Files:**
- Create: `src/Secco.Intranet.Web/PreVisualizacao/PreVisualizacaoAtiva.cs`
- Create: `src/Secco.Intranet.Web/PreVisualizacao/PreVisualizacaoMiddleware.cs`
- Modify: `src/Secco.Intranet.Web/Program.cs` (entre `app.UseSeccoTenancy()` e o `UseAuthorization`, sem condição)
- Test: `tests/Secco.Intranet.Tests/Unit/PreVisualizacaoMiddlewareTests.cs`

**Interfaces:**
- Consumes: `IPreVisualizacaoRepository`, `EncerrarPreVisualizacaoHandler`, `MotivoDoFimDaPreVisualizacao` (Task 2), `AcessoAdministrativo.SomenteIntranetAdmin`, `SeccoClaims.Subject`/`SeccoClaims.Role`.
- Produces:
  - `public sealed record PreVisualizacaoAtiva(Guid AlvoId, string RotuloDoAlvo, IReadOnlyList<string> Perfis, string? AvisoDaConta, DateTimeOffset ExpiraEm);` guardado em `HttpContext.Features.Set<PreVisualizacaoAtiva>(...)`; lido por `context.Features.Get<PreVisualizacaoAtiva>()`.
  - `public sealed class PreVisualizacaoMiddleware(RequestDelegate next)` com `InvokeAsync(HttpContext context, IPreVisualizacaoRepository repositorio, EncerrarPreVisualizacaoHandler encerrar, TimeProvider relogio)`.
  - `public const string RotaDeSaida = "/PreVisualizacao/Sair";`

Comportamento: sem autenticação, sem `sub` ou sem `intranet-admin` → `next` sem consultar o repositório. Sem linha → `next`. Linha vencida → `encerrar.HandleAsync(Expirou)` e `next` sem o modo. Caminho igual a `RotaDeSaida` (sem diferenciar maiúsculas) → `next` sem trocar. Senão: novo `ClaimsPrincipal` com uma `ClaimsIdentity` de mesmo `AuthenticationType`, `NameClaimType` e `RoleClaimType`, com todas as claims originais menos as `role`, mais uma `role` por perfil do alvo; feature definida; `next`. Escrita não é bloqueada aqui (é o filtro da Task 4), exceto endpoint **sem** `ControllerActionDescriptor` com método diferente de `GET`/`HEAD` → `403` sem corpo.

- [ ] **Step 1: Testes** (`DefaultHttpContext`, repositório falso, `next` que captura o `User`):
  - `Invoke_AdminComLinhaVigente_TrocaAsRolesEMantemOSub`: roles finais = perfis do alvo; `sub` e `name` originais; feature definida.
  - `Invoke_SemIntranetAdmin_NaoConsultaORepositorio` (Review Focus 2): linha existente para o `sub`, roles `["financeiro-admin"]` → roles inalteradas, repositório não chamado.
  - `Invoke_LinhaVencida_EncerraComExpirouESegueSemModo`.
  - `Invoke_RotaDeSaida_NaoTroca`.
  - `Invoke_PerfisVazios_FicaSemNenhumaRole`.
- [ ] **Step 2:** Rodar → FAIL.
- [ ] **Step 3:** Implementar e registrar no `Program.cs`, com comentário citando a ADR-0060 da plataforma.
- [ ] **Step 4:** Testes → PASS; suíte de integração de autorização existente (`--filter Autorizacao`) continua verde.
- [ ] **Step 5: Commit** `feat(acesso): middleware que aplica os perfis do alvo na pre-visualizacao`.

### Task 4: Só leitura, início e saída pela web

**Files:**
- Create: `src/Secco.Intranet.Web/PreVisualizacao/BloqueadoNaPreVisualizacaoAttribute.cs`
- Create: `src/Secco.Intranet.Web/PreVisualizacao/SomenteLeituraNaPreVisualizacaoFilter.cs`
- Create: `src/Secco.Intranet.Web/Controllers/PreVisualizacaoController.cs`
- Create: `src/Secco.Intranet.Web/Views/PreVisualizacao/SomenteLeitura.cshtml`
- Modify: `src/Secco.Intranet.Web/Controllers/AcessoController.cs` (action `PreVisualizar`), a view do detalhe do usuário (botão), `DocumentosController.Download` e `ProcessosController.Anexo` (atributo), `Program.cs` (filtro global em `AddControllersWithViews`)
- Test: `tests/Secco.Intranet.Tests/Integration/PreVisualizacaoTests.cs`

**Interfaces:**
- Consumes: `PreVisualizacaoAtiva`, `PreVisualizacaoMiddleware.RotaDeSaida` (Task 3); os handlers (Task 2).
- Produces:
  - `[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)] public sealed class BloqueadoNaPreVisualizacaoAttribute : Attribute` (só marcador).
  - `public sealed class SomenteLeituraNaPreVisualizacaoFilter : IAsyncAuthorizationFilter, IOrderedFilter` com `Order => int.MinValue`. Com a feature presente, recusa com `ViewResult` `~/Views/PreVisualizacao/SomenteLeitura.cshtml` e status `403` quando: o método não é `GET`/`HEAD` e a action não é `PreVisualizacaoController.Sair`; ou a action/controller tem `BloqueadoNaPreVisualizacaoAttribute`; ou tem `EnableRateLimitingAttribute` com `PolicyName == PoliticaDeExportacao.Nome`.
  - `AcessoController.PreVisualizar(Guid id)`: `[HttpPost]` pela rota convencional, como `DesativarUsuario` (`/Acesso/PreVisualizar/{id}`), `[ValidateAntiForgeryToken]`; sucesso → redirect para o Mural; falha → `TempData[FeedbackViewComponent.ChaveDaMensagemDeErro]` com a descrição e volta ao detalhe.
  - `PreVisualizacaoController.Sair()`: `[HttpPost]` pela rota convencional (`/PreVisualizacao/Sair`), `[ValidateAntiForgeryToken]`, sem gate de papel; chama `EncerrarPreVisualizacaoHandler(Saiu)` e redireciona ao detalhe do usuário em `/Acesso/Usuario/{alvoId}` (alvo lido da feature antes de encerrar; sem feature, ao Mural).
  - Página `SomenteLeitura`: `_PageHeader` "Pré-visualização é só leitura" e texto "Saia da pré-visualização para fazer alterações ou baixar arquivos." com o formulário de saída.

- [ ] **Step 1: Testes de integração** (`IntranetWebFactory`; para os cenários do modo, gravar a linha direto pelo repositório num escopo do tenant Alfa e mandar `X-Test-Roles: intranet-admin` + `X-Test-User: {sub}`; dublê de `IGestaoDeAcesso` e `ITrilhaObrigatoria` pelas propriedades da factory):
  - `Mural_NoModo_NaoMostraOItemAcesso` e `Acesso_NoModo_403` (o alvo não é `intranet-admin`).
  - `Post_NoModoSemTokenAntifalsificacao_403` (Review Focus 1): `POST /Acesso/CriarPerfil` com o alvo `intranet-admin`, e `POST` numa rota de setor, ambos `403` com o texto "só leitura".
  - `Download_NoModo_403` (documento) e `Exportacao_NoModo_403` (Review Focus 3): usar a rota de exportação que `ExportacaoTests` já exercita.
  - `Sair_NoModo_ApagaALinhaEVoltaAoDetalhe`: `GET` de uma página para pegar o token, `POST /PreVisualizacao/Sair` → redirect para `/Acesso/Usuario/{alvo}`; depois, `/Acesso` volta a `200`.
  - `LinhaVencida_Ignorada`: linha com `agora` antigo → `/Acesso` `200` e linha apagada.
  - `PreVisualizar_SemIntranetAdmin_403` (acrescentar a rota em `AcessoAutorizacaoTests.RotasPost` em vez de teste novo).
  - `PreVisualizar_ComIntranetAdmin_GravaERedirecionaAoMural` (com token antifalsificação pela página de detalhe).
- [ ] **Step 2:** Rodar → FAIL.
- [ ] **Step 3:** Implementar atributo, filtro, controller, view, ação, botão "Ver como esta pessoa" no detalhe do usuário e atributos nos dois downloads.
- [ ] **Step 4:** `dotnet test --filter "PreVisualizacao|AcessoAutorizacao"` → PASS.
- [ ] **Step 5: Commit** `feat(acesso): acessar como - inicio, saida e modo somente leitura`.

### Task 5: Faixa nos dois temas

**Files:**
- Create: `src/Secco.Intranet.Web.Theming/Contracts/PreVisualizacaoModel.cs`
- Create: `src/Secco.Intranet.Web/ViewComponents/PreVisualizacaoViewComponent.cs`
- Create: `src/Secco.Intranet.Themes.Vertical/Themes/Vertical/Views/Shared/Components/PreVisualizacao/Default.cshtml` e o mesmo em `Themes.Horizontal`
- Modify: os dois `_Layout.cshtml` (invocar logo depois do `</header>`), os dois `wwwroot/scss/_components.scss`, os `css/theme.css` compilados, `docs/temas.md` (tabela do contrato e a regra de invocação no layout)
- Test: `tests/Secco.Intranet.Tests/Integration/PreVisualizacaoFaixaTests.cs`

**Interfaces:**
- Consumes: `PreVisualizacaoAtiva` (Task 3), `PreVisualizacaoMiddleware.RotaDeSaida`.
- Produces: `public sealed record PreVisualizacaoModel(string RotuloDoAlvo, IReadOnlyList<string> Perfis, string? AvisoDaConta, string ExpiraAs, string AcaoDeSaida);` (`ExpiraAs` já formatado `HH:mm` na cultura/fuso da instalação, como as outras datas da tela). O componente devolve `Content(string.Empty)` sem a feature.

Texto fixo da faixa: "Você está vendo a intranet como **{RotuloDoAlvo}**" · perfis · aviso da conta (quando houver) · "Notificações, pendências e dados de outros sistemas continuam sendo os seus." · "Até {ExpiraAs}" · botão "Sair da pré-visualização" (form `POST` com `@Html.AntiForgeryToken()`). Elemento com `role="status"` e a classe `sc-pre-visualizacao`, cor de aviso nos dois modos.

- [ ] **Step 1: Testes** (`[Theory]` com `Temas => { "Vertical", "Horizontal" }`, molde de `DocumentoHierarquiaTelaTests`):
  - `Mural_NoModo_MostraAFaixaComRotuloPerfisEBotaoDeSair`: HTML contém `sc-pre-visualizacao`, o rótulo, cada perfil e `action="/PreVisualizacao/Sair"`.
  - `Mural_NoModoComContaDesativada_MostraOAviso`.
  - `Mural_ForaDoModo_SemFaixa`.
- [ ] **Step 2:** Rodar → FAIL.
- [ ] **Step 3:** Implementar model, componente, markup nos dois temas e SCSS; `npm --prefix src/Secco.Intranet.Themes.Vertical run build` e o mesmo para `Horizontal` (CSS compilado é versionado).
- [ ] **Step 4:** Testes → PASS. Conferir na tela, nos dois temas, claro e escuro (skill `run`), que a faixa aparece e o "Sair" funciona.
- [ ] **Step 5: Commit** `feat(temas): faixa da pre-visualizacao nos temas Vertical e Horizontal`.

### Task 6: Documentação e fechamento

**Files:**
- Modify: `docs/roadmap.md` (item ⛔ "Acessar como" → `[x]`, sem ⛔, com data, spec e plano), `docs/plataforma.md` (linha da #6 em "Atendidas": `Secco.SecureGate.Client` **0.27.0** (2026-12-03), ADR-0060, e como foi adotado), `CHANGELOG.md` (seção "Acessar como" em `[Não lançado]`, com o `migrate` da migration `PreVisualizacoes`), `docs/specs/2026-12-04-acessar-como-design.md` (estado: entregue).

- [ ] **Step 1:** Editar os quatro arquivos.
- [ ] **Step 2:** `dotnet build` sem avisos e `dotnet test` inteiro → PASS.
- [ ] **Step 3: Commit** `docs: acessar como entregue (secco-platform#6, ADR-0060)`.
