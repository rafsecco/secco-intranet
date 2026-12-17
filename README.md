# Secco Intranet

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=flat-square)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core%20MVC-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?style=flat-square)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=flat-square&logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=flat-square&logo=docker&logoColor=white)

![Bootstrap](https://img.shields.io/badge/Bootstrap-5.3-7952B3?style=flat-square&logo=bootstrap&logoColor=white)
![Sass](https://img.shields.io/badge/Sass-CC6699?style=flat-square&logo=sass&logoColor=white)
![OIDC](https://img.shields.io/badge/OIDC-relying%20party-0B7285?style=flat-square)
![xUnit](https://img.shields.io/badge/xUnit-5E5E5E?style=flat-square)
![Testcontainers](https://img.shields.io/badge/Testcontainers-2496ED?style=flat-square)
![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-green?style=flat-square)

Produto de intranet corporativa, open source, do ecossistema Secco Platform. Repositório
**standalone** (não faz parte do monorepo `secco-platform`) — consome `Secco.SecureGate`,
`Secco.LogStream` e `Secco.NotificationHub` como pacotes NuGet publicados pelo monorepo,
não por referência de projeto.

Nasce conforme as ADRs da plataforma: camadas com dependências para dentro (ADR-0002),
`AddSeccoPlatform()` (ADR-0004), multi-tenancy database-per-tenant (ADR-0005), nomenclatura
de banco por convention (ADR-0017), dois providers (ADR-0018) e testes (ADR-0012). Gerado a
partir do conteúdo do template `secco-service` do secco-platform, adaptado para repositório
próprio — **sem** os projetos Api e Client do template: pela decisão de monolito (ADR-0002
deste produto), não há Api HTTP separada nem, portanto, contrato OpenAPI/client NSwag.

Decisões arquiteturais específicas deste produto (Setor = Role, monolito, sistema de temas,
armazenamento de documentos) estão documentadas em
[`docs/adr/secco-intranet-adrs.md`](docs/adr/secco-intranet-adrs.md) — consultar antes de
mudanças estruturais. O plano de fases está em [`docs/roadmap.md`](docs/roadmap.md), e o guia
para escrever um tema em [`docs/temas.md`](docs/temas.md). Como os arquivos enviados são cifrados
e quem consegue lê-los, para quem avalia a segurança de uma instalação, está em
[`docs/seguranca.md`](docs/seguranca.md). Os diagramas da arquitetura no modelo C4, do contexto ao
código, estão em [`docs/arquitetura-c4.html`](docs/arquitetura-c4.html) (abrir no navegador).

O que este produto espera da plataforma e ainda não existe — com o link da issue onde cada
lacuna é discutida — está em [`docs/plataforma.md`](docs/plataforma.md). Capacidade transversal
(logging, auditoria, provisionamento de banco) é pedida ao monorepo, nunca reimplementada aqui:
ver ADR-0006 e ADR-0007.

## Tecnologias

| Camada              | O que é usado                                                  | Por quê                                                                |
| ------------------- | -------------------------------------------------------------- | ---------------------------------------------------------------------- |
| Aplicação           | .NET 10, C#, ASP.NET Core MVC                                  | Monolito servindo HTML, sem Api HTTP separada (ADR-0002)               |
| Dados               | EF Core 10, SQL Server (padrão) e PostgreSQL                   | Dois providers com migrations em assemblies próprios (ADR-0018)        |
| Multi-tenancy       | `Secco.SDK.AspNetCore`                                         | Um banco por tenant, resolvido por requisição (ADR-0005 da plataforma) |
| Identidade          | OpenID Connect contra o `Secco.SecureGate`                     | Relying party com cookie de sessão; setor é Role (ADR-0001)            |
| Notificação         | `Secco.NotificationHub.Client`                                 | Sino, e-mail e canal corporativo; fila, retry e entrega são do Hub (ADR-0006) |
| Auditoria           | `Secco.LogStream.Client`                                       | Trilha de ação de usuário; a trilha vive no LogStream (ADR-0006)      |
| Interface           | Razor Class Library por tema, Bootstrap 5.3 compilado por Sass | Tema é pacote independente; o core não impõe framework CSS (ADR-0003)  |
| Tipografia e ícones | Instrument Sans, Inter, JetBrains Mono, Bootstrap Icons        | Auto-hospedados: nenhum CDN de terceiro observa quem acessa a intranet |
| Criptografia        | AES-256-GCM em envelope, `System.Security.Cryptography`        | Documento cifrado em repouso, sem dependência externa (ADR-0005)       |
| Testes              | xUnit, AwesomeAssertions, Testcontainers, `Secco.SDK.Testing`  | Integração contra SQL Server real, sobre o host de verdade (ADR-0012)  |
| Ambiente            | Docker Compose, Node apenas para compilar os assets do tema    | O CSS compilado é versionado: `dotnet run` funciona sem Node           |

## Pré-requisitos

- **.NET SDK 10.0** — confira com `dotnet --version`.
- **Docker, com Compose 2.24 ou mais novo** — o SQL Server e a aplicação de desenvolvimento sobem
  via `docker compose`, e os testes de integração criam o próprio container através do Testcontainers.
- **Autenticação no feed de pacotes** (abaixo) — sem ela o `dotnet restore` não passa.
- **Arquivo `.env`** (abaixo) — sem ele o `docker compose up` falha, de propósito.

### Variáveis de ambiente (`.env`)

Nenhum segredo é versionado. As credenciais de desenvolvimento — senha do `sa`, senha do
login de aplicação e a connection string do tenant de DEV — ficam num `.env` na raiz,
ignorado pelo git. O inventário das variáveis está em [`.env.example`](.env.example), o
único versionado:

```bash
cp .env.example .env
# abra o .env e troque MSSQL_SA_PASSWORD e MSSQL_APP_PASSWORD — e repita a segunda
# dentro da connection string do tenant. Para construir a imagem, preencha também NUGET_PAT
# (PAT com read:packages)
```

`sa` existe só para o container subir e para o serviço `sqlserver-init` provisionar o
banco do tenant (`docker/init/provision-tenant-db.sql`) — a aplicação nunca usa `sa`
(ADR-0007). A connection string do tenant usa o login de aplicação que esse serviço cria,
com `db_owner` só naquele banco, nada no servidor.

Quem lê esse arquivo:

- **`docker compose`** lê o `.env` da raiz sozinho, para interpolar o
  `docker-compose.yml`. Sem `MSSQL_SA_PASSWORD`/`MSSQL_APP_PASSWORD` definidas o `up` falha
  com mensagem explícita, em vez de subir um banco com senha que está no repositório. O serviço
  `intranet-web` recebe o arquivo como ambiente, menos as duas senhas e o `NUGET_PAT`.
- **VS Code (F5)** lê via `"envFile"` no `.vscode/launch.json`. É assim que a variável
  `Secco__Tenancy__Tenants__<id>__ConnectionString` chega na configuração da aplicação —
  o provider de variáveis de ambiente do ASP.NET Core troca `__` por `:`.

- **Terminal:** use o script de DEV, que lê o `.env`, tira as aspas dos valores, sobe o SQL
  (`docker compose up -d sqlserver-init`) e roda a aplicação. `-Tema` e `--tema` aceitam qualquer
  tema registrado:

  ```powershell
  ./scripts/dev.ps1                      # Windows (PowerShell)
  ./scripts/dev.ps1 -Tema Horizontal -SemDocker
  ```

  ```bash
  ./scripts/dev.sh                       # Linux/macOS
  ./scripts/dev.sh --tema Horizontal --sem-docker
  ```

  `dotnet run` direto não enxerga o `.env`, e `set -a; . ./.env` **não** serve para a linha
  da connection string: o nome carrega os hífens do GUID do tenant, que não formam nome de
  variável válido no shell — é exatamente o que o script contorna.

### Autenticar no feed de pacotes

Os pacotes `Secco.*` são **públicos**, mas o registry NuGet do GitHub Packages **não serve
leitura anônima** — é limitação dele, não uma restrição deste projeto. Sem token, o
`dotnet restore` falha com `401 Unauthorized` e nenhum `Secco.*` resolve. Qualquer conta
GitHub serve: **não** é preciso ter acesso ao repositório `rafsecco/secco-platform`.

Basta um Personal Access Token com o escopo `read:packages`:

```bash
gh auth login --scopes read:packages   # ou, se já estiver logado: gh auth refresh -s read:packages

dotnet nuget add source "https://nuget.pkg.github.com/rafsecco/index.json" \
  --name secco --username SEU_USUARIO_GITHUB --password "$(gh auth token)"
```

A credencial vai para o `NuGet.Config` de **usuário** (`%APPDATA%\NuGet\NuGet.Config` no
Windows, `~/.nuget/NuGet/NuGet.Config` no Linux/macOS), que é o padrão do comando acima —
nunca para o `nuget.config` deste repositório, que é versionado e vazaria o token num
commit. Funciona porque o NuGet casa `packageSourceCredentials` pelo **nome** da fonte ao
mesclar os configs da hierarquia, então o `<clear />` do `nuget.config` do repo limpa só as
fontes herdadas, não as credenciais.

No Linux/macOS acrescente `--store-password-in-clear-text`: a criptografia do NuGet só
existe no Windows. Em CI, o `GITHUB_TOKEN` do próprio workflow já basta.

### Ambiente no VS Code

O repositório versiona `.vscode/` (settings, tasks, launch e extensões recomendadas) para
que o ambiente funcione igual em qualquer máquina, sem depender de um perfil pessoal do VS
Code. Ao abrir a pasta, aceite a notificação de extensões recomendadas
(`.vscode/extensions.json`) — inclui C# Dev Kit, editorconfig, mssql, pgsql, spell checker
(inglês + português) e afins.

`F5` roda o perfil **"Web: https (Development)"**, que lê porta e
`ASPNETCORE_ENVIRONMENT` do `launchSettings.json` (fonte única, para o F5 e o `dotnet run`
baterem) e carrega o `.env` da raiz via `"envFile"` — é de lá que vem a connection string
do tenant. Antes da primeira vez: `cp .env.example .env`, `dotnet dev-certs https --trust`
(uma vez só) e `docker compose up -d sqlserver-init` (o `Program.cs` aplica migrations e faz seed dos
tenants em `Development` no start). `Ctrl+Shift+B` roda a task `build`, que builda a solução inteira; a
view **Testing** do C# Dev Kit descobre os testes automaticamente (sem precisar de task
separada). Para gerar migration, use a task `ef: nova migration (ambos os engines)` — ela
encadeia os dois providers em sequência, porque a ADR-0018 exige o par.

Quatro extensões estão em `unwantedRecommendations` de propósito:
`formulahendry.dotnet-test-explorer` duplica o Test Explorer do C# Dev Kit (dois
descobridores sobre os mesmos testes); `jmrog.vscode-nuget-package-manager` e
`aliasadidev.nugetpackagemanagergui` escrevem `Version=` direto no `.csproj`, o que quebra o
Central Package Management do `Directory.Packages.props`; `adrianwilczynski.namespace` é
redundante com o C# Dev Kit, que já gera namespace file-scoped conforme o `.editorconfig`.

### Rodar

Há duas formas de rodar. Tudo em container, com a aplicação em `http://localhost:8080`:

```bash
cp .env.example .env   # uma vez por máquina — ver acima
docker compose up -d
```

Só o SQL em container (porta 1433), com a aplicação no F5 ou no `dotnet run`:

```bash
docker compose up -d sqlserver-init
dotnet restore
dotnet build
dotnet test            # os testes de integração sobem container próprio (Testcontainers)
```

As duas usam as mesmas pastas em `.dados/`, na raiz e fora do versionamento: documentos, chaves do
DataProtection e arquivos do SQL Server. Sobrevivem a `docker compose down` e a `dotnet clean`.

#### Usar uma instância de SQL existente

Tire o comentário de `COMPOSE_FILE` e `COMPOSE_PATH_SEPARATOR` no `.env` e aponte a connection string
para a sua instância: o Compose deixa de subir o SQL, e `dev.ps1` e `dev.sh` pulam o Docker sozinhos.
De um container Linux, autenticação integrada do Windows/AD não funciona sem Kerberos: use login SQL
ou siga com `dotnet run`. As demais observações estão no [`.env.example`](.env.example).

#### Trocar de máquina

```bash
docker compose down          # o SQL precisa estar parado
# copie .dados/ e .env para a raiz do repositório clonado na outra máquina
docker compose up -d
```

Copie os dois juntos: o SQL Server só aceita a senha do `sa` com que `.dados/sql` foi criada, e com
outra o serviço fica `unhealthy`. Em Linux, as pastas têm donos diferentes do seu usuário: copie com
`sudo cp -a`.

Os testes da gestão de acesso usam um SecureGate de mentira. Para conferir o adaptador e as
telas contra o **SecureGate real**, há um roteiro de fumaça (11 testes opt-in, pulados por padrão,
mais um passo a passo manual): [`docs/roteiro-fumaca-securegate.md`](docs/roteiro-fumaca-securegate.md).

## Arquitetura

- **Monolito**: `Secco.Intranet.Web` (MVC) consome a Application layer diretamente —
  sem camada Api HTTP própria por enquanto. Controllers ficam finos (só orquestram o
  Mediator/handlers) e Views recebem DTO, nunca entidade — mantém aberta a porta para
  extrair uma Api de verdade no futuro (ex: se um front em Angular/React/Blazor WASM
  fizer sentido) sem reescrever regra de negócio.
- **Setor = Role tenant-scoped no SecureGate**: cada setor cria as Roles `{slug}-admin`
  e `{slug}-user`; usuário com acesso a múltiplos setores recebe múltiplas Roles.
- **Temas via Razor Class Library**: cada tema (`Secco.Intranet.Themes.*`) é um pacote
  independente; o core não impõe framework CSS — o tema padrão usa Bootstrap.

## Autenticação (SecureGate)

A Intranet é uma relying party OIDC do `Secco.SecureGate` (ADR-0023 da plataforma): cookie
de sessão + authorization code/PKCE, sem custódia de access token (a Intranet não chama
nenhuma API on-behalf-of do usuário hoje). Composição lazy por configuração
(`Secco.Intranet.Web.Authentication.IntranetAuthenticationExtensions`):

- **Chaves**: `Secco:SecureGate:Authority` e o client do login em `Intranet:Login`
  (`ClientId`, `ClientSecret`). Esse client é `AuthorizationCode` e é **separado** do client de
  máquina de `Secco:SecureGate` (`ClientId`/`ClientSecret`), porque o SecureGate dá um único
  grant a cada client de plataforma (ADR-0037 da plataforma). Como declarar os dois no
  SecureGate está no [guia de deploy](docs/guia-de-deploy.md).
- **Redirect URI**: `/signin-oidc` (padrão do middleware OpenIdConnect).
- **Scopes** do login interativo: `openid profile roles` — sem `securegate:admin` nem
  `securegate:tenant-manage` (esse é do provisionamento automático de Roles via client
  credentials, ver abaixo) e sem `offline_access`/custódia de token.
- **Modo aberto**: sem `Secco:SecureGate:Authority` configurada, nenhum middleware de
  autenticação/autorização é registrado — modo válido apenas em `Development` (sem SecureGate
  disponível). Em qualquer outro ambiente a aplicação recusa subir sem a seção (ADR-0020). Os
  testes de integração desligam a guarda no próprio código de teste; o produto não tem exceção
  por nome de ambiente.

Separadamente, o cadastro de um setor (ADR-0001) provisiona automaticamente as Roles
`{slug}-admin`/`{slug}-user` no tenant atual via `Secco.SecureGate.Client`, autenticado por
client credentials com o scope `securegate:tenant-manage` (via
`AddSecureGateTenantManagementClient()`, ADR-0052 da plataforma), usando o client de **produto** da
subseção `Secco:SecureGate:TenantManagement` (`ClientId`/`ClientSecret`), criado pelo operador da
instalação no tenant da Intranet e que alcança só este tenant — não confundir com o client de
máquina de `Secco:SecureGate` (que já não tem `securegate:admin`) nem com o client e os scopes do
login interativo acima. Sem a seção `Secco:SecureGate` ou sem o `TenantManagement:ClientId`
configurados, esse provisionamento cai num adapter no-op
(`NullSetorAccessProvisioner`), o mesmo modo aberto de DEV/Testing.

### Login federado via Microsoft Entra ID

O protocolo de federação roda inteiro no `Secco.SecureGate` (ADR-0026 da plataforma) e a Intranet
é só relying party. **Ligar a federação de um tenant não é feito por esta aplicação**: desde a
ADR-0052 da plataforma, isso é do operador da instalação, pelo AdminPortal. A tela `/acesso` só
informa isso. O que existe em volta é operacional, fora deste repositório: alguém precisa criar
**uma** app registration multi-tenant no Entra ID e configurar `SecureGate:EntraId`
(`ClientId`, `ClientSecret`, `Authority`) no host do SecureGate. O usuário continua precisando
existir na Intranet antes do primeiro login federado (ADR-0026: o Entra só prova identidade,
nunca concede acesso).

### Primeiro `intranet-admin`

A Área administrativa (`/Acesso`, `/Setores`) só abre para quem tem a Role `intranet-admin` —
e por isso alguém precisa recebê-la **fora** da Intranet, na primeira vez: crie a Role
`intranet-admin` no tenant da Intranet e atribua-a ao primeiro usuário pelo AdminPortal ou
pela API do SecureGate. Dali em diante, esse usuário gerencia os demais pelo `/Acesso` (a
tela também oferece criar a Role `intranet-admin` e a `inventario-admin` quando faltam).

A Intranet não deixa o tenant ficar sem `intranet-admin` ativo: retirar o perfil ou desativar
a conta do último é recusado, e ninguém retira o próprio perfil nem se desativa.

O Diretório organizacional (`/diretorio`) usa duas Roles do produto: `diretorio-admin` (edita
cargo, setor e gestor de todos, importa CSV) e `diretorio-user` (vê o diretório e edita o próprio
contato). O `intranet-admin` tem o mesmo acesso do `diretorio-admin`. As duas Roles são oferecidas
na tela de acesso, na seção "Perfis do produto", e já nascem com a permissão certa
(`diretorio:read`/`diretorio:manage`). Quem não tem nenhum dos três perfis recebe 403 em toda rota
do Diretório.

### Modelo de permissões

Desde a spec de 2026-09-27, autorização não é mais só nome de Role: cada Role carrega permissões no
formato `recurso:acao` (ADR-0021 da plataforma), editáveis na tela de detalhe do perfil
(`/acesso/perfil/{nome}`) — inclusive perfis de setor e do Diretório, sem trava. Isso resolve o que
antes exigia atribuir `diretorio-user` (ou um `{slug}-user` por setor) usuário a usuário: o
`intranet-admin` marca as permissões que valem para todos no perfil implícito `tenant-member`, que
a tela de Acesso mostra como "Todos os membros" (ADR-0056 da plataforma, `Secco.SecureGate.Client`
0.24.0, [secco-platform#51](https://github.com/rafsecco/secco-platform/issues/51)). Todo membro
ativo já o tem, inclusive quem entra depois; ninguém o cria, atribui, retira nem exclui, mas as
permissões dele são editáveis. Marcar nele `diretorio:read` e a permissão global `setores:read`
(lê **todo** setor, inclusive um criado depois) dá a todos o acesso de leitura — um perfil em vez
de vários por pessoa.

**Reconciliar permissões** (na tela de Perfis) garante `setor-{slug}:read` nas duas Roles de todo
setor e, se existirem, `diretorio:read`/`diretorio:manage` em `diretorio-user`/`diretorio-admin`,
sem apagar nenhuma permissão extra já atribuída à mão. Use quando um setor parecer sem acesso.

## Pós-geração (checklist)

1. [feito] **Gerar as migrations iniciais** (uma por engine, ADR-0018) — `Initial` existe
   nos dois projetos de migration:
    ```bash
    dotnet ef migrations add Initial --project src/Secco.Intranet.Migrations.SqlServer --output-dir Migrations
    dotnet ef migrations add Initial --project src/Secco.Intranet.Migrations.Postgres --output-dir Migrations
    ```
2. [feito] **Montar a solution** — `Secco.Intranet.slnx`, no formato XML novo em vez do
   `.sln` clássico.
3. [feito] **Apontar o `nuget.config`** para o feed onde `Secco.SecureGate.Client`,
   `Secco.LogStream.Client`, `Secco.NotificationHub.Client` e `Secco.SharedKernel` são
   publicados pelo secco-platform — fonte `secco`, com `packageSourceMapping` prendendo o
   padrão `Secco.*` só a ela. Consumir exige token: ver [Pré-requisitos](#pré-requisitos).
4. [feito] **CI**: workflow próprio deste repositório (não compartilha o `ci.yml` do monorepo),
   em `.github/workflows/ci.yml` — build e testes a cada push e pull request, e um job que
   reprova se os assets compilados dos temas divergirem do SCSS.
5. [feito] **Projeto `Secco.Intranet.Web`** (MVC) — não vem do template original, é
   específico deste produto (ADR-0002). Os testes de integração (`tests/.../Integration`)
   foram reativados sobre o host real via `WebApplicationFactory<Program>`.

## O recurso Setor

Primeiro recurso real do domínio, substituindo o Sample de exemplo do template — é a base
organizacional da Intranet (documentos, processos e outros recursos futuros são habilitados
por setor).

- Entidade `BaseEntity` (Guid v7) com guarda de invariante e colunas por convention
  (`tb_setores`, `ds_nome`, `ds_slug`, `fl_fixo`, `fl_ativo`...).
- Handler com `Result<T>` (ADR-0004) e limites de entrada (ADR-0020) via options com bind lazy.
- Paginação com `PagedResult<T>`; slug único por tenant, validado antes de persistir.
- Testes unitários (fake da porta) e de integração com SQL Server real (Testcontainers)
  sobre o host `Secco.Intranet.Web` (ADR-0002).

### Próximos recursos do domínio (ainda não implementados)

- Motor de processos (Fase 3): `ProcessoDefinicao` → `Etapa[]` → `ProcessoInstancia`.

Os avisos de vencimento (certificados, licenças, contratos), com marcos escalonados, já existem
como o item de menu `Vencimentos` de cada setor — ver a
[spec](docs/specs/2026-10-24-aviso-de-vencimento-design.md) e a seção `Intranet:Vencimentos` do
[guia de deploy](docs/guia-de-deploy.md).

O catálogo de módulos por setor e o menu extensível já existem como a árvore `ItemMenu`, e a
central de notificação in-app consome o `Secco.NotificationHub` direto, sem cópia local. Ver o
[roadmap](docs/roadmap.md).

## Contribuindo

O roteiro está em [`CONTRIBUTING.md`](CONTRIBUTING.md): o que não se negocia, como uma
capacidade de plataforma é pedida em vez de reimplementada, e o que rodar antes de dizer que
terminou.

Vulnerabilidade **não** vai em issue pública — o canal privado e o escopo do que interessa
estão em [`SECURITY.md`](SECURITY.md).

## Licença

[MIT](LICENSE). Copyright (c) 2026 Rafael Secco.
