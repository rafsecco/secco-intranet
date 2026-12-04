# Scripts de comportamento no core — plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fazer os scripts das páginas do core (editor, votação, processos, salas, recorte da foto, Tiptap e Cropper) virem da `Secco.Intranet.Web`, e não do pacote do tema Vertical, para que nenhuma view do core dependa de um tema.

**Architecture:** Os arquivos saem do `wwwroot` dos temas e entram no `wwwroot` da Web, servidos em `/js/` e `/css/` pelo `UseStaticFiles` que já existe. O build com npm do Tiptap (esbuild) e do Cropper (cópia) muda dos temas para a Web, e o resultado continua versionado. O job do CI que confere os assets compilados ganha a Web.

**Tech Stack:** .NET 10, ASP.NET Core MVC, xUnit + AwesomeAssertions, npm (esbuild 0.28.2, Tiptap 3.33.0, marked 17.0.6, cropperjs 1.6.2), GitHub Actions.

**Spec:** [docs/specs/2026-12-04-scripts-de-comportamento-no-core-design.md](../specs/2026-12-04-scripts-de-comportamento-no-core-design.md)

## Global Constraints

- Mudança de lugar, não de código: o conteúdo de `editor.js`, `votacao.js`, `processos.js`, `salas.js`, `recorte-foto.js` e dos módulos de `scripts/` não muda (só comentários com caminho antigo).
- Versões npm iguais às travadas hoje no `package-lock.json` dos temas: `@tiptap/*` 3.33.0, `marked` 17.0.6, `cropperjs` 1.6.2, `esbuild` 0.28.2.
- O resultado do build é versionado: `dotnet run` e a imagem Docker continuam sem Node.
- Destinos: `wwwroot/js/` para os scripts das páginas, `wwwroot/js/vendor/` e `wwwroot/css/vendor/` para Tiptap e Cropper. Nenhum slug reservado novo (`js` e `css` já são).
- `theme.js`, `preferencias.js`, `bootstrap.bundle.min.js`, fontes e Sass ficam nos temas.
- Build com 0 warnings; `dotnet test` completo antes do push. Commits direto na `main`, Conventional Commits em português, com `Co-Authored-By`.
- Arquivos `.cs` e `.cshtml` com tabs; `.json`, `.mjs` e `.js` com 2 espaços (o `.editorconfig` manda).

## Review Focus

- **Tema Horizontal ativo:** as páginas carregam os mesmos scripts e todos respondem 200. Coberto pelo `Theory` da Task 1.
- **Arquivo de terceiro não gerado:** um `src` para `/js/vendor/...` sem o arquivo no disco quebra a tela sem erro de build. O teste da Task 1 pede 200 de cada caminho citado nas views.
- **Teste vazio:** se a extração dos caminhos das views não achar nada, o teste passaria sem conferir nada. O teste compara com a lista exata de 8 caminhos.
- **Bundle do editor diferente do anterior:** mesma entrada e mesmas versões devem gerar o mesmo arquivo. A Task 2 compara o hash antes de apagar o antigo.
- **Publish levando `node_modules` ou `package.json` da Web:** a Task 2 tira esses itens do `Content`, como os temas fazem, e confere a pasta do publish.

---

### Task 1: Testes que prendem os scripts ao core (falhando)

**Files:**
- Create: `tests/Secco.Intranet.Tests/Integration/ScriptsDasPaginasTests.cs`

**Interfaces:**
- Produces: a lista exata de caminhos que a Task 2 tem de servir.

- [ ] **Step 1: Escrever os testes**

Classe `ScriptsDasPaginasTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>`. Ache a raiz do repositório subindo de `AppContext.BaseDirectory` até `Secco.Intranet.slnx`, como em `Unit/NavegacaoETemaTests.cs:117-124`. Leia todos os `*.cshtml` de `src/Secco.Intranet.Web/Views` (recursivo).

Três testes:

1. `ViewsDoCore_NaoCitamPacoteDeTema`: nenhum arquivo contém `_content/Secco.Intranet.Themes.`. A mensagem lista os arquivos que citam.
2. `ViewsDoCore_CitamExatamenteOsScriptsDoCore`: os caminhos extraídos com a regex `"~/((?:js|css)/[^"?]+)"`, sem repetição, são exatamente:
   ```
   js/editor.js, js/votacao.js, js/processos.js, js/salas.js, js/recorte-foto.js,
   js/vendor/editor-tiptap.js, js/vendor/cropper.min.js, css/vendor/cropper.min.css
   ```
   Use `BeEquivalentTo`. Se uma view nova citar outro script do core, a lista cresce junto.
3. `[Theory] [InlineData("Vertical")] [InlineData("Horizontal")] ScriptsDoCore_SaoServidosComQualquerTema(string tema)`: para cada caminho da lista, `factory.WithWebHostBuilder(b => b.UseSetting("Intranet:Theme:Nome", tema)).CreateClient()`, depois `GET /{caminho}` e `StatusCode` igual a `HttpStatusCode.OK`. Não precisa login: o `UseStaticFiles` vem antes da autenticação.

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~ScriptsDasPaginasTests"`
Expected: os 4 casos FAIL. O 1 lista as 8 views que citam o Vertical; o 2 não acha nenhum caminho `~/js/`; o 3 recebe 404.

Não commitar ainda: os testes entram no commit da Task 2, para a `main` não ficar vermelha.

### Task 2: Mover os scripts e o build para a Web

**Files:**
- Move (`git mv` a partir do Vertical; no Horizontal, `git rm` da cópia idêntica):
  - `src/Secco.Intranet.Themes.Vertical/wwwroot/js/{editor,votacao,processos,salas,recorte-foto}.js` → `src/Secco.Intranet.Web/wwwroot/js/`
  - `src/Secco.Intranet.Themes.Vertical/scripts/{editor-bundle,colagem,imagem-no-texto,imagens-do-rtf,imagens-novas,markdown-colado,sublinhado-markdown,tabela-markdown}.js` → `src/Secco.Intranet.Web/scripts/`
- Delete (gerados; voltam pelo build da Web): `Themes.Vertical/wwwroot/vendor/js/{editor-tiptap,cropper.min}.js`, `Themes.Vertical/wwwroot/vendor/css/cropper.min.css`, `Themes.Horizontal/wwwroot/vendor/js/editor-tiptap.js`
- Create: `src/Secco.Intranet.Web/package.json`, `src/Secco.Intranet.Web/package-lock.json` (gerado), `src/Secco.Intranet.Web/scripts/copy-assets.mjs`
- Generate: `src/Secco.Intranet.Web/wwwroot/js/vendor/{editor-tiptap,cropper.min}.js`, `src/Secco.Intranet.Web/wwwroot/css/vendor/cropper.min.css`
- Modify: `src/Secco.Intranet.Web/Secco.Intranet.Web.csproj`, `Themes.{Vertical,Horizontal}/package.json`, `Themes.{Vertical,Horizontal}/package-lock.json`, `Themes.{Vertical,Horizontal}/scripts/copy-assets.mjs`
- Modify (caminhos): `Web/Views/Diretorio/{Perfil,Editar}.cshtml`, `Web/Views/Mural/{Detalhe,Index}.cshtml`, `Web/Views/Processos/Caso.cshtml`, `Web/Views/Salas/{Index,ReservaForm}.cshtml`, `Web/Views/Setor/Avisos.cshtml`

**Interfaces:**
- Consumes: os testes da Task 1.

- [ ] **Step 1: Guardar o hash do bundle atual do editor**

Run: `sha256sum src/Secco.Intranet.Themes.Vertical/wwwroot/vendor/js/editor-tiptap.js src/Secco.Intranet.Themes.Vertical/wwwroot/vendor/js/cropper.min.js src/Secco.Intranet.Themes.Vertical/wwwroot/vendor/css/cropper.min.css`
Expected: três hashes. Anote para o Step 6.

- [ ] **Step 2: Mover os arquivos-fonte**

Faça os `git mv` e os `git rm` listados em Files. Nos comentários de `editor-bundle.js` (linhas 1-3), troque `wwwroot/vendor/js/editor-tiptap.js` por `wwwroot/js/vendor/editor-tiptap.js` e "do mural" continua.

- [ ] **Step 3: Criar o build da Web**

`package.json`:
- `"name": "secco-intranet-web"`, `"private": true`, `"license": "MIT"`, descrição "Build dos scripts das páginas do core: bundle do editor (Tiptap) e Cropper.js."
- scripts:
  - `"build": "npm run copy:assets && npm run build:js"`
  - `"copy:assets": "node scripts/copy-assets.mjs"`
  - `"build:js"`: o mesmo comando do tema, com `--outfile=wwwroot/js/vendor/editor-tiptap.js`
- devDependencies com as versões **exatas** do Global Constraints: os 7 pacotes `@tiptap/*` do `package.json` do Vertical, `marked`, `cropperjs` e `esbuild` (`^0.28.2`, como está hoje).

`scripts/copy-assets.mjs`: o mesmo molde do tema (`from`, `to` e `mkdir`), copiando só `cropperjs/dist/cropper.min.js` para `wwwroot/js/vendor/` e `cropperjs/dist/cropper.min.css` para `wwwroot/css/vendor/`. Mantém o comentário "O resultado e versionado: `dotnet run` precisa funcionar sem Node instalado."

Em `Secco.Intranet.Web.csproj`, um `ItemGroup` com o comentário "Fontes e dependências do build de JS não são conteúdo publicado." e os mesmos `Content Remove`/`None Remove` dos temas para `node_modules\**`, `package*.json` e `scripts\**`.

- [ ] **Step 4: Instalar e gerar**

Run: `npm --prefix src/Secco.Intranet.Web install --no-audit --no-fund && npm --prefix src/Secco.Intranet.Web run build`
Expected: o `package-lock.json` é criado e os três arquivos de `js/vendor` e `css/vendor` são gerados. `npm ls --prefix src/Secco.Intranet.Web esbuild` mostra 0.28.2.

- [ ] **Step 5: Enxugar o build dos temas**

Nos dois `package.json`:
- tirar o script `build:js` e fazer `"build": "npm run copy:assets && npm run build:css"`;
- tirar de devDependencies os `@tiptap/*`, `marked` e `esbuild`, e também `cropperjs` no Vertical;
- na `description`, tirar a menção ao editor, se houver.

No `copy-assets.mjs` do Vertical, tirar o bloco do Cropper (linhas 39-43) e o comentário do editor (linhas 36-37). No do Horizontal, tirar o comentário equivalente do editor, se houver.

Rodar `npm install --no-audit --no-fund` e `npm run build` em cada tema.
Expected: `git diff --stat -- src/Secco.Intranet.Themes.*/wwwroot` mostra só as remoções do Step 2; `css/theme.css` não muda.

- [ ] **Step 6: Conferir que os gerados são os mesmos de antes**

Run: `sha256sum src/Secco.Intranet.Web/wwwroot/js/vendor/editor-tiptap.js src/Secco.Intranet.Web/wwwroot/js/vendor/cropper.min.js src/Secco.Intranet.Web/wwwroot/css/vendor/cropper.min.css`
Expected: os três hashes iguais aos do Step 1. Se o do editor mudar, pare e investigue (versão resolvida diferente no lock) antes de seguir.

- [ ] **Step 7: Trocar os caminhos nas views**

Nas 8 views listadas em Files:
- `~/_content/Secco.Intranet.Themes.Vertical/js/` → `~/js/`
- `~/_content/Secco.Intranet.Themes.Vertical/vendor/js/` → `~/js/vendor/`
- `~/_content/Secco.Intranet.Themes.Vertical/vendor/css/` → `~/css/vendor/`

O `asp-append-version="true"` continua.

- [ ] **Step 8: Rodar os testes da Task 1 e os que citam os scripts**

Run: `dotnet build Secco.Intranet.slnx -warnaserror && dotnet test tests/Secco.Intranet.Tests --no-build --filter "FullyQualifiedName~ScriptsDasPaginasTests|FullyQualifiedName~DiretorioFotoTests|FullyQualifiedName~VotacaoTelasTests|FullyQualifiedName~ProcessosTelasTests|FullyQualifiedName~ReservaDeSalaTelasTests"`
Expected: build sem warning; todos PASS.

- [ ] **Step 9: Conferir o publish**

Run: `dotnet publish src/Secco.Intranet.Web -c Release -o <scratchpad>/publish --no-restore`, depois listar `wwwroot/js`, `wwwroot/js/vendor` e `wwwroot/css/vendor` e procurar `package.json` e `node_modules` na pasta.
Expected: os 8 arquivos estão lá; não há `package.json`, `package-lock.json`, `scripts/` nem `node_modules` na raiz do publish. Apague a pasta depois.

- [ ] **Step 10: Commit**

```bash
git add -A src/Secco.Intranet.Web src/Secco.Intranet.Themes.Vertical src/Secco.Intranet.Themes.Horizontal tests/Secco.Intranet.Tests/Integration/ScriptsDasPaginasTests.cs
git commit -m "refactor(temas): scripts das paginas do core saem do tema Vertical para a Web"
```

Corpo: o que mudou de lugar, que os gerados têm o mesmo hash e que os temas ficam só com a aparência. Antes do `git add`, rode `git status` e confira o branch; outra sessão pode estar no mesmo diretório.

### Task 3: CI e Dockerfile

**Files:**
- Modify: `.github/workflows/ci.yml:76-116` (job `theme-assets`)
- Modify: `src/Secco.Intranet.Web/Dockerfile:30` (comentário)

- [ ] **Step 1: Matriz com a Web**

No job:
- renomear `theme-assets` para `assets`; a `main` não tem proteção de branch, então nenhum check obrigatório depende do nome;
- trocar a chave da matriz para `projeto: [Themes.Vertical, Themes.Horizontal, Web]`;
- usar `src/Secco.Intranet.${{ matrix.projeto }}` no `working-directory` e no `cache-dependency-path`;
- nas mensagens de erro, trocar "do tema ${{ matrix.theme }}" por "de ${{ matrix.projeto }}" e "na pasta do tema" por "na pasta do projeto";
- no comentário do job, dizer que vale para os temas e para os scripts da Web.

- [ ] **Step 2: Comentário do Dockerfile**

"Os temas versionam o CSS/JS compilado em wwwroot" → "Os temas e a Web versionam o CSS/JS compilado em wwwroot".

- [ ] **Step 3: Commit**

```bash
git add .github/workflows/ci.yml src/Secco.Intranet.Web/Dockerfile
git commit -m "ci: job de assets compilados confere tambem os scripts da Web"
```

### Task 4: Documentação

**Files:**
- Modify: `docs/adr/secco-intranet-adrs.md` (ADR-0019 no fim; data de "Última atualização" no topo)
- Modify: `docs/temas.md`, `.claude/skills/secco-intranet-temas/SKILL.md`, `CHANGELOG.md`, `docs/roadmap.md:313-317`, `docs/specs/2026-12-04-scripts-de-comportamento-no-core-design.md` (Estado)

- [ ] **Step 1: ADR-0019 "Scripts das páginas do core ficam no core"**

Status Aceita, data 2026-12-04, no formato das ADRs vizinhas (Contexto, Decisão, Alternativas descartadas, Consequências):
- **Contexto:** o problema da tabela "Por quê" da spec.
- **Decisão:** o tema entrega a aparência (CSS, fontes, ícones, `theme.js`, `preferencias.js`, o `_Layout` e os parciais); o comportamento das páginas do core vem do `wwwroot` da Web, com o build de npm próprio. A frase da ADR-0003 "só carrega o que o tema declara" vale para a aparência. Os estilos do editor e da área de recorte continuam no Sass do tema.
- **Alternativas descartadas:** as 2 e 3 da spec.
- **Consequências:**
  - tema de terceiro não copia JS;
  - os scripts das páginas usam algumas classes do Bootstrap (`d-none`, `is-invalid`, `active`, `form-control`), como o HTML das views do core já faz;
  - o teste `ScriptsDasPaginasTests` prende a regra.

- [ ] **Step 2: `docs/temas.md`**

Uma subseção curta perto da que fala do `menu-arvore.js`. O tema **não** entrega os scripts das páginas (editor, votação, processos, salas, recorte da foto): eles vêm do core em `/js/`. O tema **entrega** `theme.js`, `preferencias.js` e os estilos do editor (`.sc-editor…`) e da área de recorte.

- [ ] **Step 3: Skill `secco-intranet-temas`**

- Na estrutura, `vendor/` passa a dizer "fontes e Bootstrap copiados do npm".
- Em "Build de assets", acrescentar `npm --prefix src/Secco.Intranet.Web run build` para o editor e o Cropper.
- Uma linha citando a ADR-0019 ao lado da 0003 e da 0004.

- [ ] **Step 4: CHANGELOG, roadmap e spec**

- **CHANGELOG** em [Não lançado], seção de mudança interna, se existir no arquivo: "Os scripts das páginas (editor, votação, processos, salas e recorte da foto) passam a vir da Web; os temas ficam só com a aparência (ADR-0019)."
- **Roadmap:** no item do marketplace, tirar a frase "Antes disso, tirar do core o caminho fixo do Cropper.js…" e registrar que os scripts das páginas já não dependem de tema, com link para a spec.
- **Spec:** "Estado: entregue em 2026-12-04."

- [ ] **Step 5: Commit**

```bash
git add docs .claude/skills/secco-intranet-temas/SKILL.md CHANGELOG.md
git commit -m "docs(temas): ADR-0019, guia de temas e roadmap com os scripts no core"
```

### Task 5: Verificação final e push

- [ ] **Step 1:** `dotnet build Secco.Intranet.slnx -warnaserror` → 0 warnings, 0 errors.
- [ ] **Step 2:** `dotnet test Secco.Intranet.slnx` → 0 falhas. O total de testes sobe exatamente 4 em relação ao da `main` antes da Task 1.
- [ ] **Step 3:** testes de tela do editor, da votação, dos processos e das salas, como em `docs/temas.md` ("Testes de tela"). Recompile antes.
  Run: `$env:SECCO_UI_TESTS = '1'; dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~EditorDoMuralTelaTests|FullyQualifiedName~VotacaoTelaTests|FullyQualifiedName~ProcessosTelaTests|FullyQualifiedName~SalasTelaTests"`
  Expected: PASS. Não há teste de tela da foto; abra `/diretorio/perfil` no `dotnet run` em Development, escolha uma imagem e veja a área de recorte aparecer, nos dois temas.
- [ ] **Step 4:** `git push origin main`, depois conferir que a suíte `github-actions` do commit rodou e que os três alvos do job `assets` passaram.
