# Secco.Intranet — Architecture Decision Records (ADR)

> Fonte da verdade arquitetural do produto secco-intranet.
> Nenhum código deve contradizer uma ADR com status **Aceita**.
> Para mudar uma decisão, cria-se uma nova ADR que **substitui** a anterior — ADRs nunca são editadas retroativamente nem apagadas.
> Decisões da plataforma (multi-tenancy, `Result<T>`, nomenclatura de banco...) estão em `secco-platform/docs/adr/secco-platform-adrs.md` — este documento cobre apenas decisões específicas deste produto.

**Última atualização:** 2026-12-04 (ADR-0020 adicionada)

---

## Como usar este documento

1. Toda decisão arquitetural relevante (difícil de reverter, ou que afete a extensibilidade do projeto por terceiros) vira uma ADR.
2. Status possíveis: `Proposta` → `Aceita` → `Substituída por ADR-YYYY` ou `Rejeitada`.
3. Ao iniciar qualquer trabalho neste repositório, consultar as ADRs aplicáveis antes de codificar.
4. ADRs curtas são melhores que ADRs completas. Contexto, decisão, consequências. Nada mais.

### Template

```markdown
## ADR-XXXX: Título da decisão

**Status:** Proposta | Aceita | Substituída por ADR-YYYY | Rejeitada
**Data:** AAAA-MM-DD

### Contexto
Qual problema estamos resolvendo e quais forças estão em jogo.

### Decisão
O que foi decidido, em voz ativa: "Usaremos X porque Y."

### Consequências
O que fica mais fácil, o que fica mais difícil, o que passa a ser proibido.
```

---

## ADR-0001: Setor = Role tenant-scoped do Secco.SecureGate

**Status:** Aceita
**Data:** 2026-07-19

### Contexto
A Intranet organiza documentos, processos e outros recursos por Setor/Departamento
(ex: Financeiro, RH, Infraestrutura). Era preciso decidir como representar "usuário
pertence a este setor, com este nível de acesso (admin/user)". O Secco.SecureGate já
resolve autorização multi-tenant através do conceito de Role (`(tenant, role) →
permissões`, com claims no padrão `recurso:ação`, conforme ADR-0021 da plataforma) —
criar um conceito paralelo de "perfil de setor" duplicaria essa infraestrutura.

### Decisão
Cada Setor cadastrado cria automaticamente duas Roles tenant-scoped no SecureGate:
`{slug}-admin` e `{slug}-user`. Vincular um usuário a um setor é vincular ele a uma
dessas Roles via `UserRole` — não existe tabela própria `Usuario↔Setor` na Intranet.
Um usuário com acesso a múltiplos setores recebe múltiplas Roles. A geração das claims
(`intranet:{slug}:{recurso}:{ação}`) para os dois perfis padrão **não é automatizada**
— fica a critério de quem adota o sistema; só será automatizada se um caso de uso
concreto justificar o esforço.

### Consequências
- Nenhuma tabela nova de autorização na Intranet — reaproveita 100% o que o SecureGate
  já resolve (login, claims, resolução de permissão).
- Um "Gerente" que precise acessar vários setores simplesmente acumula Roles, sem
  necessidade de um conceito de "perfil transversal" separado.
- A flag `Fixo` existe na entidade `Setor` para o adotante marcar um setor que não pode
  ser desativado nem excluído pela tela de administração. É genérica — não amarra
  nenhum recurso a um setor específico (revisto em 2026-09-12: o recurso de Inventário,
  cogitado como "dono nato" da Infraestrutura na primeira redação desta ADR, **não**
  pertence a setor nenhum; ver Consequências revisadas abaixo).
- Fica proibido criar qualquer relação direta de autorização fora do modelo de Role do
  SecureGate (ex: uma flag `IsAdminDoSetor` numa tabela de usuário local) — isso
  fragmentaria a fonte de verdade de autorização.
- Nem todo recurso pertence a um setor. O Inventário é o primeiro caso: sua Role
  tenant-scoped não segue o padrão `{slug}-admin`/`{slug}-user` (não há slug de setor
  para derivar) — é uma Role própria (ex.: `inventario-admin`), atribuível a qualquer
  usuário do tenant, tipicamente alguém de Infraestrutura, mas sem essa exigência. O
  desenho exato (nome da Role, claims) fica para a spec do Inventário.
- **Revisto em 2026-09-27:** o formato de claim ilustrado acima (`intranet:{slug}:{recurso}:{ação}`)
  não é válido no formato real da plataforma (`SeccoPermissions`, ADR-0021 da plataforma: um único
  `:`, kebab-case, um token de recurso e um de ação). A geração deixou de ser manual: criar ou editar
  um setor agora garante `setor-{slug}:read` nas duas Roles e `setor-{slug}:write` na `-admin`, por
  mesclagem (nunca apaga uma permissão extra). Modelo completo em
  [docs/specs/2026-09-27-modelo-de-permissoes-design.md](../specs/2026-09-27-modelo-de-permissoes-design.md).

---

## ADR-0002: Monolito — Secco.Intranet.Web consome a Application layer diretamente

**Status:** Aceita
**Data:** 2026-07-19

### Contexto
Era preciso decidir se o front-end (MVC) chamaria a Application layer em processo, ou
via uma Api HTTP separada (`Secco.Intranet.Api`). Um cenário futuro plausível é migrar
parte ou todo o front para Angular, React ou Blazor WebAssembly, o que favoreceria uma
Api separada desde já — mas a preferência declarada é por um monolito simples de
manter, com uma equipe pequena.

### Decisão
`Secco.Intranet.Web` (MVC) consome a Application layer diretamente (via Mediator/
handlers), sem uma Api HTTP separada por enquanto. Para manter a porta de saída aberta
para uma futura extração, três regras são obrigatórias: (1) Controllers nunca acessam
`DbContext`/repositório diretamente — sempre via handler; (2) Views recebem
ViewModel/DTO, nunca entidade de domínio; (3) nenhuma regra de negócio mora em
Controller ou View.

### Consequências
- Menos complexidade operacional agora (um artefato, sem HTTP interno, sem contrato de
  API pra versionar).
- Seguindo as três regras acima, extrair uma Api de verdade no futuro (para Angular/
  React/Blazor WASM) é um trabalho mecânico de expor os mesmos handlers atrás de
  endpoints — não uma reescrita de regra de negócio.
- Fica proibido qualquer atalho onde a View ou o Controller acessem o EF Core
  diretamente "só dessa vez" — isso quebra a premissa que barateia a extração futura.

---

## ADR-0003: Sistema de temas via Razor Class Library (RCL)

**Status:** Aceita
**Data:** 2026-07-19

### Contexto
O projeto é open source e precisa permitir customização visual profunda por quem
adotar (o autor se descreve como iniciante em design, mas com base de Bootstrap). O
mecanismo precisa: (a) não prender o projeto a um único framework CSS, para não
excluir contribuidores que prefiram outra stack; (b) permitir múltiplos temas de saída
mantidos pelo próprio projeto; (c) suportar modo claro/escuro.

### Decisão
Cada tema é um pacote Razor Class Library (RCL) independente, com sua própria pasta
`wwwroot` (CSS/JS) e `Views`. O core (`Secco.Intranet.Web`) resolve o tema ativo via
`IViewLocationExpander` e não impõe framework CSS — só carrega o que o tema declara. O
projeto disponibiliza dois temas de saída, ambos em Bootstrap customizado via
variáveis Sass: `Secco.Intranet.Themes.Vertical` (menu lateral, padrão) e
`Secco.Intranet.Themes.Horizontal` (menu no topo). Todo tema publicado — inclusive de
terceiros — deve suportar `data-bs-theme="light"` e `data-bs-theme="dark"`.

### Consequências
- Contribuidores externos podem publicar temas em qualquer stack CSS sem tocar no
  core.
- Trocar de tema é configuração, não deploy de código novo do core.
- Cada tema novo tem um custo fixo: declarar as duas variantes de cor (claro/escuro)
  não é automático — cores saturadas geralmente precisam de ajuste manual de tom entre
  as variantes para manter contraste legível.
- Fica proibido um tema "esquecer" o modo escuro — é parte do contrato mínimo de
  qualquer tema aceito no projeto.

---

## ADR-0004: Contrato de tema em projeto próprio (`Secco.Intranet.Web.Theming`)

**Status:** Aceita
**Data:** 2026-08-31

### Contexto
A ADR-0003 decidiu que cada tema é uma RCL independente, resolvida por
`IViewLocationExpander`. Ao implementar o primeiro tema apareceu um ciclo: o core precisa
referenciar a RCL do tema (para publicar os assets), e o tema precisa dos tipos que os
parciais recebem como `@model`. Se esses tipos morarem em `Secco.Intranet.Web`, tema e core
passam a se referenciar mutuamente. As alternativas eram `@model dynamic` nos parciais —
que joga fora a checagem em tempo de compilação exatamente na fronteira que terceiros vão
implementar — ou duplicar os modelos em cada tema.

### Decisão
Os contratos ficam em um projeto próprio, `Secco.Intranet.Web.Theming`, que não referencia
nada do produto: `ThemeOptions`, `ThemeViewLocationExpander`, `SetorHue` e os modelos dos
parciais. Core e temas referenciam esse projeto; o core referencia também as RCLs dos temas
que quer publicar. Todo tema entrega, sob `Themes/{Nome}/Views/Shared/`: `_Layout`,
`_PageHeader`, `_Card`, `_Badge`, `_EmptyState`, `_Pagination` e o markup dos view components
`Navigation` e `UserMenu` — cuja lógica permanece no core.

A regra que sustenta o contrato: **o core decide o que a página mostra, o tema decide como
ela parece.** Views de página do core não escrevem markup de sidebar, card ou badge à mão;
elas compõem os parciais do contrato.

### Consequências
- Publicar um tema de terceiro exige referenciar um projeto pequeno e estável, não a Web
  inteira — é o que torna a promessa da ADR-0003 praticável.
- Trocar a aparência de todo o produto não exige tocar em nenhuma view de página.
- Fica proibido a uma view de página do core emitir markup estrutural próprio: quem faz isso
  cria uma página que um tema novo não consegue reestilizar, e o contrato deixa de valer.
- Cada parcial novo do contrato é uma quebra para temas existentes; acrescentar um exige
  atualizar os temas de saída junto.

---

## ADR-0005: Documentos — armazenamento atrás de porta, cifrados em envelope

**Status:** Aceita
**Data:** 2026-08-31

### Contexto
O repositório de documentos por setor precisa decidir três coisas: onde os bytes ficam,
como são protegidos em repouso, e quem pode lê-los. A intranet é auto-hospedada por quem
adota, às vezes on-premise sem serviço de object storage, e a visibilidade de um documento é
por documento (só o setor, ou a empresa toda) — não por pasta.

### Decisão
**Armazenamento** atrás da porta `IArquivoStore`, com uma implementação em sistema de
arquivos. O caminho é montado dentro da implementação a partir do tenant corrente
(`{raiz}/{tenantId}/{ab}/{guid}`), nunca pelo chamador, e o nome é opaco — sem slug de setor,
que pode ser renomeado. Backends em nuvem (S3, Blob, GCS) implementam a mesma porta.

**Cifragem em envelope**: cada arquivo recebe uma chave própria; o conteúdo é cifrado com
ela em blocos de 64 KiB de AES-256-GCM, cada bloco com nonce e tag próprios e o índice mais a
marca de último bloco como dado associado. A chave do arquivo é embrulhada por uma chave
mestra e guardada na coluna `ds_chave_embrulhada`, no formato versionado `secco-enc:v1:` já
adotado pela plataforma (ADR-0025). A origem da chave mestra fica atrás de
`ChaveMestraOptions`: configuração agora, KMS depois.

**Autorização**: `{slug}-admin` publica e define a visibilidade, inclusive marcar como
empresa toda; `{slug}-user` lê o que é do setor. Arquivos **nunca** são servidos como
conteúdo estático nem têm endereço adivinhável — toda leitura passa por
`GET /documentos/{id}/download`, que avalia a visibilidade e faz streaming decifrado.

**Atualização (2026-11-25):** a cifragem passou a ser a do `Secco.SDK.EntityFrameworkCore`
(`ISeccoFileCipher`, ADR-0061 da plataforma), formato `SECCOENC` v1, construção STREAM; o
`EnvelopeCipher` próprio saiu.

### Consequências
- Como a cifragem acontece na aplicação, um backend em nuvem enxerga apenas texto cifrado:
  trocar de armazenamento deixa de ser uma decisão de confiança.
- Trocar a chave mestra só precisa reembrulhar a coluna da chave embrulhada — nenhum arquivo é
  reescrito. O `migrate` faz esse reembrulho em todos os tenants (2026-11-25). É também o que torna KMS viável: o que trafega são 32 bytes, não o documento.
- Blocos de 64 KiB, e não um bloco único, porque GCM só autentica no fim da mensagem: um
  bloco único obrigaria a carregar o arquivo inteiro em memória antes de confiar em qualquer
  byte.
- Documento inexistente e documento fora do alcance devolvem o **mesmo** erro: distinguir os
  dois revelaria a existência do documento a quem não pode vê-lo.
- Fica proibido expor a raiz do armazenamento por `UseStaticFiles` ou por qualquer rota que
  aceite caminho — a regra de visibilidade precisa ser avaliada a cada leitura.
- O `Content-Type` informado pelo cliente nunca é persistido: vale a extensão cruzada com a
  assinatura dos primeiros bytes.

---

## ADR-0006: Observabilidade e auditoria são consumidas da plataforma, nunca construídas aqui

**Status:** Aceita
**Data:** 2026-09-02

### Contexto
A expectativa era que a Intranet já viesse com o LogStream configurado para duas coisas:
registrar erros de uso e auditar o que o usuário fez na sessão. Nenhuma das duas acontece, e a
investigação mostrou que os motivos são diferentes. Para **erro**, o produto LogStream está
pronto e o `Secco.LogStream.Client` está publicado, mas o `AddLogStream()` — o provider de
`ILogger` que a ADR-0008 da plataforma promete, com fila local, batch e retry — **não existe**:
não há pasta `Logging/` no `Secco.SDK.AspNetCore` e o nome só aparece em ADR e comentários. Para
**auditoria**, o problema é de modelo: `LogEntry` tem `Level`, `Message`, `StackTrace`,
`CorrelationId` e `CreatedAt`, e **não tem ator** — mesmo com o LogStream integrado, "quem fez o
quê" só caberia dentro do texto da mensagem. `Secco.Audit` não existe como código.

A tentação em ambos os casos é resolver localmente: um `ILoggerProvider` caseiro sobre o client,
e uma tabela `tb_auditoria` no banco do tenant. As duas foram avaliadas e recusadas.

### Decisão
Observabilidade e auditoria são **capacidades da plataforma**. Este produto consome, não
constrói:

- **Log de aplicação** sai por `ILogger<T>` e chega ao LogStream pelo `AddLogStream()` do SDK,
  quando ele existir ([issue #1](https://github.com/rafsecco/secco-platform/issues/1)). Até lá o
  `ILogger` local continua funcionando e nada é enviado.
- **Trilha de ação de usuário** será consumida do recurso que a plataforma criar
  ([issue #2](https://github.com/rafsecco/secco-platform/issues/2)). Nenhuma trilha local, nem
  provisória: sem tabela, sem porta, sem pontos de instrumentação.
- **`LogProcess`/`LogProcessDetail` fica reservado a processo de negócio com passos definidos** —
  o consumidor previsto é o motor de workflow da Fase 3 (era a Fase 2 até 2026-10-22; `ProcessoDefinicao` → `Etapa` →
  `ProcessoInstancia`). Usá-lo como trilha de usuário é proibido.

### Consequências
- **A Intranet fica sem trilha de auditoria até a plataforma entregar o recurso.** É o custo
  aceito conscientemente, e está registrado no roadmap para não parecer esquecimento.
- A alternativa de uma tabela local temporária foi recusada por criar caminho de migração de
  dados no futuro — dado de auditoria migrado depois é dado cuja integridade ninguém consegue
  atestar.
- Fica proibido implementar aqui um `ILoggerProvider`, um cliente de log próprio ou qualquer
  persistência de log/auditoria em banco deste produto — inclusive "temporariamente". Quem
  precisar da capacidade abre issue no monorepo, conforme [`docs/plataforma.md`](../plataforma.md).
- Se a plataforma decidir que a auditoria vira um produto separado em vez de um recurso do
  LogStream, nada muda aqui: este produto não escolheu implementação, escolheu origem.

---

## ADR-0007: A Intranet não provisiona banco nem custodia credencial de provisionamento

**Status:** Aceita
**Data:** 2026-09-02

### Contexto
Duas situações reais de adoção pressionam nesta direção: o banco do cliente já existe e a
aplicação precisa de um usuário próprio; ou um tenant novo entra e alguém precisa criar o banco
dele. O caminho aparentemente mais curto é dar à aplicação um usuário com permissão de criar
databases — que é, na prática, o que o ambiente de desenvolvimento faz hoje ao usar SA no
`docker-compose.yml` e na connection string de exemplo do `.env.example`.

A plataforma não cobre isso: o único `CREATE DATABASE` do monorepo está na infraestrutura de
testes, e o AdminPortal cadastra a connection string de um banco que já existe, sem criá-lo. A
lacuna é real ([issue #3](https://github.com/rafsecco/secco-platform/issues/3)) — a questão é
quem a preenche.

### Decisão
A Intranet consome connection string do catálogo e nada mais. Criar database, criar login ou
usuário de banco e conceder permissão são capacidades da plataforma, que custodia o catálogo
cifrado (ADR-0025 da plataforma) e é o único lugar onde uma credencial privilegiada de banco
deve existir.

### Consequências
- Uma credencial com `dbcreator` ou `securityadmin` **nunca** é configurada neste produto —
  inclusive "só para criar o banco do tenant novo". Um privilégio desses no processo que atende
  requisição de usuário é o oposto do least privilege da ADR-0020 da plataforma.
- Enquanto a connection string de um tenant usar um usuário amplo, o isolamento físico da
  ADR-0005 é **convenção, não garantia**: um erro de connection string alcança o banco do tenant
  vizinho. Por isso o SA nos arquivos de desenvolvimento é **dívida registrada**, não padrão a
  copiar — a correção (usuário de aplicação com privilégio mínimo no compose) está no roadmap e
  independe da decisão da plataforma.
- Um painel dos bancos, se vier a existir aqui, se alimenta do catálogo e de health-check por
  banco com a conexão de runtime de cada tenant — nunca de uma credencial de servidor.
- Fica proibido a esta aplicação executar DDL fora das migrations do próprio schema de tenant.

---

## ADR-0008: Intranet é tenant do SecureGate e administra outros tenants

**Status:** Substituída em parte pela ADR-0010 (itens 2 e 3 da Decisão e o Escopo esperado)
**Data:** 2026-09-12

### Contexto
Surgiu a dúvida de saber se a Intranet deveria ser, ela mesma, um tenant do SecureGate/
LogStream, ou se poderia usá-los diretamente sem tenant — motivada pela observação de que
"o único usuário da Intranet é a própria empresa", e por uma ideia nova: a Intranet gerenciar
a API do SecureGate/LogStream/NotificationHub **criando tenants** que representem **outros
sistemas que a própria empresa desenvolve**, administrando-os a partir de telas próprias.

A investigação do código e das ADRs dos dois repositórios mostrou que a resposta já existia,
espalhada em lugares nunca lidos juntos:

- `Setor = Role tenant-scoped` (ADR-0001) exige que a Intranet seja, ela mesma, um tenant do
  SecureGate — não há como ter Setor sem isso. `SecureGateSetorAccessProvisioner`
  (`src/Secco.Intranet.Infrastructure/Access/SecureGateSetorAccessProvisioner.cs`) já chama
  `client.CreateRoleAsync(tenantId, ...)` usando o `ITenantContext.TenantId` da requisição
  atual, através do client administrativo único e global da aplicação
  (`AddSecureGateAdminClient()`, `IntranetInfrastructureExtensions.cs:99`, credenciais em
  `Secco:SecureGate`).
- Todo método administrativo do `Secco.SecureGate.Client.Administration` (gerado por NSwag)
  recebe `tenantId` como **parâmetro por chamada** (`CreateRoleAsync(Guid tenantId, ...)`,
  `ListUsersAsync(Guid tenantId)`) — não é algo fixado no cadastro do client OAuth. Um único
  client, com escopo `securegate:admin`, opera tecnicamente sobre qualquer tenant.
- A plataforma já expõe `POST /api/v1/tenants` (criar tenant) e
  `POST /api/v1/tenants/{id}/databases/{product}/provisioning` (provisionar banco por
  produto, ADR-0028 da plataforma) — ambos liberados só por escopo OAuth `securegate:admin`,
  sem checar se o tenant do chamador bate com o tenant alvo.
- A issue [secco-platform#4](https://github.com/rafsecco/secco-platform/issues/4) já havia
  decidido, em 2026-09-04, exatamente este modelo: *"cada instalação é soberana — a Intranet
  é um produto que empresas baixam e rodam por conta própria; a multi-tenancy existe para
  que a empresa desenvolva outros produtos seus reaproveitando SecureGate e LogStream. Não é
  o portal da Secco — é o portal da empresa que adotou."* A mesma issue já responde à dúvida
  levantada aqui ("se não puder centralizar, não vejo sentido em ter tenant"): multi-tenancy
  compra SSO único, log num lugar só e superfície de operação cross-tenant — e só a terceira
  dependia de algo a construir. Faltava só a ADR formal do lado da plataforma, e o próprio
  texto da issue propõe escrevê-la "quando a área administrativa da Intranet começar, para
  nascer ancorada em código e não em intenção" — este é esse momento.
- `docs/roadmap.md` e `docs/plataforma.md`, neste repositório, descreviam o item "Área
  administrativa" como bloqueado por precisar "reabrir a ADR-0024 da plataforma" — premissa
  **incorreta**. A ADR-0024 real é um mecanismo mais estreito e não relacionado: um token de
  segunda via, sem claim `tenant_id`, só leitura, TTL curto, usado exclusivamente para busca
  de log cross-tenant pelo operador humano do `Secco.AdminPortal` (padrão de elevação estilo
  `sudo`, inspirado na RFC 8693). Criar ou administrar tenant/role/usuário não usa esse
  mecanismo — é liberado pelo escopo `securegate:admin` do client administrativo comum, que
  a Intranet já tem.

### Decisão
1. A Intranet continua sendo, ela mesma, um tenant do SecureGate — isso não muda. É o que
   sustenta Setor=Role e todo o modelo de dados/autorização próprio (Mural, Documentos,
   Setor). É a operação normal de uma empresa usando a Intranet para si.
2. A Intranet ganha uma capacidade adicional: usando o **mesmo** client administrativo já
   configurado, ela cria e gerencia **outros tenants** — representando outros
   sistemas/produtos internos que a própria empresa desenvolve sobre a plataforma — com
   telas próprias de administração. O `Secco.AdminPortal` fica reservado a quem adota a
   plataforma **sem** a Intranet.
3. Criar ou administrar tenant, role e usuário **não** usa elevação de token — só a busca de
   log cross-tenant (ADR-0024 da plataforma) usa, e é um recurso futuro e separado, fora do
   escopo desta ADR.
4. "Não faz sentido a Intranet ter tenant" é verdade só como fato operacional de **uma**
   empresa (ela sempre terá exatamente 1 tenant "de si mesma" na prática) — não é motivo
   para remover a máquina de multi-tenancy, que segue necessária tanto para o modelo
   Setor=Role quanto para permitir que outras empresas rodem sua própria instância da
   Intranet.
5. A Área administrativa é exclusiva de uma Role própria, **`intranet-admin`** — tenant-scoped
   na própria Intranet, sem relação nenhuma com `{slug}-admin` de setor. Nenhum outro
   usuário visualiza ou acessa essa área — nem um `{slug}-admin` de um setor, nem alguém que
   seja `{slug}-admin` de **todos** os setores. Ser admin de setor não aproxima de ser
   `intranet-admin`; são Roles independentes, e a tela nem aparece no menu para quem não tem
   a segunda. Vale hoje para a administração de tenants (criar, provisionar, gerenciar
   usuários/roles de outro tenant) e, mais adiante, para o recurso futuro **"Acessar como"**
   (admin acessando com o perfil de um usuário) — os dois ficam reservados ao
   `intranet-admin`, ninguém mais, nem outro tipo de admin.

### Consequências
- Um único client OAuth da Intranet passa a operar sobre N tenants — seguro porque a
  autorização do SecureGate é por escopo do client, não por identidade de tenant do
  chamador. Registrado aqui explicitamente para não ser lido como furo de segurança.
- Não depende de nenhuma capacidade nova da plataforma — o trabalho que falta é inteiramente
  do lado da Intranet (UI + handlers).
- `intranet-admin` é uma Role tenant-scoped nova, independente de qualquer `{slug}-admin` —
  a Área administrativa (tenants, e depois "Acessar como") checa especificamente essa Role,
  nunca "é admin de algum setor". Layout de tela e o restante do modelo de dados da feature
  ficam para a spec dedicada — mas o **quem pode acessar** já está decidido aqui, não é
  aberto para a spec revisitar.
- **Critério de aceite, já fixado para quando a feature for construída** (a spec detalha a
  UI, não este critério): testes de integração provando (1) usuário sem `intranet-admin` não
  vê nem acessa a Área administrativa, nem a rota direta; (2) um `{slug}-admin` — de um setor
  ou de vários — também é bloqueado, exatamente para provar que "admin de setor" não é atalho
  para `intranet-admin`; (3) `intranet-admin` acessa normalmente. O mesmo trio de teste se
  repete, sem exceção, no dia em que "Acessar como" for implementado: `{slug}-admin`
  bloqueado mesmo administrando o setor do usuário-alvo, `intranet-admin` liberado.
- Fica proibido a spec futura da Área administrativa revisitar essa fronteira de autorização
  por conveniência (ex: liberar para `{slug}-admin`) — a spec implementa a regra, não a
  redesenha.

### Escopo esperado (não normativo — orienta o brainstorm futuro, não é spec)
Primeiro corte da Área administrativa: criar tenant, ver status de provisionamento por
produto (SecureGate/LogStream/NotificationHub) por tenant, gerenciar usuários e roles de
qualquer tenant administrado — incluindo atribuir a Role `inventario-admin` (ver
Consequências revisadas da ADR-0001) — tudo reaproveitando o `ISecureGateClient`
administrativo já configurado em `IntranetInfrastructureExtensions.cs`, e tudo atrás de
`intranet-admin`. Fica reconhecido, sem resolver agora, que atribuir uma Role a um **grupo**
do AD/EntraID depende de federação AD/Entra no SecureGate — capacidade que ainda não existe
e já está registrada na Fase 4 do roadmap; segue no mesmo trilho, sem mudança.

---

## ADR-0009: Adoção da pessoa em vários tenants (ADR-0040 da plataforma)

**Status:** Aceita
**Data:** 2026-10-17

### Contexto
A ADR-0040 da plataforma ([secco-platform#35](https://github.com/rafsecco/secco-platform/issues/35),
`Secco.SecureGate.Client` 0.17.0) trocou "uma pessoa, um tenant" por **uma conta por pessoa,
membro de vários tenants**. O tenant do login passa a vir da aplicação: um client interativo
vinculado a tenant emite sempre para ele, e um client sem vínculo (de plataforma) emite para o
**tenant dono** da conta. Operações sobre a pessoa (convite, senha, segundo fator, ativar e
desativar, encerrar sessões) só valem pelo tenant dono. Pelos demais, valem só as operações do
**vínculo**: incluir, suspender, reativar, remover e dar ou tirar perfil.

A issue recomendou dois clients interativos na Intranet: o do tenant dela, para os funcionários, e
um de plataforma, para a área administrativa chamar o SecureGate on-behalf-of a pessoa. A leitura
da ADR-0040 mostrou que a segunda parte não serve a este produto. O token de pessoa só sai com
`securegate:admin` para **operador de instalação** (tenant de plataforma, conta dele). Quem cria e
administra os sistemas da empresa é o `intranet-admin` (ADR-0008, confirmado pelo dono do produto
em 2026-10-17), uma pessoa do tenant da Intranet. Para ela, a plataforma não emite token com poder
administrativo nenhum.

### Decisão
1. **A área administrativa continua com o client de máquina com `securegate:admin`.** Chamar em nome
   do `intranet-admin` não é possível hoje. Restringir a área ao operador de instalação mudaria quem
   administra, e o dono do produto decidiu o contrário. A autoridade que falta (admin de tenant,
   on-behalf-of, hierarquia da ADR-0030) foi pedida na
   [secco-platform#37](https://github.com/rafsecco/secco-platform/issues/37). As mitigações seguem as
   do subsistema 1 da Área de tenants: `intranet-admin` com segundo fator, cadastro local como lista
   de permissão e trilha com o ator humano.
2. **O login continua com o client de plataforma de `Intranet:Login`** (sem vínculo, emite para o
   tenant dono). A Intranet é o **tenant dono** dos funcionários: as pessoas nascem nela e são
   incluídas como membros nos tenants dos outros sistemas. Uma pessoa de outro tenant dono que tente
   entrar na Intranet recebe um token de outro tenant, que a tenancy da Intranet recusa por não estar
   no catálogo dela (fail-closed). Trocar pelo client vinculado ao tenant exigiria decidir o tenant
   antes do login, numa instalação em que a mesma Intranet serve vários tenants (um banco por tenant,
   ADR-0005). Não há caso de uso que pague essa mudança hoje.
3. **O subsistema 2 da Área de tenants passa a trabalhar com vínculos.**
   - **Adicionar pessoa:** se o e-mail ainda não existe na instalação, cadastra como hoje (convite ou
     só pelo Entra), e a pessoa fica com o tenant administrado como dono. Se já existe, **inclui como
     membro** e atribui os perfis escolhidos; a credencial dela não muda.
   - **Na lista e no detalhe**, cada pessoa mostra o vínculo: dono, membro ou suspenso.
   - **Para o dono**, as ações de conta seguem como estão. **Para membro ou suspenso**, elas dão lugar a
     **suspender, reativar e remover o vínculo**. Remover apaga os perfis da pessoa naquele tenant.
4. **O `/acesso` da própria Intranet não muda.** Lá todos são donos, pelo item 2.

### Consequências
- Funcionário da Intranet entra no "Sistema de compras" pelo SSO da plataforma, desde que o Compras
  tenha o próprio client interativo vinculado ao tenant dele (subsistema 4 da Área de tenants).
- Suspender ou remover um vínculo derruba os tokens da pessoa em todos os sistemas até o próximo
  login silencioso (ADR-0040, `SecurityStamp`). A tela avisa.
- O raio de dano do client de máquina não diminui. Quando a #37 for entregue, esta ADR é revista.
- Pessoa cujo tenant dono não é o da Intranet não entra na Intranet. Se isso virar caso de uso, a
  saída é o client vinculado a tenant do item 2, com a decisão de tenant antes do login.

---

## ADR-0010: A Intranet administra só o próprio tenant

**Status:** Aceita
**Data:** 2026-10-21

### Contexto
A ADR-0008 deu à Intranet a capacidade de criar e administrar **outros** tenants da instalação,
representando os outros sistemas da empresa. Cada passo dessa trilha exigiu capacidade nova da
plataforma (ADR-0044, 0047, 0048, 0049 e 0050 de lá, e as issues
[secco-platform#45](https://github.com/rafsecco/secco-platform/issues/45) e
[#46](https://github.com/rafsecco/secco-platform/issues/46) ainda pediam mais), e do lado de cá
ainda faltavam o leitor de logs por elevação, a área on-behalf-of e o modo centralizador. O dono
do produto avaliou que o custo não se paga. A plataforma registrou a decisão na ADR-0051 dela.

### Decisão
1. A Intranet administra **só o próprio tenant**: perfis, pessoas, setores, permissões e os
   vínculos de quem é de outro tenant e entra na Intranet (ADR-0009).
2. Criar, ativar/desativar e administrar **outros** tenants (banco, federação, credenciais,
   pessoas) é do operador da instalação, pelo `Secco.AdminPortal`.
3. A Intranet continua tenant do SecureGate (item 1 e item 4 da ADR-0008 seguem valendo), e o
   SecureGate continua compartilhado com os outros sistemas da empresa: é o que dá SSO e
   desligamento de pessoa num lugar só.
4. Se outro sistema precisar de LogStream ou NotificationHub, pode subir a própria instância da
   mesma imagem. Nunca copiar código de produto da plataforma para cá.
5. A Área administrativa continua exclusiva do `intranet-admin` (item 5 da ADR-0008).

### Consequências
- Saem do roadmap: o leitor de logs dos tenants administrados por elevação, a área on-behalf-of e
  o modo centralizador.
- Os subsistemas 1, 2 e 4 da Área de tenants já estão entregues. Remover esse código é decisão
  separada, registrada no roadmap; até lá ele continua funcionando.
- **Risco que fica:** a administração do próprio tenant segue no client de máquina com
  `securegate:admin`, que alcança a instalação inteira. A saída prevista (on-behalf-of da pessoa,
  ADR-0044 da plataforma) foi congelada junto com o resto da trilha. Reavaliar se a Intranet for
  exposta fora da rede corporativa (item de identidade e exposição de rede da Fase 4).
- **Atualização (2026-10-22):** o risco acima foi tratado pela ADR-0052 da plataforma, adotada no
  commit `b5840a7`. A gestão do próprio tenant usa um client de produto do tenant da Intranet com
  `securegate:tenant-manage` e `directory:read`, que alcança pessoas e perfis deste tenant e não a
  instalação. O `ListRoleMembers`, que faltava na lista do escopo, entrou em
  [secco-platform#47](https://github.com/rafsecco/secco-platform/issues/47).

---

## ADR-0011: Ponto de extensão do menu principal em projeto próprio (`Secco.Intranet.Web.Extensibility`)

**Status:** Aceita
**Data:** 2026-10-29

### Contexto
Os itens fixos do grupo principal do menu (Mural e Diretório) estavam escritos à mão em
`IntranetNavigation.Build`. Quem adota a intranet e quer uma página própria no menu, fora da árvore
de algum setor, tinha de editar `IntranetNavigation.cs` e `NavigationViewComponent.cs`, o que vira
conflito a cada sincronização de um fork. A página em si já pode morar numa RCL separada; o único
bloqueio era o item de menu.

O contrato não pode morar no `Secco.Intranet.Web`: o Web referencia a RCL externa, então a RCL
externa não pode referenciar o Web (o mesmo ciclo que motivou a ADR-0004). Junto veio um segundo
pedido: o admin da instalação precisa decidir a ordem do menu, que era fixa no código.

### Decisão
1. **Projeto próprio, `Secco.Intranet.Web.Extensibility`**, sem referência a outro projeto do
   produto. Expõe `IItemDeMenuPrincipal` e `AddItemDeMenuPrincipal<T>()`.
2. **Descoberta pelas application parts do MVC**, feita pelo `CatalogoDeItensDoMenuPrincipal` no
   primeiro uso (não no registro), somada aos tipos registrados por `AddItemDeMenuPrincipal<T>()`.
   Quem estende só referencia o projeto da RCL no Web; não edita `Program.cs`.
3. **`Chave` estável** (1 a 64 caracteres, `[a-z0-9-]`) é a identidade do item e o que o banco
   guarda; `mural` e `diretorio` são reservadas.
4. **Ordem por tenant**, em `tb_posicoes_menu`, para o grupo principal e para a seção Setores,
   editada em `/menu` pelo `intranet-admin` (ADR-0008). Sem posição salva, vale a ordem padrão e o
   menu fica como era.
5. O item extra é uma folha, só com caminho local, no grupo principal; o tema continua recebendo uma
   `NavigationModel` já resolvida (ADR-0004).

### Consequências
- Mudar `IItemDeMenuPrincipal` (inclusive acrescentar membro) quebra quem estende. Mudanças no
  contrato são mudanças incompatíveis e pedem aviso.
- Item inválido (`Chave` ou `Url` fora das regras, `Chave` duplicada, exceção ao criar o item ou no
  gate) some do menu com um `LogWarning`, em vez de falhar o startup: o menu está no layout de todas
  as telas, inclusive a de erro.
- A ordem é do tenant e vale para todos; não há ordem por usuário. Reordenar não muda quem vê o quê.
- A `Chave` não pode mudar depois de publicada, ou a posição salva vira órfã (é ignorada e removida
  na próxima gravação).
- O grupo Administração continua fixo, e item extra não muda de grupo nem tem filhos.
- A primeira parte da `Url` de um item extra não deve coincidir com o slug de um setor, porque a rota
  da RCL e a página do setor disputariam o caminho.

---

## ADR-0012: Bibliotecas: documentos sem setor dono

**Status:** Aceita
**Data:** 2026-11-02

### Contexto
Todo documento da Intranet pertencia a um setor. Ficavam de fora as páginas de documentos que são da
empresa: "Manuais", "Códigos e Políticas Internas". Todos leem, escreve quem o admin delegar (a TI em
"Manuais", o Compliance em "Políticas"), e a ordem manual e a revisão periódica são as mesmas do
Documentos do setor. A única saída era criar um setor de mentira para hospedar a lista, com os perfis
`{slug}-admin`/`{slug}-user`, a árvore de menu e os avisos que uma biblioteca não precisa, e com a
escrita presa ao perfil desse setor, não ao de quem cuida dos documentos (issue #4, parte 3 de 3).

### Decisão
1. **Biblioteca é uma entidade própria** (`tb_bibliotecas`), cadastrada pelo `intranet-admin` em
   `/bibliotecas`, com slug imutável (`[a-z0-9-]`, de 1 a 53 caracteres, porque a chave do item de
   menu é `biblioteca-{slug}` e aceita até 64). Não se exclui: desativa e reativa, como o setor.
2. **Todo documento tem exatamente um dono, setor ou biblioteca.** A entidade garante nos dois
   caminhos de criação e o banco garante de novo com a check constraint `ck_documentos_dono`. O dono
   não muda depois de criado, e a hierarquia (grupo e documento abaixo dele) não cruza donos. Os casos
   de uso de Documentos servem os dois donos; resolver o dono e responder "não encontrado" acontece
   num lugar só.
3. **Permissão por biblioteca, nos perfis que já existem.** O catálogo (ADR-0039 da plataforma) ganha
   as famílias `biblioteca-{id}:read` e `biblioteca-{id}:write`, no molde de `setor-{id}:*`
   (ADR-0043 da plataforma), com o slug no `{id}`. A tela de qualquer perfil em `/acesso` oferece
   "Ler" e "Alterar" por biblioteca ativa. "Alterar" inclui "Ler": o servidor acrescenta o `read` a
   todo `write` ao salvar. O `intranet-admin` lê e escreve em todas.
4. **Não há perfil por biblioteca.** A ADR-0001 cria `{slug}-admin`/`{slug}-user` para cada setor
   porque setor é estrutura da empresa: tem membros, árvore de menu e avisos. Biblioteca é conteúdo.
   A delegação é dar a biblioteca a um perfil que o admin já tem ("Todos os membros" lê, `ti-admin`
   escreve em Manuais), e um perfil por biblioteca só multiplicaria Roles para administrar.
5. **"Todos os membros leem" usa o `tenant-member`** (ADR-0056 da plataforma). A caixa vem marcada
   no cadastro e, marcada, garante `biblioteca-{slug}:read` no perfil implícito, por mescla, que
   nunca remove. Isso acontece **antes** de gravar a biblioteca, na mesma ordem da ADR-0001: uma
   permissão órfã no SecureGate é inofensiva e repetir a operação não duplica nada, enquanto uma
   biblioteca gravada que todos deveriam ler e ninguém lê seria pior. Se o SecureGate falhar, a
   criação falha e nada é gravado. Desmarcada, a biblioteca só é visível ao `intranet-admin` até
   alguém conceder leitura.
6. **Documento de biblioteca grava a visibilidade `Setor`**, valor que ninguém lê para esse dono.
   Quem tem leitura da biblioteca vê tudo. A escolha é a favor do fechamento: `Empresa` libera o
   download a qualquer pessoa autenticada sem olhar o dono, e gravá-la faria uma checagem esquecida
   abrir o arquivo para todos. Gravando `Setor`, sem setor, o esquecimento cai em "não encontrado".
7. **O menu trata cada biblioteca ativa que a pessoa lê como item do grupo principal**, com chave
   `biblioteca-{slug}`, ordenável em `/menu`. O prefixo `biblioteca-` fica reservado no
   `CatalogoDeItensDoMenuPrincipal`, como `mural` e `diretorio` (ADR-0011).
8. **Este desenho substitui o de Coleções** (spec de 2026-09-07), que nunca foi implementado.

### Consequências
- Biblioteca inexistente, inativa ou sem leitura é indistinguível: o mesmo 404 na página e no
  download. O download continua só em `/documentos/{id}/download` (ADR-0005) e, para biblioteca,
  exige leitura dela.
- `bibliotecas` passa a ser slug reservado de setor, porque a lista de reservados sai das rotas
  registradas.
- Conceder escrita é passo manual em `/acesso`: o cadastro não escolhe quem escreve, e a tela lembra
  disso ao criar.
- Permissão concedida a uma biblioteca inativa se mantém e volta a valer ao reativar, e aparece como
  "extra" em `/acesso` para que salvar o formulário não a apague sem o admin ver.
- Avisos e vencimentos não existem em biblioteca; é só de documentos.
- Mover documento entre donos, excluir biblioteca e trocar o slug ficam fora.
- Mudar o dono nos casos de uso exige tocar um ponto só, mas toda checagem nova de documento precisa
  olhar o dono, não só o setor.

---

## ADR-0013: Exportação: trilha fail-closed ao lado da fail-open, e o `Extensibility` além do menu

**Status:** Aceita
**Data:** 2026-11-04

### Contexto
A plataforma entregou o `Secco.SDK.Documents` (ADR-0058 da plataforma) para exportar listagens em
Excel e PDF no servidor. A ADR-0058 deixa com o produto três obrigações: registrar o exportador,
gravar a trilha **antes** do envio e não enviar se ela falhar, e limitar a taxa por pessoa (`sub`).
O primeiro consumidor é uma RCL externa de um fork corporativo, com dados pessoais, que não tem onde
registrar serviços (ADR-0011) nem deve depender do core do produto (issue #5).

A trilha que existe, `ITrilhaDeAuditoria`, é fail-open de propósito: a ação do usuário já aconteceu, e
desfazê-la por causa do registro seria pior que o buraco na trilha. Ela escolhe o adapter só pela URL
do LogStream, então uma instalação sem a URL simplesmente não audita. Para exportação, as duas
coisas estão erradas: o arquivo ainda não saiu, e sair sem trilha é o que a ADR-0058 proíbe.

### Decisão
1. **Porta separada, `ITrilhaObrigatoria`**, que devolve `Result` em vez de engolir a falha. A
   `ITrilhaDeAuditoria` e os handlers que a usam não mudam.
2. **A escolha do adapter olha a URL e o nome do ambiente** (`IHostEnvironment`):
   - com `Intranet:Auditoria:LogStreamUrl`, o LogStream, em qualquer ambiente, e recusa, rede ou
     timeout viram falha;
   - sem a URL, em `Development` ou `Testing`, aceita com log `Warning` de que não auditou, no
     critério do modo aberto do SecureGate, estendido ao `Testing` porque o host dos testes de
     integração roda nele;
   - sem a URL, em qualquer outro ambiente, recusa.

   Um HML com a URL esquecida cai na recusa. **Os critérios das duas trilhas são diferentes de
   propósito e não devem ser unificados.**
3. **O contrato para RCL fica no `Secco.Intranet.Web.Extensibility`**: `ITrilhaDeExportacao`,
   `ExportacaoParaAuditar`, `FiltroDeExportacao` e `PoliticaDeExportacao.Nome`. O projeto passa a
   cobrir mais que o menu (ADR-0011) e continua sem referência a projeto do produto ou a pacote: os
   tipos são próprios e primitivos, não os do SDK nem o `Result` do SharedKernel. A RCL referencia
   o `Extensibility` e o `Secco.SDK.Documents`, e só injeta.
4. **A trilha registra** o verbo `exportacao.gerar`, o recurso `exportacao` e, no id, a chave fixa
   do relatório. O metadata leva formato, linhas e filtros, com cada valor cortado em 200
   caracteres. Nunca o conteúdo.
5. **Limite por pessoa numa política nomeada** (`"exportacao"`), janela fixa de 1 minuto, partição
   pelo `sub`, `429` acima do limite. Contador por instância, como no LogStream.
6. **Uma seção de configuração só, `Intranet:Exportacao`**, com as chaves do SDK e o
   `PorPessoaPorMinuto`. `Intranet:Documents`, o nome da issue, ficaria colado em
   `Intranet:Documentos`.
7. **Sem parcial de tema para os botões** por enquanto: a RCL usa um formulário `POST` comum com
   antiforgery. Um parcial novo obrigaria todo tema, inclusive os de adotantes, a implementá-lo antes
   de existir um caso que mostre o formato do botão.

### Consequências
- Fora de Development, exportar **exige** o LogStream configurado, ao contrário do resto da
  auditoria. O guia de deploy diz isso na linha da URL.
- Mudar `ITrilhaDeExportacao` ou os records dela quebra quem estende, como na ADR-0011.
- O core ainda não exporta nenhuma listagem. Quando exportar, cada uma ganha uma permissão própria
  `<recurso>:export` no catálogo (ADR-0058), e não a de leitura.
- Com N réplicas, o limite efetivo por pessoa é N vezes o configurado.
- A `429` sai pela página de status padrão do host. Uma tela amigável fica junto com o parcial de
  tema.

---

## ADR-0014: Chaves do DataProtection em pasta, e não no banco

**Status:** Aceita
**Data:** 2026-11-06

### Contexto
As chaves do ASP.NET Core DataProtection protegem cookie de sessão, antiforgery e TempData. Sem
persistência, recriar o container troca as chaves, e tudo isso deixa de valer. A ADR-0035 da
plataforma manda o estado durável para o banco do produto, e o SecureGate faz assim. A Intranet só
tem bancos por tenant (ADR-0005), e o conjunto de chaves é da instalação, não de um tenant.

### Decisão
1. **As chaves ficam em arquivo**, na pasta de `Intranet:ProtecaoDeDados:PastaDasChaves`. Vazia, vale o
   padrão do framework.
2. **Nome de aplicação fixo**, `intranet`. O padrão do framework deriva do content root, que difere
   entre o `dotnet run` e o container.
3. **Sem cifra em repouso.** A pasta é tratada como segredo, e o aviso do framework ao subir é esperado.

### Consequências
- O backup da pasta é opcional: perdê-la só obriga todos a entrar de novo. Quem a tem forja a sessão
  de qualquer pessoa, então a cópia que existir precisa ser cifrada ([guia](../guia-de-deploy.md#backup-e-restauração)).
- Mais de uma réplica exige a pasta compartilhada.

---

## ADR-0015: Atributos do Entra no Diretório

**Status:** Aceita
**Data:** 2026-11-18

### Contexto
O SecureGate passou a entregar pela API de diretório (`directory:read`) cargo, departamento, telefone
comercial e gestor sincronizados do Entra ID (ADR-0059 da plataforma). Na Intranet, esses dados
viviam só no `PerfilColaborador`, digitados à mão ou importados por CSV. Quem tem o Entra mantinha
dois cadastros do mesmo dado, e o da Intranet desatualizava.

### Decisão
1. **O Diretório lê as pessoas pela API de diretório**, com a credencial do client de gestão e um
   token só com `directory:read`, mandando `X-Tenant-Id` do tenant da requisição (o SecureGate
   recusa se divergir do tenant do token). **Qualquer falha** dessa leitura cai para a leitura de
   antes (`securegate:tenant-manage`), sem os atributos do Entra e com aviso no log; nunca se usa
   uma lista parcial.
2. **Precedência por campo.** Quando o Entra traz cargo, gestor ou um departamento que casa com um
   setor, o valor do Entra vale e fica só leitura na edição ("vem do Entra"); quando não traz, vale
   o `PerfilColaborador`, editável e importável como antes.
3. **Nada do Entra é gravado no banco da Intranet.** O `PerfilColaborador` nunca é sobrescrito: se o
   Entra esvaziar um campo, o valor manual guardado volta a valer. O servidor não aplica valor
   postado para campo travado.
4. **Departamento → setor pelo nome:** casa com o único setor **ativo** de mesmo nome, ignorando
   maiúsculas, acentos e espaços nas pontas. Nenhum ou mais de um setor → não casa, e o
   departamento aparece na lista "Departamentos do Entra sem setor" da página de importação.
5. **Telefone ao lado do Ramal.** O telefone comercial do Entra é um campo novo, só leitura; o Ramal
   segue da Intranet.
6. **O ciclo de gestor** (edição e CSV) é validado no grafo do gestor efetivo, com as arestas do
   Entra.

### Alternativas descartadas
- **Mapeamento departamento → setor configurável por tenant:** mais robusto quando a TI não
  padroniza nomes, mas custa entidade, migration nos dois engines, tela e permissão. Adiado até
  aparecer um nome que não dá para alinhar.
- **Telefone do Entra no lugar do Ramal:** o `businessPhones` traz o número completo, não o ramal, e
  substituir apagaria o ramal de quem tem os dois.
- **Criar setor a partir de departamento:** setor é Role no SecureGate (ADR-0001); criar papel a
  partir de texto do diretório do cliente é decisão de autoridade, não de cadastro.

### Consequências
- Com o SecureGate ligado ao Entra (e o `User.Read.All` concedido lá), o Organograma se monta sem
  cadastro manual.
- O admin alinha o nome dos setores com os departamentos do Entra; a lista de sem setor mostra as
  divergências.
- Com o SecureGate instável, o Diretório mostra os dados manuais em vez de "indisponível".

---

## ADR-0016: Links do menu principal cadastrados pelo admin

**Status:** Aceita
**Data:** 2026-11-18

### Contexto
O grupo principal do menu só tinha itens de código: Mural, Diretório, bibliotecas e os extras de RCL
(`IItemDeMenuPrincipal`). Atalho para um sistema externo da empresa toda (chamado, webmail) exigia
publicar código, ou criar um setor só para ele.

### Decisão
1. **Link é dado do tenant**, em tabela própria (`LinkDoMenuPrincipal`: rótulo, URL, ícone e nova
   aba), cadastrado só pelo `intranet-admin` em `/menu`, com trilha de auditoria (`menu.link-*`).
2. **Folha visível a todos** os usuários autenticados do tenant, no grupo principal, depois dos
   extras e por rótulo, até o admin reordenar.
3. **Chave `link-{id}`**, com o prefixo `link-` reservado no catálogo (como `biblioteca-`): item de
   RCL com chave assim fica fora do menu, com aviso no log. Excluir o link apaga a posição salva.
4. **URL** pela regra `RotaEhValida`: caminho local (`/...`, nunca `//` nem `/\`) ou `http`/`https`.
5. **Nova aba** pelo `NovaAba` do `NavigationItemModel`, marcada por padrão no cadastro.
6. **`IItemDeMenuPrincipal` continua** sendo o caminho para item em código, com rota própria e gate
   de visibilidade.

### Alternativas descartadas
- **`ItemMenu` com setor nulo:** evita tabela, mas `ItemMenu` tem FK obrigatória para setor, slug
  único entre irmãos, tipos, nível de acesso e reconciliação dos setores; todo handler da árvore
  teria de ignorar esses itens.
- **Lista JSON na configuração do tenant:** sem migration, mas sem id estável por link para a chave
  de posição e a trilha, e com edição concorrente de uma lista inteira.

### Consequências
- O admin mantém atalhos da empresa toda sem deploy; o menu ganha uma terceira fonte no grupo
  principal.
- Migration nova nos dois engines (`LinksDoMenuPrincipal`).
- RCL que usava chave começando por `link-` precisa trocá-la.

---

## ADR-0017: Teto de classes de teste em paralelo

**Status:** Substituída em parte pela ADR-0018 (item 1 da Decisão) e pela ADR-0021 (o par de containers do item 2)
**Data:** 2026-12-03

### Contexto
Desde a v0.4.0 a suíte completa falhava de vez em quando, cada vez num teste diferente, por timeout ao
preparar o banco das fixtures; isolado, o mesmo teste passava. Cada classe de integração sobe o
próprio SQL Server pela `SeccoApiFactory` do `Secco.SDK.Testing` (ADR-0027 da plataforma: uma
instância por factory, e a factory é `IClassFixture`), e o xUnit roda uma classe por núcleo. Numa
máquina de 12 núcleos eram 12 SQL Servers ao mesmo tempo, de ~740 MiB cada, mais um par SQL Server e
Postgres para cada uma das 4 classes de `BancosDeMigracaoFixture`. A v0.4.0 levou a suíte a 86 classes
com banco, e o número de containers vivos passou a seguir os núcleos, não a capacidade do Docker.

A falha apareceu numa máquina de 12 núcleos com Docker de 10 GB. A medição abaixo foi feita noutra
máquina de 12 núcleos, com Docker de 16,7 GB; os cenários "~10 GB livres" emulam a primeira com um
container que ocupa ~6,7 GB de memória:

| Cenário | SQL Servers juntos | Subir container (p50) | Migração (p50) | Suíte |
|---|---|---|---|---|
| Classe sozinha | 1 | 8,7 s | 3,0 s | n/a |
| Sem teto (12) | 12 | 18,5 s | 6,3 s | 227–259 s |
| Sem teto, Docker com ~10 GB livres | 12 | 51 s | 39 s | colapso, com o daemon travado |
| Teto 4 | 4 | 9,3 s | 3,2 s | 344 s |
| Teto 6 | 6 | 11,6 s | 3,8 s | 269 s |
| Teto 6, Docker com ~10 GB livres | 6 | 11,4 s | 3,8 s | 276 s |

Abrir conexão com o container de pé leva 0,1 s em todos os cenários: aumentar o timeout da connection
string só adiaria o erro.

### Decisão
1. **Classes em paralelo = o menor entre os núcleos e 6.** Os núcleos seguram a CPU, como antes, e o
   teto de 6 segura a memória (~4,4 GB de SQL Server). O `xunit.runner.json` não expressa esse mínimo,
   então o projeto de testes o gera no build a partir de `Environment.ProcessorCount` da máquina que
   compila, que é a mesma que roda os testes. `-p:TetoDeClassesEmParalelo=N` troca o teto.
2. **As 4 classes de `BancosDeMigracaoFixture` formam uma coleção** e dividem um par de containers, no
   lugar de um par por classe. Cada teste já reserva um banco novo, então dividir o servidor não divide
   estado; as 4 rodam em série entre si.
3. **A correção de fundo é da plataforma:** uma instância de SQL Server por processo de teste na
   `SeccoApiFactory`, com o container só sob demanda, pedida em
   [secco-platform#55](https://github.com/rafsecco/secco-platform/issues/55). Quando ela existir, o
   teto sai ou sobe.

### Alternativas descartadas
- **Timeout maior nas connection strings:** a conexão não é o gargalo, e a máquina continuaria
  esgotando a memória.
- **Teto fixo (4 ou 6) no `xunit.runner.json`:** numa máquina com menos núcleos que o teto, o
  paralelismo *subiria* (num agente de 2 núcleos, de 2 para 6 SQL Servers).
- **Multiplicador (`0.5x`):** 6 aqui, mas 2 no CI de 4 vCPUs e 1 num agente de 2 núcleos, com a suíte
  ficando duas vezes mais lenta onde nada falhava.
- **Uma coleção para todas as classes com banco:** serializa 86 subidas de container, mais de 15
  minutos.
- **Subir um SQL Server único aqui e apontar o `SECCO_TEST_SQLSERVER` para ele de dentro da suíte:**
  contorna a base da plataforma por fora; o lugar disso é o `Secco.SDK.Testing`.

### Consequências
- A suíte não depende mais dos núcleos para caber no Docker; nesta máquina o tempo fica na faixa de
  antes.
- O número de classes em paralelo fica fixado no build: um binário compilado numa máquina e testado em
  outra leva o número da primeira.
- `SECCO_TEST_SQLSERVER` (testing-guide da plataforma) continua valendo como opt-in.

---

## ADR-0018: Sem teto de classes de teste em paralelo

**Status:** Substituída em parte pela ADR-0021 (o par de containers próprio do item 2 da Decisão)
**Data:** 2026-12-03

### Contexto
A ADR-0017 limitou as classes de teste em paralelo ao menor entre os núcleos e 6, porque cada
`IntranetWebFactory` subia o próprio SQL Server, e a correção de fundo foi pedida à plataforma em
[secco-platform#55](https://github.com/rafsecco/secco-platform/issues/55). Ela saiu no
`Secco.SDK.Testing` 0.2.0 (ADR-0063 da plataforma, emenda à ADR-0027 de lá): um SQL Server por
processo de teste, que a primeira factory sobe e as seguintes reusam, cada uma com o próprio sufixo
nos nomes de database. O container sob demanda não entrou: a classe sem banco só espera um container
que já está de pé.

Medido com a 0.2.0 e sem teto, na máquina de 12 núcleos com Docker de 16,7 GB:

| Cenário | SQL Servers das factories | Containers ao mesmo tempo (pico) | Suíte |
|---|---|---|---|
| Teto 6, `Secco.SDK.Testing` 0.1.1 (ADR-0017) | 6 | 6 + par de migração | 269 s |
| Sem teto, 0.2.0 | 1 | 4 | 121 s |
| Sem teto, 0.2.0, Docker com ~10 GB livres | 1 | 4 | 144 s |

Os 4 containers são o SQL Server do processo, o par SQL Server e Postgres de
`BancosDeMigracaoFixture` e o Ryuk. As duas rodadas passaram inteiras (2.425 testes, 0 falhas).

### Decisão
1. **O teto sai.** O projeto de testes não gera mais o `xunit.runner.json`, e o xUnit volta ao padrão
   de uma classe por núcleo. O parâmetro `-p:TetoDeClassesEmParalelo` deixa de existir.
2. **O item 2 da ADR-0017 fica.** As 4 classes de `BancosDeMigracaoFixture` continuam numa coleção, com
   um par de containers próprio: elas testam o engine direto, fora da `SeccoApiFactory`.

### Consequências
- A memória que a suíte usa no Docker não depende mais dos núcleos: um SQL Server por rodada, em vez
  de um por classe.
- O servidor é dividido pelas classes do processo. Teste que cria objeto de servidor (login,
  credential) usa nome com sufixo aleatório, e mexer em configuração do servidor inteiro
  (`sp_configure`) exige ADR nova na plataforma. Hoje nenhum teste do produto faz isso.
- Se o container cair no meio da rodada, falham todas as classes de integração, não uma só.
- Um binário de teste compilado numa máquina não carrega mais o paralelismo dela para outra.

## ADR-0019: Scripts das páginas do core ficam no core

**Status:** Aceita
**Data:** 2026-12-04

### Contexto
As views do core (`Secco.Intranet.Web/Views`) carregavam os scripts de comportamento pelo caminho do
tema Vertical (`~/_content/Secco.Intranet.Themes.Vertical/...`), seja qual fosse o tema ativo: o
Cropper.js e o recorte da foto (Diretório), o editor Tiptap (avisos), a votação, os processos e as
salas. O Horizontal funcionava porque a Web sempre referencia o Vertical. Um tema de terceiro, que é o
que o marketplace de temas quer permitir, não teria nenhum desses scripts, e a Web sem o Vertical
quebraria a foto do colaborador, o editor, a votação, os processos e as salas. Os scripts ainda
estavam duplicados nos dois temas, e o bundle do editor era gerado duas vezes.

### Decisão
1. **O tema entrega a aparência:** CSS, fontes, ícones, `theme.js`, `preferencias.js`, o `_Layout` e
   os parciais. Os estilos do editor e da área de recorte continuam no Sass do tema.
2. **O comportamento das páginas do core vem do `wwwroot` da Web** (`/js/`, `/js/vendor/`,
   `/css/vendor/`), com `package.json` e build de npm próprios (`npm --prefix src/Secco.Intranet.Web run build`).
   O resultado continua versionado, como o dos temas.
3. A frase da ADR-0003 "só carrega o que o tema declara" passa a valer para a aparência.

### Alternativas descartadas
- **Cada tema entrega os scripts e o core resolve o caminho pelo tema ativo.** Mantém a duplicação e
  obriga o tema de terceiro a copiar cerca de 700 linhas de JavaScript mais o build do Tiptap e do
  Cropper. Contraria o objetivo do marketplace.
- **Só o Cropper, copiado para o Horizontal, com o caminho resolvido pelo tema ativo.** É o menor
  passo, mas deixa editor, votação, processos e salas presos ao Vertical; o marketplace continua
  bloqueado.

### Consequências
- Tema de terceiro não copia JavaScript nem monta o build do editor.
- O build do editor e do Cropper existe uma vez, na Web; os temas ficam só com Sass, fontes, ícones e
  `bootstrap.bundle.min.js`.
- Os scripts das páginas usam algumas classes do Bootstrap (`d-none`, `is-invalid`, `active`,
  `form-control`), como o HTML das views do core já faz.
- O teste `ScriptsDasPaginasTests` prende a regra: nenhuma view do core cita um tema pelo nome, e os
  scripts das páginas respondem 200 com cada tema ativo.

## ADR-0020: Tema descoberto pelo nome do projeto

**Status:** Aceita
**Data:** 2026-12-04

Complementa a ADR-0003.

### Contexto
A ADR-0003 fez do tema uma RCL e prometeu que trocar de tema é configuração. Instalar um tema no
fork, porém, ainda obrigava a editar `Secco.Intranet.Web.csproj`, que referenciava o Vertical e o
Horizontal por nome: um arquivo que muda a cada versão da intranet, onde a linha acrescentada vira
conflito de merge. Além disso, nada conferia se o `Intranet:Theme:Nome` existia (um nome errado
subia a aplicação com views sem layout de tema), e os testes do contrato só rodavam nos dois temas
oficiais, com os nomes fixos. Quem adota queria fazer o próprio tema de forma isolada; não há
demanda por um marketplace.

### Decisão
1. **Todo projeto `src/Secco.Intranet.Themes.*/Secco.Intranet.Themes.*.csproj` entra na Web** por
   uma única `ProjectReference` com curinga. O core já exigia esse nome (o favicon redireciona para
   `_content/Secco.Intranet.Themes.{Nome}/favicon.svg` e o `_content/<assembly>` dos assets segue o
   nome do projeto). `Secco.Intranet.Web.Theming` não casa com o padrão. O `Dockerfile` já copia
   `src/` inteiro, então a imagem leva o tema sem mudança.
2. **Tema inexistente impede a subida.** Se nenhum assembly carregado se chama
   `Secco.Intranet.Themes.<Nome>`, para o `<Nome>` de `Intranet:Theme:Nome`, a aplicação não sobe, e
   a mensagem cita o valor configurado e lista os temas encontrados. A comparação é exata (ordinal),
   porque `Themes/<Nome>/Views` e `_content/<assembly>` diferenciam maiúsculas no Linux. Nome vazio
   continua valendo `Vertical`. O verbo `migrate` não valida o tema: só o host web depende dele.
3. **Os testes do contrato rodam para todo tema encontrado** nas pastas `src/Secco.Intranet.Themes.*`
   (`TemasInstalados`): classes de matiz do setor, barra da votação, classes que o core exige,
   blocos de modo claro e escuro, parciais obrigatórias e renderização de uma página com layout. A
   lista falha se não contiver o `Vertical`, para a suíte não passar vazia se a busca quebrar; quem
   adota pode apagar o Horizontal.

### Alternativas descartadas
- **Pasta dedicada (`src/temas/`).** Criaria um segundo lugar para tema, e o nome do projeto já é
  exigido pelo core.
- **Tema num repositório separado, consumido como pacote NuGet.** Isolamento total, mas exige
  publicar o pacote de contratos (hoje cairia no feed privado, que pede credencial até para leitura),
  versioná-lo e resolver o acesso. É o marketplace, sem demanda; volta para a Fase 5 do roadmap,
  condicionado a ela.

### Consequências
- Instalar um tema é criar a pasta `src/Secco.Intranet.Themes.<Nome>` e configurar
  `Intranet:Theme:Nome`; nenhum arquivo que o repositório da intranet também mantém é editado, e
  puxar uma versão nova não gera conflito por isso.
- A consequência da ADR-0003, "trocar de tema é configuração", passa a valer também para instalar
  tema no fork.
- Um `Intranet:Theme:Nome` inexistente, que antes subia quebrado, agora impede a subida.
- O tema do adotante é conferido pelos mesmos testes dos oficiais; os testes de tela (Playwright)
  continuam só nos oficiais.
- O nome da pasta e do projeto passa a ser convenção obrigatória, não preferência.

---

## ADR-0021: Testes de migration no SQL Server do processo

**Status:** Aceita
**Data:** 2026-12-10

### Contexto
A ADR-0018 manteve um par de containers próprio para a `BancosDeMigracaoFixture`, a coleção dos testes
de migration e de concorrência, que testam o engine direto, sem host. O SQL Server desse par usava a
imagem `mcr.microsoft.com/mssql/server:2022-latest`, e o SQL Server do processo, que o
`Secco.SDK.Testing` 0.2.1 sobe para as factories, usa a `2022-CU14-ubuntu-22.04`. Uma rodada completa
baixava duas imagens de ~2,2 GB e mantinha dois SQL Servers em memória (~700 MB cada). Num agente hosted
do CI (2 vCPU, 7 GB de RAM, ~14 GB livres), o disco chegava a 96% durante o `dotnet test`.

O SDK não expõe o servidor do processo fora da `SeccoApiFactory`: o servidor, a instância com sufixo e
limpeza e a constante da imagem são `internal`. O que é público é a própria factory, com
`InitializeAsync`, `GetConnectionStringFor(nome)` e o dispose, que derruba os databases que ela entregou.
O host só é construído no primeiro `Services` ou `CreateClient`.

### Decisão
1. **O SQL Server da `BancosDeMigracaoFixture` é o do processo**, ou a instância de
   `SECCO_TEST_SQLSERVER`. A fixture guarda uma subclasse mínima de `SeccoApiFactory<Program>`, cujo host
   nunca é construído (audience fixo, `MigrateAsync` vazio), e pede a ela um database
   `migracao_<guid>` por teste. O SDK acrescenta o sufixo da instância ao nome.
2. **Os databases da fixture são derrubados no `DisposeAsync`**, pela limpeza do próprio SDK
   (best-effort, `SINGLE_USER WITH ROLLBACK IMMEDIATE` e `DROP`). O servidor não para: é do processo, ou
   externo.
3. **O Postgres continua um container da coleção**, como antes.
4. **A API pública foi pedida à plataforma** em
   [secco-platform#56](https://github.com/rafsecco/secco-platform/issues/56): databases no servidor do
   processo sem uma `WebApplicationFactory`. Quando ela existir, a subclasse sai.

Medido na máquina de 12 núcleos, com a suíte completa (2.497 aprovados, 0 falhas): o Testcontainers
cria um SQL Server (`2022-CU14-ubuntu-22.04`), o Postgres e o Ryuk; no pico são 3 containers, contra 4
da ADR-0018. A suíte levou 127 s.

### Alternativas descartadas
- **Repetir a imagem do SDK como literal na fixture:** tira o segundo download, mas não o segundo SQL
  Server em memória, e a tag se separa da do SDK no próximo bump.
- **Apontar o `SECCO_TEST_SQLSERVER` para o servidor do processo de dentro da suíte:** contorna a base
  da plataforma por fora, como a ADR-0017 já tinha recusado.
- **Esperar a API pública:** o custo de disco no CI é de hoje, e a subclasse usa só API pública.

### Consequências
- Uma rodada sobe um único SQL Server e baixa uma única imagem dele; o `Testcontainers.MsSql` sai das
  referências diretas do projeto de testes (a versão fica pinada no `Directory.Packages.props`).
- Os testes de migration rodam na mesma versão de SQL Server das factories, e passam a valer também
  contra a instância de `SECCO_TEST_SQLSERVER`.
- A subclasse depende de o host só ser construído no primeiro `Services` ou `CreateClient`. Se o SDK
  mudar isso, a fixture subiria um host da Intranet sem configuração de teste e quebraria na hora.
- Os databases da coleção ficam no servidor dividido até o fim da coleção, e não do processo.
