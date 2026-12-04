# Tema próprio isolado — plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Quem adota cria `src/Secco.Intranet.Themes.<Nome>/`, configura `Intranet:Theme:Nome` e tem o tema compilado, servido e conferido pelos testes do contrato, sem editar arquivo do core.

**Architecture:** A Web referencia os temas por curinga no nome do projeto. Uma validação de options na subida recusa um `Intranet:Theme:Nome` sem RCL carregada com esse nome. Os testes do contrato do tema leem a lista de temas das pastas `src/Secco.Intranet.Themes.*`, em vez de ter Vertical e Horizontal fixos.

**Tech Stack:** .NET 10, ASP.NET Core MVC (Razor Class Library, `ApplicationPartManager`, `IValidateOptions`), MSBuild, xUnit + AwesomeAssertions.

**Spec:** [docs/specs/2026-12-04-tema-proprio-isolado-design.md](../specs/2026-12-04-tema-proprio-isolado-design.md)

## Global Constraints

- Convenção: projeto e assembly `Secco.Intranet.Themes.<Nome>`, views em `Themes/<Nome>/Views`, assets em `_content/Secco.Intranet.Themes.<Nome>/`.
- Comparação do nome do tema **exata (ordinal)**.
- `Intranet:Theme:Nome` vazio ou só espaços vale `Vertical` (`ThemeOptions.DefaultTheme`).
- O verbo `migrate` não valida tema.
- Testes de página e de tela (Playwright) continuam com `[InlineData("Vertical")]`/`[InlineData("Horizontal")]`; só os testes do contrato do tema percorrem os temas encontrados.
- Build com 0 warnings; `dotnet test` completo antes do push. Commits direto na `main` em Conventional Commits, em português, sem acento na mensagem, com `Co-Authored-By`. Arquivos `.cs`, `.cshtml` e `.csproj` com tabs. Exceção: `.csproj` com espaços onde o arquivo já usa espaços (o `Secco.Intranet.Web.csproj` usa 2 espaços).

## Review Focus

- **`Intranet:Theme:Nome` vazio** (`Intranet__Theme__Nome=` no `.env`): hoje o bind põe `""` e as views ficam sem tema. Deve valer `Vertical`. É coberto pelo teste `NomeVazio_UsaOTemaPadrao` da Task 2.
- **Nome com caixa errada** (`vertical`): deve impedir a subida, e a mensagem deve listar `Vertical`. É coberto pelo `[InlineData("vertical")]` da Task 2.
- **Pasta `src/Secco.Intranet.Themes.X` sem o `.csproj` com o mesmo nome** (rascunho, cópia pela metade): não pode virar tema na lista dos testes nem quebrar o build. `TemasInstalados` exige o `.csproj` com o nome da pasta, e o curinga do MSBuild também exige.
- **`migrate` com tema inválido:** o processo de migração não pode falhar por causa do tema. É coberto pelo teste `Migrate_ComTemaInexistente_NaoValidaOTema` da Task 2.
- **Tema de rascunho, que não vai para o commit, seguindo o guia:** compila, entra na lista, passa no contrato e sobe. A Task 3 confere isso uma vez, à mão.

---

### Task 1: Descoberta por nome e testes do contrato para todo tema

**Files:**
- Modify: `src/Secco.Intranet.Web/Secco.Intranet.Web.csproj` (as duas `ProjectReference` dos temas e o comentário acima delas)
- Create: `tests/Secco.Intranet.Tests/Support/TemasInstalados.cs`
- Create: `tests/Secco.Intranet.Tests/Unit/ContratoDoTemaTests.cs`
- Create: `tests/Secco.Intranet.Tests/Integration/TemaInstaladoTests.cs`
- Modify: `tests/Secco.Intranet.Tests/Unit/NavegacaoETemaTests.cs`: sair `CssDoTema_DefineUmaClassePorMatizDoSetorHue` e `CssDoTema_BarraDaVotacao_TemLarguraValidaEmCadaPasso`, que vão para `ContratoDoTemaTests` com o mesmo corpo

**Interfaces:**
- Produces:
  - `public static class TemasInstalados` (namespace `Secco.Intranet.Tests.Support`) com:
    - `public static IReadOnlyList<string> Nomes { get; }`: sufixo de cada pasta `src/Secco.Intranet.Themes.<Nome>` que contém `Secco.Intranet.Themes.<Nome>.csproj`, em ordem ordinal;
    - `public static TheoryData<string> Dados`, para `MemberData`;
    - `public static string Pasta(string nome)`: caminho absoluto da pasta do tema.
  - A raiz do repositório é achada subindo até `Secco.Intranet.slnx`, como em `NavegacaoETemaTests`.

- [ ] **Step 1: Escrever os testes**

`ContratoDoTemaTests`. Todos os `[Theory]` usam `[MemberData(nameof(TemasInstalados.Dados), MemberType = typeof(TemasInstalados))]` e leem `wwwroot/css/theme.css` do tema:
- `TemasInstalados_IncluemOTemaPadrao` (`[Fact]`): `TemasInstalados.Nomes.Should().Contain(ThemeOptions.DefaultTheme)`.
- `CssDoTema_DefineUmaClassePorMatizDoSetorHue(string tema)`: movido, com o caminho vindo de `TemasInstalados.Pasta(tema)`.
- `CssDoTema_BarraDaVotacao_TemLarguraValidaEmCadaPasso(string tema)`: idem.
- `CssDoTema_DefineAsClassesQueOCoreUsa(string tema)`: para n de 0 a 10, `css.Should().Contain($".sc-list__item--nivel-{n}")`; e `css.Should().Contain(".sc-recorte-foto")`.
- `CssDoTema_TemClaroEEscuro(string tema)`: `css.Should().MatchRegex(@"prefers-color-scheme:\s*dark")` e `css.Should().MatchRegex(@"\[data-bs-theme=""?dark""?\]")`. O CSS compilado tira as aspas.
- `Tema_TemAsViewsDoContrato(string tema)`: cada arquivo abaixo existe em `Themes/<tema>/Views`, e a mensagem cita o arquivo que falta:
  ```
  _ViewImports.cshtml
  Shared/_Layout.cshtml, Shared/_PageHeader.cshtml, Shared/_Card.cshtml, Shared/_Badge.cshtml,
  Shared/_Avatar.cshtml, Shared/_Organograma.cshtml, Shared/_ListaDeDocumentos.cshtml,
  Shared/_EmptyState.cshtml, Shared/_Pagination.cshtml,
  Shared/Components/Navigation/Default.cshtml, Shared/Components/UserMenu/Default.cshtml,
  Shared/Components/Feedback/Default.cshtml, Shared/Components/Notificacoes/Default.cshtml,
  Shared/Components/PreVisualizacao/Default.cshtml
  ```

`TemaInstaladoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime`, com `InitializeAsync => factory.EnsureDatabaseMigratedAsync()`, como em `DemonstracaoTests`:
- `[Theory] [MemberData(...)] TemaDaPasta_ECarregadoPelaWeb(string tema)`: `factory.Services.GetRequiredService<ApplicationPartManager>().ApplicationParts.Select(p => p.Name)` contém `$"Secco.Intranet.Themes.{tema}"`.
- `[Theory] [MemberData(...)] TemaAtivo_RenderizaAInicialComOProprioLayout(string tema)`: com `factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", tema)).CreateClient()`, o `GET /` responde 200 e o HTML contém `$"_content/Secco.Intranet.Themes.{tema}/"`.

- [ ] **Step 2: Rodar**

Run: `dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~ContratoDoTemaTests|FullyQualifiedName~TemaInstaladoTests"`
Expected: PASS. São testes de caracterização dos dois temas oficiais; o curinga é provado no Step 4.

- [ ] **Step 3: Curinga no csproj da Web**

Troque as duas `ProjectReference` dos temas por `<ProjectReference Include="..\Secco.Intranet.Themes.*\Secco.Intranet.Themes.*.csproj" />`. O comentário passa a dizer: todo projeto `src/Secco.Intranet.Themes.<Nome>` entra sem editar este arquivo (ADR-0020); o nome é exigido pelo core (views em `Themes/<Nome>/Views`, assets em `_content/<assembly>`, favicon); o tema ativo é decidido em `Intranet:Theme:Nome`.

- [ ] **Step 4: Provar o curinga com um tema de rascunho**

Copie `src/Secco.Intranet.Themes.Horizontal` para `src/Secco.Intranet.Themes.Rascunho`, sem `node_modules`, `bin` e `obj`. Faça as renomeações da spec ("Ponto de partida escrito", item 2) e rode:

`dotnet build Secco.Intranet.slnx -warnaserror && dotnet test tests/Secco.Intranet.Tests --no-build --filter "FullyQualifiedName~ContratoDoTemaTests|FullyQualifiedName~TemaInstaladoTests"`

Expected: os casos aparecem também com `tema: "Rascunho"` e passam. O `css/theme.css` copiado serve, porque o contrato é igual.

Anote no relatório **qualquer renomeação que faltou na lista da spec**; a Task 3 usa isso. Depois apague a pasta e rode o filtro de novo: só Vertical e Horizontal.

- [ ] **Step 5: Commit**

```bash
git add src/Secco.Intranet.Web/Secco.Intranet.Web.csproj tests/Secco.Intranet.Tests/Support/TemasInstalados.cs tests/Secco.Intranet.Tests/Unit/ContratoDoTemaTests.cs tests/Secco.Intranet.Tests/Integration/TemaInstaladoTests.cs tests/Secco.Intranet.Tests/Unit/NavegacaoETemaTests.cs
git commit -m "feat(temas): tema descoberto pelo nome do projeto e contrato conferido em todo tema"
```

### Task 2: Tema inexistente impede a subida

**Files:**
- Modify: `src/Secco.Intranet.Web.Theming/ThemingServiceCollectionExtensions.cs`
- Create: `src/Secco.Intranet.Web.Theming/ValidadorDoTemaInstalado.cs`
- Test: `tests/Secco.Intranet.Tests/Integration/TemaInstaladoTests.cs` (os mesmos da Task 1, mais os novos)

**Interfaces:**
- Consumes: `TemasInstalados` (Task 1).
- Produces: `ThemeOptions` continua injetável como singleton (o favicon e o `ThemeViewLocationExpander` o usam), agora com o valor vindo de `IOptions<ThemeOptions>`.

- [ ] **Step 1: Escrever os testes que falham**

Em `TemaInstaladoTests`. O molde de "não sobe" é `AgendaConfiguracaoTests.ProvedorDesconhecido_NaoSobe`: `ThrowAsync<OptionsValidationException>` e a mensagem.

- `[Theory] [InlineData("Acme")] [InlineData("vertical")] TemaNaoInstalado_NaoSobe_EListaOsTemasEncontrados(string nome)`:
  - `factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", nome))`;
  - `CreateClient()` lança `OptionsValidationException`. Se a factory embrulhar a exceção, desembrulhe como o teste da agenda faz;
  - as mensagens contêm `$"O tema '{nome}' não está instalado."`, `"Horizontal, Vertical"` e `$"src/Secco.Intranet.Themes.{nome}"`.
- `[Theory] [InlineData("")] [InlineData("   ")] NomeVazio_UsaOTemaPadrao(string nome)`: sobe, e o `GET /` contém `_content/Secco.Intranet.Themes.Vertical/`.
- `[Fact] Migrate_ComTemaInexistente_NaoValidaOTema`: monte o host como o verbo `migrate` monta (veja `Program.cs:125-131`) e confira que resolver os serviços da migração, sem `StartAsync`, não lança com `Intranet:Theme:Nome=Acme`.

  Se não houver como montar isso no teste sem duplicar o `Program.cs`, troque por uma **nota no relatório** explicando que `ValidateOnStart` só roda no `StartAsync`, que o `migrate` não chama. Não escreva um teste que não prova nada.

Run: `dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~TemaInstaladoTests"`
Expected: `TemaNaoInstalado_*` FAIL, porque a aplicação sobe. `NomeVazio_*` FAIL, porque o HTML vem sem o tema.

- [ ] **Step 2: Implementar**

Em `AddIntranetTheming`:
- `services.AddOptions<ThemeOptions>().Configure<IConfiguration>((o, c) => c.GetSection(ThemeOptions.SectionKey).Bind(o)).PostConfigure(o => { if (string.IsNullOrWhiteSpace(o.Nome)) o.Nome = ThemeOptions.DefaultTheme; }).ValidateOnStart();`. Mantém o bind tardio que o comentário atual pede.
- `services.AddSingleton<IValidateOptions<ThemeOptions>, ValidadorDoTemaInstalado>();`
- O singleton `ThemeOptions` passa a ser `sp => sp.GetRequiredService<IOptions<ThemeOptions>>().Value`.

`internal sealed class ValidadorDoTemaInstalado(ApplicationPartManager partes) : IValidateOptions<ThemeOptions>`:
- os temas instalados são os nomes de `partes.ApplicationParts` que começam com `Secco.Intranet.Themes.`, sem o prefixo, distintos e em ordem ordinal;
- se `options.Nome` não está entre eles (ordinal), devolve `ValidateOptionsResult.Fail` com:
  ```
  O tema '{Nome}' não está instalado. Temas encontrados: {lista separada por ", "}. Crie src/Secco.Intranet.Themes.{Nome} ou corrija Intranet:Theme:Nome.
  ```
- `ApplicationPartManager` vem do `AddControllersWithViews` da Web. Se o validador for resolvido num host sem MVC, falha com mensagem clara, sem `NullReferenceException`.
- XML doc em português, como o resto do projeto.

- [ ] **Step 3: Rodar**

Run: `dotnet build Secco.Intranet.slnx -warnaserror && dotnet test tests/Secco.Intranet.Tests --no-build --filter "FullyQualifiedName~TemaInstaladoTests|FullyQualifiedName~FaviconTests|FullyQualifiedName~NavegacaoETemaTests|FullyQualifiedName~DemonstracaoTests"`
Expected: PASS, build sem warning.

- [ ] **Step 4: Commit**

```bash
git add src/Secco.Intranet.Web.Theming tests/Secco.Intranet.Tests/Integration/TemaInstaladoTests.cs
git commit -m "feat(temas): tema nao instalado impede a subida e nome vazio usa o padrao"
```

### Task 3: Documentação

**Files:**
- Modify: `docs/adr/secco-intranet-adrs.md` (ADR-0020 no fim; "Última atualização" no topo)
- Modify: `docs/temas.md`, `docs/guia-de-deploy.md` (perto de "Todo projeto sob `src/` entra na imagem"), `.claude/skills/secco-intranet-temas/SKILL.md`, `docs/roadmap.md`, `CHANGELOG.md`, `docs/specs/2026-12-04-tema-proprio-isolado-design.md` (Estado)

**Interfaces:**
- Consumes: a mensagem exata do validador (Task 2) e as renomeações que faltaram, do relatório da Task 1, Step 4.

- [ ] **Step 1: ADR-0020 "Tema descoberto pelo nome do projeto"**

No formato da ADR-0019 (Status, Data 2026-12-04, Contexto, Decisão, Alternativas descartadas, Consequências), com o conteúdo de "Por quê", "Abordagens" e "Como fica" da spec:
- a convenção de nome e o curinga;
- a falha ao subir, com o nome comparado exatamente e o vazio virando Vertical;
- os testes do contrato para todo tema;
- a pasta dedicada e o pacote NuGet como descartados.

Complementa a ADR-0003.

- [ ] **Step 2: `docs/temas.md`**

- Seção "Criando o seu tema" logo depois da introdução, com os 5 passos da spec, mais o que a Task 1 achou faltando.
- Na árvore de "Estrutura", acrescente `Notificacoes/Default.cshtml` e `PreVisualizacao/Default.cshtml` em `Components/`. A tabela do contrato já cita os dois.
- Em "Ativando", troque "O projeto do tema precisa estar referenciado por `Secco.Intranet.Web`…" pela regra do nome. Diga também que um nome não instalado impede a subida, e cite a mensagem.

- [ ] **Step 3: Guia de deploy, skill, roadmap, CHANGELOG e spec**

- **Guia de deploy:** uma frase dizendo que um tema `src/Secco.Intranet.Themes.<Nome>` entra na imagem e na Web sem editar o csproj nem o Dockerfile.
- **Skill `secco-intranet-temas`:**
  - a convenção de nome e a ADR-0020 na lista de ADRs;
  - em "Três projetos", que a Web acha os temas pelo nome.
- **Roadmap:**
  - o item "Marketplace de temas" da Fase 3 vira `[x] Tema próprio isolado`, com uma linha de resumo e link para a spec e o plano;
  - na Fase 5, `[ ] Publicar tema como pacote (marketplace), se houver demanda: hoje o pacote de contratos cairia no feed privado`.
- **CHANGELOG**, em [Não lançado]: a seção "Tema próprio sem editar o core", com o que muda para quem adota (criar a pasta, a falha na subida, o `dotnet test` conferindo o tema). Diga que `Intranet:Theme:Nome` com tema inexistente, que antes subia quebrado, agora impede a subida.
- **Spec:** "Estado: entregue em 2026-12-04."

- [ ] **Step 4: Commit**

```bash
git add docs .claude/skills/secco-intranet-temas/SKILL.md CHANGELOG.md
git commit -m "docs(temas): ADR-0020 e guia para criar o proprio tema"
```

### Task 4: Verificação final e push

- [ ] **Step 1:** `dotnet build Secco.Intranet.slnx -warnaserror` → 0 warnings, 0 errors.
- [ ] **Step 2:** `dotnet test Secco.Intranet.slnx` → 0 falhas.
- [ ] **Step 3:** testes de tela que trocam de tema, com `SECCO_UI_TESTS=1` e o filtro `FullyQualifiedName~Ui` (como em `docs/temas.md`, "Testes de tela"). Recompile antes. Expected: PASS.
- [ ] **Step 4:** `git push origin main`, depois conferir a suíte `github-actions` do commit (`build-test` e os três `assets`).
