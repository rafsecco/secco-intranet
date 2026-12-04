# Secco.Intranet — Roadmap

> Documento vivo — atualizar conforme o desenvolvimento avança (marcar itens concluídos,
> ajustar escopo). Decisões arquiteturais que sustentam este roadmap estão em
> [`docs/adr/secco-intranet-adrs.md`](adr/secco-intranet-adrs.md).
>
> Itens marcados ⛔ dependem de uma capacidade que o `secco-platform` ainda não oferece e que,
> por decisão registrada em ADR, não é implementada aqui — o inventário está em
> [`docs/plataforma.md`](plataforma.md).

**Critério de ordenação:** dependência técnica primeiro (o que outros módulos precisam),
depois complexidade crescente — módulos "CRUD simples" abrem caminho; o motor de
processos (maior risco técnico) só entra com a base já sólida.

---

## Fase 0 — Fundação

- [x] Scaffold do repositório (gerado a partir do template `secco-service`)
- [x] Recurso `Setor` (entidade, handlers, endpoints, testes) — ADR-0001
- [x] Projeto `Secco.Intranet.Web` (MVC) — 100% novo (não vinha do template), consumindo
      a Application layer em processo (ADR-0002)
- [x] Integração com `Secco.SecureGate.Client` (auth) — criação automática das Roles
      `{slug}-admin`/`{slug}-user` ao cadastrar um setor
- [x] Envio de log ao LogStream: `AddLogStream()` do `Secco.SDK.Logging` **0.2.0**, com bind
      pela seção `Secco:LogStream` — presente, envia; ausente, o `ILogger` local segue sozinho.
      O `Enabled` do pacote vem `true` por padrão e o validador então exige URL e credenciais,
      então a composição desliga o sink quando não há URL, senão a aplicação não subiria sem a
      seção ([secco-platform#1](https://github.com/rafsecco/secco-platform/issues/1))
- [x] Sistema de temas: RCL resolvida por `IViewLocationExpander`, contrato de tema em
      `Secco.Intranet.Web.Theming` e o tema de saída `Vertical` — ADR-0003/ADR-0004
- [x] Segundo tema de saída oficial, `Secco.Intranet.Themes.Horizontal` (menu no topo,
      paleta e tipografia próprias) — adiantado da Fase 5: um contrato provado por um único
      tema não está provado, e o produto já tinha consumidor suficiente (Mural, Documentos,
      administração de setor) para expor um vício de acoplamento ao Vertical, se houvesse
- [x] Tirar o SA do ambiente de desenvolvimento: serviço `sqlserver-init` no
      `docker-compose.yml` provisiona o banco do tenant e um login de aplicação com
      `db_owner` só nele — `sa` fica confinado a esse container efêmero, a aplicação nunca
      o vê. `.env.example` e a connection string do tenant passam a usar o login de
      aplicação. Segue o mesmo teto de privilégio do provisionamento real do SecureGate
      (ADR-0028 da plataforma). Renomeado de quebra: `secco_intranet_tenant_alfa` →
      `secco_intranet_alfa`, alinhando com o padrão que o template `secco-service` e os
      testes de integração já usavam

## Fase 1 — MVP visível

- [x] Mural de avisos: publicação por setor, com visibilidade, agendamento, expiração,
      edição e arquivamento — [spec](specs/2026-09-02-mural-design.md). Auditoria fica para
      o plano seguinte
- [x] Notificação do Mural: sino, e-mail e canal corporativo conforme a urgência, com
      entrega na data de entrada no ar e permalink por publicação —
      [spec](specs/2026-09-07-notificacao-mural-design.md)
- [x] Auditoria transversal: verbos de Mural, Documentos e Setor no `Secco.LogStream` —
      [spec](specs/2026-09-08-auditoria-design.md). Cobre publicar/editar/arquivar do Mural,
      publicar/arquivar de Documentos e criar/editar/desativar/reativar de Setor. Fica fora,
      por decisão registrada no spec: **quem baixou qual documento** (auditoria de leitura,
      recusada por volume) e **quem entrou** (login — nunca esteve no escopo deste item)
- [x] Diretório organizacional (perfil de colaborador, organograma em árvore — parcial
      `_Organograma` do contrato de tema desde 2026-10-24) —
      [spec](specs/2026-09-24-diretorio-organizacional-design.md): perfil complementar local por
      usuário do SecureGate, busca de pessoas, "Meu perfil" e edição pelo admin (cargo, setor e
      gestor só do admin), organograma por gestor com regra de ciclo, importação CSV em duas etapas,
      e acesso só de `intranet-admin`/`diretorio-admin`/`diretorio-user`. O nome de exibição vem do
      SecureGate ([#30](https://github.com/rafsecco/secco-platform/issues/30)) —
      [spec](specs/2026-10-04-nome-de-exibicao-na-plataforma-design.md). A foto saiu do MVP: ver
      Fase 3
- [x] Link de chat no Diretório (Teams) — botão de conversa no Organograma, na página da pessoa
      e na lista, montado a partir do e-mail, ligado por `Intranet:Chat:Provedor` —
      [spec](specs/2026-11-16-chat-no-diretorio-design.md),
      [plano](plans/2026-11-16-chat-no-diretorio.md)
- [x] Atributos do Entra no Diretório (ADR-0015) — cargo, setor (pelo nome do departamento),
      telefone e gestor vindos do Entra pela API de diretório do SecureGate (ADR-0059 da
      plataforma), só leitura na edição ("vem do Entra"), CSV ignorando as colunas travadas,
      Organograma montado pelo gestor do Entra e lista de departamentos sem setor na importação —
      [spec](specs/2026-11-17-atributos-do-entra-no-diretorio-design.md),
      [plano](plans/2026-11-17-atributos-do-entra-no-diretorio.md)
- [x] Repositório de documentos por setor: upload cifrado em envelope, visibilidade por
      documento (só o setor ou a empresa toda), download autorizado e arquivamento (o
      registro e o arquivo permanecem) — ADR-0005
- [x] Controle de inventário — recurso sem setor dono, autorização por Role tenant-scoped
      própria (`inventario-admin`, mais `intranet-admin` como superusuário da instalação —
      ADR-0008). Máquina de estado Disponível/Em uso/Em manutenção/Baixado; toda rota
      bloqueada para quem não tem a Role, não só o item de menu escondido —
      [spec](specs/2026-09-13-inventario-design.md). A tela de conceder `inventario-admin`
      vive na Área administrativa de acesso (#26 entregue), não aqui. Ganhou um nível de
      só-consulta, `inventario:read`, quando o modelo de permissões chegou (ver abaixo) —
      o administrativo continua só por `inventario-admin`
- [x] Recursos habilitáveis por setor e tela de administração deles —
      [spec](specs/2026-09-30-item-menu-por-setor-design.md). Entregue como árvore de itens de
      menu por setor (`ItemMenu`), que substituiu o `Recurso`/`SetorRecurso` previsto: ligar um
      recurso é existir um item ativo daquele tipo debaixo da raiz do setor. Documentos e Avisos
      são os dois tipos embutidos; itens "Personalizado" apontam para uma rota e podem ter
      filhos. Cadastro de setor escolhe os recursos (marcados por padrão); `/Setores/Menu/{id}`,
      exclusivo do `intranet-admin`, cria, liga/desliga, reordena e exclui itens. Desligar um
      recurso fecha leitura **e** escrita dele. A página do setor passou a exigir
      `setor-{slug}:read`. Setores de antes disso: "Reconciliar itens de menu" na lista de setores
- [x] Central de notificação in-app (sino + toast), consumindo o canal in-app do
      `Secco.NotificationHub`. O `AvisoUsuario` da redação original **não** vai existir:
      o Hub é dono do estado de lida, e uma cópia local violaria a ADR-0006. O toast virou
      o `Feedback` do contrato de tema, invocado uma vez pelo layout

## Administração do tenant (entregue)

> Entregue entre as Fases 1 e 4, fora da ordem das fases: a administração do próprio tenant era
> pré-requisito do modelo de permissões e dos recursos por setor. Reunida aqui em 2026-10-24 para que
> as fases abaixo mostrem só o que falta.

- [x] Área administrativa de acesso, primeiro corte: perfis e usuários do próprio tenant,
      exclusiva do `intranet-admin`, com testes de autorização em toda rota —
      [spec](specs/2026-09-23-area-administrativa-acesso-design.md). Entregue: só o
      `intranet-admin` acessa (filtro declarativo na classe do controller); listagem de perfis
      e usuários, atribuir/retirar perfil, criar/excluir perfil, desativar/reativar usuário e
      encerrar sessões; o cadastro de setores passou a exigir o mesmo perfil. Seguem em specs
      próprias o modelo de permissões (autorizar por permissão, editar permissões de perfil,
      itens de menu com permissão por item) e o restante da Área administrativa abaixo
- [x] Modelo de permissões: autorização por `recurso:acao` (ADR-0021 da plataforma) em vez de
      nome de Role, em todo lugar que precisava — Mural, Documentos, a página do setor, o menu, o
      Diretório e uma nova entrada de leitura no Inventário —
      [spec](specs/2026-09-27-modelo-de-permissoes-design.md). Entregue: catálogo de permissões do
      produto; edição de permissões de um perfil na tela de acesso; `{slug}-admin`/`{slug}-user`
      e `diretorio-admin`/`diretorio-user` já nascem com a permissão do setor/Diretório (mesclagem,
      nunca substituição); ação "Reconciliar permissões" para os já cadastrados antes desta spec;
      `SetorAcesso` (checagem por nome de Role) saiu do código. Sem depender de nenhum
      desenvolvimento novo da plataforma — usa `Secco.SDK.AspNetCore` 0.8.3 e
      `Secco.SecureGate.Client` 0.11.0, já publicados. Fora deste corte: o `ItemMenu` em si
      (entidade, CRUD) e grupos do AD/Entra como origem de perfil
- [x] Área administrativa — **revista em 2026-10-21 pela [ADR-0010](adr/secco-intranet-adrs.md)**:
      a Intranet administra só o próprio tenant; outros tenants são do operador, pelo
      `Secco.AdminPortal` (ADR-0051 da plataforma). Texto original, mantido como histórico: cobre a
      gestão do próprio tenant (usuários, roles, setores) **e**
      a criação/administração de outros tenants, representando outros sistemas que a empresa
      desenvolve sobre SecureGate/LogStream/NotificationHub — decisão registrada na ADR-0008.
      Não depende de capacidade nova da plataforma: a API de tenants (`POST /api/v1/tenants`,
      provisionamento de banco por produto) já existe; falta só construir aqui. Exclusiva da
      Role `intranet-admin`, sem relação com `{slug}-admin` de setor. Link para
      [secco-platform#4](https://github.com/rafsecco/secco-platform/issues/4) mantido como
      referência histórica da decisão de modelo (2026-09-04), não mais como bloqueio —
      [spec do subsistema 1](specs/2026-10-07-area-administrativa-tenants-design.md). Dividida em
      quatro subsistemas, cada um com spec própria; a área exige `intranet-admin` **com 2FA**:
  - [x] 1. Ciclo de vida do tenant: criar, adotar, ligar recursos (SecureGate, LogStream,
        NotificationHub), status, ativar/desativar — [plano](plans/2026-10-07-area-administrativa-tenants.md)
  - [x] 2. Perfis, permissões (texto livre até a ADR-0039 ser publicada), pessoas por convite ou só pelo Entra, e federação do tenant administrado — [spec](specs/2026-10-11-area-administrativa-tenants-acesso-design.md), [plano](plans/2026-10-11-area-administrativa-tenants-acesso.md).
        ⚠️ O cadastro recusa quem já tem conta em outro tenant da instalação (inclusive na
        Intranet). A plataforma resolveu na
        [secco-platform#35](https://github.com/rafsecco/secco-platform/issues/35) (ADR-0040,
        `Secco.SecureGate.Client` 0.17.0): falta adotar — ver o item da ADR-0040 abaixo
  - ~~3. Leitor de logs da Intranet e dos tenants administrados, por elevação explícita
        (ADR-0030/0031 da plataforma)~~ — descartado pela ADR-0010
  - [x] 4. Credencial do sistema administrado: emitir, alterar, rotacionar e revogar clients de máquina e de login
        do tenant ([spec](specs/2026-10-18-area-administrativa-tenants-credenciais-design.md)).
        Usa o client de máquina com `securegate:admin`: pela ADR-0044, clients de tenant são só do operador
        ([secco-platform#39](https://github.com/rafsecco/secco-platform/issues/39))
  - [x] Adotar a ADR-0040 da plataforma
        ([secco-platform#35](https://github.com/rafsecco/secco-platform/issues/35)) — decisões na
        [ADR-0009](adr/secco-intranet-adrs.md): o subsistema 2 inclui como membro quem já tem conta
        na instalação, mostra o vínculo (dono, membro, suspenso) e troca as ações de conta por
        suspender/reativar/remover vínculo para quem é de outro tenant. O login segue no client de
        plataforma (a Intranet é o tenant dono dos funcionários)
  - ~~Área administrativa on-behalf-of o `intranet-admin` e modo centralizador opcional~~ —
        descartados pela ADR-0010, junto com as issues
        [secco-platform#45](https://github.com/rafsecco/secco-platform/issues/45) e
        [#46](https://github.com/rafsecco/secco-platform/issues/46). A administração do próprio
        tenant passou a usar o client de produto com `securegate:tenant-manage` (ADR-0052 da
        plataforma, ver o último item desta seção), que resolve o risco registrado na ADR-0010
  - [x] Remover o código já entregue dos subsistemas 1, 2 e 4 (administração de outros tenants),
        2026-10-21: telas, handlers, adapters, testes e a tabela `tb_tenants_administrados`
        (migration `RemoverTenantsAdministrados` nos dois engines). Os tenants e clients criados
        continuam no SecureGate; o operador os administra pelo AdminPortal. Specs e planos dos
        subsistemas ficam em `docs/` como histórico
  - [x] Adotar o catálogo de permissões (ADR-0039,
        [secco-platform#33](https://github.com/rafsecco/secco-platform/issues/33)): catálogo
        estático da Intranet publicado no `migrate` (escopo `permissions:intranet`, registrado no
        SecureGate por `SecureGate:PermissionCatalog:Products`, [secco-platform#49](https://github.com/rafsecco/secco-platform/issues/49)), e caixas por
        produto, com as fora do catálogo à parte, no lugar do texto livre da Área de tenants
  - [x] Criar setor contra um SecureGate com o catálogo: as permissões por setor saem das
        famílias `setor-{id}:read`/`write` publicadas no catálogo (ADR-0043 da plataforma,
        [secco-platform#36](https://github.com/rafsecco/secco-platform/issues/36))
- [x] Gestão do tenant sem `securegate:admin` (ADR-0052 da plataforma, `Secco.SecureGate.Client`
      0.21.0): `AddSecureGateTenantManagementClient()` no lugar de `AddSecureGateAdminClient()`,
      credencial do client de produto em `Secco:SecureGate:TenantManagement` (exigida no startup
      fora de Development) e federação Entra removida da Intranet. Credencial no
      [guia-de-deploy.md](guia-de-deploy.md)

- [x] Menu principal extensível e ordenável: projeto `Secco.Intranet.Web.Extensibility` com
      `IItemDeMenuPrincipal`, para uma RCL externa acrescentar itens ao grupo principal sem editar o
      core (descoberta pelas application parts, gate de visibilidade por item), e tela `/menu`,
      exclusiva do `intranet-admin`, para ordenar o grupo principal e a seção Setores por tenant
      (`tb_posicoes_menu`) — [ADR-0011](adr/secco-intranet-adrs.md), [guia](extensao.md),
      [spec](specs/2026-10-29-menu-extensivel-e-ordenavel-design.md). Issue #2
- [x] Slugs reservados derivados das rotas registradas: uma página de RCL na raiz fica
      reservada sem editar o core ([guia](extensao.md)). Issue #3
- [x] Documentos do setor com hierarquia e ordem manual: grupos (subtítulo), documento abaixo de
      outro (um nível), tela de organizar (subir, descer, recuar, desrecuar) e parcial de tema
      `_ListaDeDocumentos` — [spec](specs/2026-10-31-documentos-hierarquia-e-ordem-design.md), plano em
      [plans/2026-10-31-documentos-hierarquia-e-ordem.md](plans/2026-10-31-documentos-hierarquia-e-ordem.md).
      Issue #4, entregue nas três partes: a parte 2, editar documento e substituir arquivo, entrou em
      2026-11-01 sem histórico de versões ([spec](specs/2026-11-01-documentos-editar-e-substituir-arquivo-design.md));
      a parte 3, as bibliotecas de documentos sem setor, entrou em 2026-11-02, com permissão por
      biblioteca nos perfis existentes ([ADR-0012](adr/secco-intranet-adrs.md),
      [spec](specs/2026-11-02-bibliotecas-de-documentos-design.md), plano em
      [plans/2026-11-02-bibliotecas-de-documentos.md](plans/2026-11-02-bibliotecas-de-documentos.md))
- [x] Exportação Excel/PDF para RCLs: o host registra o `Secco.SDK.Documents` 0.1.0 (ADR-0058 da
      plataforma) e oferece no `Extensibility` a trilha de exportação, fail-closed, e a política de
      limite por pessoa, para uma RCL externa exportar só injetando. Sem LogStream, a exportação segue
      em Development/Testing e é recusada nos outros ambientes. Seção `Intranet:Exportacao` —
      [ADR-0013](adr/secco-intranet-adrs.md), [guia](extensao.md#exportando-excel-e-pdf),
      [spec](specs/2026-11-04-exportacao-de-documentos-design.md), plano em
      [plans/2026-11-04-exportacao-de-documentos.md](plans/2026-11-04-exportacao-de-documentos.md).
      Issue #5. As listagens do core ainda não exportam
- [x] Nível de acesso por item da árvore do setor: quem lê (padrão) ou quem escreve no setor, escolhido
      na tela de menu do setor. Só decide a visibilidade no menu, sem proteger a página —
      [guia](extensao.md#página-da-rcl-na-árvore-de-um-setor),
      [spec](specs/2026-11-06-nivel-de-acesso-item-menu-design.md). Issue #6
- [x] Imagem na publicação do Mural: uma imagem opcional por aviso, enviada do computador,
      processada pelo `Secco.SDK.Imaging` 0.2.0 com `ImageCrop.Whole` (inteira, sem recorte,
      [secco-platform#52](https://github.com/rafsecco/secco-platform/issues/52)) e servida em
      `/publicacoes/{id}/imagem` com a mesma regra de quem vê da publicação; só o título passa a
      ser obrigatório — [spec](specs/2026-10-31-imagem-na-publicacao-design.md), plano em
      [plans/2026-10-31-imagem-na-publicacao.md](plans/2026-10-31-imagem-na-publicacao.md)
- [x] Perfil implícito `tenant-member` ("Todos os membros"): todo membro ativo o tem, sem
      atribuição, e o `intranet-admin` edita as permissões dele na tela de Acesso —
      `Secco.SecureGate.Client` 0.24.0, ADR-0056 da plataforma
      ([secco-platform#51](https://github.com/rafsecco/secco-platform/issues/51))
- [x] Editor do Mural, etapa 1 (2026-11-06): o Toast UI deu lugar ao Tiptap nos dois temas, com
      barra de formatação, tabela, limpeza da colagem do Word (avisa o que não é suportado) e
      Markdown como formato guardado, botão de modo Markdown cru e conversão do Markdown
      colado como texto (inclusive o do VS Code), subitens de lista do Word preservados,
      sublinhado (`++texto++`, `<ins>`), quebra simples do Markdown como espaço, e citação,
      bloco de código e títulos com estilo na leitura. Limites: 20.000 caracteres no corpo e 10.000 células por
      tabela colada. Conteúdo hostil (script, `on*`, `javascript:`, `data:`, mXSS) é provado
      não executar, e a ida e volta do texto é testada — [spec](specs/2026-11-06-editor-do-mural-design.md).
- [x] Editor do Mural, etapa 2 (2026-11-14): imagem no meio do texto, por botão, arrasto, colagem de
      arquivo ou print, `data:` colado e imagens do Word recuperadas do RTF (só PNG e JPEG; a
      quantidade precisa bater com a do HTML, senão todas viram marcador clicável). A imagem
      fica no navegador até o envio e vai no mesmo formulário (até 10, de até 10 MB), sem rota
      de upload nem órfãos; tabela `ImagensNoTexto`, rota `/publicacoes/{id}/imagens/{imagemId}`,
      e o corpo recusa o que não é imagem desta publicação. Pendente: provar a colagem de várias
      imagens com o Word real (os testes usam um RTF fictício) —
      [spec](specs/2026-11-06-editor-do-mural-design.md)

## Fase 2 — Operacional

> Trocada de ordem com o controle de processos em 2026-10-22: os recursos daqui são mais simples e
> não dependem do motor de processos.

- [x] Foto do colaborador no Diretório — upload, recorte e redução pela SDK de imagem
      (`Secco.SDK.Imaging` 0.1.0, [secco-platform#29](https://github.com/rafsecco/secco-platform/issues/29),
      ADR-0042). Variante única de 256 px em WebP, guardada cifrada na pasta lógica
      `diretorio/fotos`; recorte com Cropper.js no tema Vertical. Etapa 6 da
      [spec do Diretório](specs/2026-09-24-diretorio-organizacional-design.md); plano em
      [plans/2026-10-18-foto-do-colaborador.md](plans/2026-10-18-foto-do-colaborador.md)
- [x] Recurso de aviso de vencimento — item de menu `Vencimentos` por setor, com itens
      (`ItemVencimento`: título, data, responsável opcional, antecedências escalonadas em dias),
      telas de lista, detalhe, criar, renovar e encerrar, e histórico de renovações. Quem decide o
      dia do aviso é a Intranet, num worker em processo por tenant; o NotificationHub entrega na
      hora, porque o Hub não tem cancelamento de entrega agendada (renovar ou encerrar um item
      não teria como desfazer um aviso já agendado). Sem `Intranet:Notificacao:HubUrl` não há
      aviso de vencimento. [Spec](specs/2026-10-24-aviso-de-vencimento-design.md); plano em
      [plans/2026-10-24-aviso-de-vencimento.md](plans/2026-10-24-aviso-de-vencimento.md)
- [x] Docker e dados da instalação: `docker compose up` sobe a aplicação em DEV, com documentos, chaves
      do DataProtection e banco em `.dados/`; instância de SQL existente por override; compose de HML/PRD
      em bind mounts e backup e restauração no [guia](guia-de-deploy.md#backup-e-restauração) —
      [ADR-0014](adr/secco-intranet-adrs.md), [spec](specs/2026-11-06-docker-e-dados-design.md), plano em
      [plans/2026-11-06-docker-e-dados.md](plans/2026-11-06-docker-e-dados.md)
- [x] Links do setor — nó `Links` no menu de cada setor (criado junto com o setor), com grupos e
      links que aparecem direto no menu principal; cada link abre na mesma página ou em nova aba
      (`target="_blank" rel="noopener noreferrer"`). Quem escreve no setor gerencia pela tela
      `/{slug}/links`: criar, editar, excluir e reordenar. Migration `ItemMenuNovaAba`.
      [Spec](specs/2026-11-15-links-do-setor-design.md); plano em
      [plans/2026-11-15-links-do-setor.md](plans/2026-11-15-links-do-setor.md)
- [x] Links do menu principal — o `intranet-admin` cadastra links (rótulo, URL local ou `http`/`https`,
      ícone e nova aba) no card **Links** de `/menu`; aparecem no grupo principal para todos, depois
      dos extras, e entram na ordenação. Migration `LinksDoMenuPrincipal`.
      [Spec](specs/2026-11-18-links-do-menu-principal-design.md); plano em
      [plans/2026-11-18-links-do-menu-principal.md](plans/2026-11-18-links-do-menu-principal.md)
- [x] Reserva de sala — salas cadastradas pelo `intranet-admin`, item fixo "Salas" no menu, grade do
      dia, reserva com convidados do Diretório e conflito de horário garantido no banco. Espelhamento
      opcional na agenda do Microsoft 365 (caixa de serviço, Microsoft Graph). Migration
      `SalasEReservas`. [Spec](specs/2026-11-16-reserva-de-sala-design.md); plano em
      [plans/2026-11-16-reserva-de-sala.md](plans/2026-11-16-reserva-de-sala.md)

## Fase 3 — Controle de processos (v1 simples)

- [x] Motor de processos — modelos por setor (`/{slug}/processos`) com etapas, prazo, checklist e
      dependências, casos abertos em `/processos` com cópia do modelo, painel, aviso ao setor quando a
      etapa abre e quando vence (NotificationHub) e contagem no menu principal.
      [Spec](specs/2026-11-28-motor-de-processos-design.md); plano em
      [plans/2026-11-28-motor-de-processos.md](plans/2026-11-28-motor-de-processos.md). As etapas
      paralelas por dependência, previstas na v2 da Fase 5, foram adiantadas para cá; ficam para a v2
      só as condicionais
- [ ] Onboarding de novo colaborador implementado como um processo (caso de teste real) — o motor já
      permite; falta o RH cadastrar o modelo pela tela, sem código
- [x] Notificação ao usuário, ao abrir a intranet, de processos pendentes para ele — a contagem de
      etapas abertas dos setores da pessoa aparece ao lado de "Processos" no menu e o painel lista
      cada uma ([spec](specs/2026-11-28-motor-de-processos-design.md))
- [x] Votação — mais uma ferramenta do dia a dia, parecida com a enquete do WhatsApp: quem escreve
      no setor publica uma pergunta com opções fixas (aberta ou secreta, uma escolha ou várias, com
      prazo) para a empresa, o setor ou setores escolhidos, e cada pessoa vota no Mural; quem organiza
      vê o resultado, encerra e muda o prazo (2026-11-29;
      [spec](specs/2026-11-29-votacao-design.md), [plano](plans/2026-11-29-votacao.md))
- [x] "Acessar como" — o `intranet-admin` vê a intranet com os perfis efetivos de outra pessoa
      (menu, setores, páginas e botões), para conferir permissões sem pedir a senha de ninguém.
      Pré-visualização só leitura, com faixa, expiração de 30 min e trilha de início e fim; o que é
      pessoal do alvo (notificações, pendências) continua sendo de quem vê. Exclusivo do
      `intranet-admin` (ADR-0008). A plataforma decidiu não emitir token de representação
      ([secco-platform#6](https://github.com/rafsecco/secco-platform/issues/6), ADR-0060 dela)
      (2026-12-04; [spec](specs/2026-12-04-acessar-como-design.md),
      [plano](plans/2026-12-04-acessar-como.md))
- [ ] `ItemMenu` além dos setores — a seção Setores do menu principal já vem da árvore de cada
      setor (setor = nível 0, submenus flutuantes, URL `/{setor}/{item}/…` —
      [spec](specs/2026-10-01-menu-principal-arvore-dos-setores-design.md)); falta, se um dia
      fizer sentido, os itens fixos (Mural, Diretório, Inventário, Administração) virarem nós
- [x] Tema próprio isolado (2026-12-04): quem adota cria `src/Secco.Intranet.Themes.<Nome>` e o tema
      entra na Web pelo nome, é conferido pelos testes do contrato e, se o nome configurado não existir,
      a aplicação não sobe ([spec](specs/2026-12-04-tema-proprio-isolado-design.md),
      [plano](plans/2026-12-04-tema-proprio-isolado.md)). Substitui o "Marketplace de temas". Os scripts
      das páginas do core já não dependem de tema
      ([spec](specs/2026-12-04-scripts-de-comportamento-no-core-design.md))

## Fase 4 — Integrações externas

- [ ] Chamados de TI com integração Jira/Zendesk/GitHub/Azure DevOps (conectores
      independentes, priorizar por demanda real)
- [ ] Analytics em cima do LogStream. Depende da trilha de auditoria da Fase 1, que deixou de
      estar bloqueada em 2026-09-05
- [x] Login federado via Microsoft Entra ID por tenant (ADR-0026 da plataforma, já entregue
      lá desde 2026-07-19 — `TenantFederation`, `PUT /api/v1/tenants/{id}/federation`, app
      registration multi-tenant única, transparente para quem é relying party). Consumido
      aqui: aba Federação em `/acesso` (exclusiva do `intranet-admin`) liga/desliga e define o
      directory id do tenant — `Secco.SecureGate.Client` 0.11.0, sem precisar de versão nova.
      `IntranetAuthenticationExtensions` não muda nada: o SecureGate mostra o botão do Entra
      na própria tela de login dele e devolve o mesmo formato de token de sempre. Fora daqui:
      criar a app registration e configurar `SecureGate:EntraId` no host do SecureGate é
      operacional, não é código deste repositório. **Substituído em 2026-10-22:** a aba
      Federação saiu de `/acesso` (ADR-0052 da plataforma) e a federação do tenant passa a ser
      do operador da instalação, no AdminPortal
- [ ] **Identidade corporativa e exposição de rede.** A intranet não deve ser alcançável de
      fora da rede da empresa — a restrição é de rede, não de código, e o produto não a
      implementa sozinho. A aplicação **tem** saída para a internet; o que não deve existir é
      entrada de fora
- [x] Cabeçalhos de segurança HTTP pelo `Secco.SDK.AspNetCore` 0.10.1 (ADR-0057 da plataforma,
      [secco-platform#53](https://github.com/rafsecco/secco-platform/issues/53)): CSP com nonce,
      `nosniff`, `Referrer-Policy`, `Permissions-Policy`, `frame-ancestors` e HSTS, e `form-action`
      com a origem do SecureGate. Para a CSP não abrir exceção, os temas deixaram o script inline
      (`preferencias.js`) e o `style` da cor do setor (classes `sc-hue-{matiz}`); o único `style`
      liberado, por hash, é o valor exato do `asp-validation-summary` (`display:none`); o editor
      Tiptap, que trocou o Toast UI, não precisa de nenhum
- [x] CSP em `Enforce` por padrão (2026-11-02; `Intranet:Csp:Modo=ReportOnly` para investigar).
      Navegando em Enforce só sobrava bloqueada a imagem externa num aviso em Markdown: o Mural
      passou a mostrar só imagem da própria Intranet, e `![](https://...)` vira link para o
      endereço, com a descrição como texto

## Fase 5 — Comunidade (pós-lançamento open source)

- [ ] Publicar tema como pacote (marketplace), se houver demanda: hoje o pacote de contratos cairia no feed privado
- [ ] Motor de processos v2: etapas condicionais (as paralelas por dependência já vieram na Fase 3)
- [ ] Idioma inglês no produto (i18n): hoje toda tela, mensagem e rótulo são só em português.
      Abrir o código não obriga isso agora, mas amplia quem consegue adotar e contribuir depois
      do lançamento open source
- [ ] Automação opcional de clonagem de perfis admin/user por setor, se um caso de uso
      concreto justificar (ver ADR-0001)
- [ ] Pesquisas de clima organizacional, outros extras
- [x] Avaliar trocar o embrulho de chave do `EnvelopeCipher` pelo `ISeccoSecretCipher` do
      `Secco.SDK.EntityFrameworkCore` (2026-11-25): o SDK 0.7.0 cobriu o embrulho e o conteúdo
      (`ISeccoFileCipher`, secco-platform#54), e o `EnvelopeCipher` saiu
- [x] Rotina de troca da chave mestra (2026-11-25). O `migrate` percorre o banco de cada tenant
      e reembrulha com `RewrapKey` as chaves que `IsKeyWrappedWithActiveKey` aponta como antigas,
      nas quatro colunas de chave (documento, imagem de destaque, imagem no texto, foto). É o que
      permite descartar uma chave aposentada
- [ ] Padronizar o separador das tabelas em toda a documentação. Hoje o repositório usa a
      forma compacta (`|---|`) de ponta a ponta, e a regra `MD060` do markdownlint está
      desligada em `.vscode/settings.json` por isso. Se a padronização acontecer, a regra
      volta a ligar no mesmo commit — desligada sem plano, ela vira ruído permanente

---

## Fora de escopo por enquanto

- `Secco.Intranet.Api` separada — decisão de monolito (ADR-0002); só revisitar se um
  front separado (Angular/React/Blazor WASM) virar necessidade real
- Licença: MIT
