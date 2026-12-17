# Changelog

Mudanças que exigem ajuste de quem já roda a Intranet. O formato segue
[Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

### Imagens 0.5.1 da plataforma: webhook de Teams e Slack cifrado

As imagens da plataforma até a 0.4.1 gravavam em claro, no banco do tenant, o endereço do webhook de
Teams e Slack, por onde saem os avisos urgentes. As imagens 0.5.0 corrigem. A
Intranet em si não muda: os clients são os mesmos, sem migration nem configuração nova nela.

O guia passa a pedir as imagens 0.5.1, que trazem também uma correção no envio de logs em lote do
LogStream. Ela não afeta a Intranet, e quem já está nas imagens 0.5.0 só troca a tag.

**Na plataforma, vindo da 0.4.1 ou anterior, antes de trocar as imagens:** definir
`NOTIFICATIONHUB_CHANNELS_KEY` no `.env` dela (`openssl rand -base64 32`). Sem a chave, o NotificationHub não sobe, mesmo para quem não usa Teams nem
Slack. **Depois:** rodar o `migrate` e trocar os webhooks cadastrados, porque os backups antigos continuam
com os endereços em claro. O passo a passo está em "Versão das imagens", no
[guia de deploy](docs/guia-de-deploy.md).

### Testes: um único SQL Server por rodada

Os testes de migration e de concorrência (`BancosDeMigracaoFixture`) subiam um SQL Server próprio, com
outra imagem (`2022-latest`), ao lado do SQL Server do processo de teste. Uma rodada baixava duas
imagens de ~2,2 GB e mantinha dois SQL Servers em memória, e o disco do agente do CI chegava a 96%.
Agora eles usam o SQL Server do processo, ou a instância de `SECCO_TEST_SQLSERVER`, pelo
`SeccoTestSqlServer` do `Secco.SDK.Testing` 0.3.0, e derrubam no fim os databases `migracao_*` que
criaram ([ADR-0021](docs/adr/secco-intranet-adrs.md)). O Postgres continua como estava. O
`Secco.SharedKernel` vai a 0.7.18, sem mudança funcional. Não muda nada para quem roda a Intranet.

## [0.5.2] - 2026-12-10

Correção de segurança da 0.5.1, sem mudança de funcionalidade, de API ou de banco. Leva o .NET a
10.0.16 e os pacotes da plataforma às versões de 2026-12-10, e passa a exigir as imagens 0.4.0 da
plataforma.

**Antes de subir:** atualizar a plataforma para as **imagens 0.4.0** ou mais novas (`SECCO_VERSION=0.4.0`), e construir a imagem da Intranet com `docker build --pull` (ver o [guia de deploy](docs/guia-de-deploy.md)). Não há migration nem mudança de configuração.

### Segurança: .NET 10.0.16 e pacotes da plataforma de 2026-12-10

Os alertas de 2026-12-10 (CVE-2026-128145 e CVE-2026-136581, ambos de negação de serviço) derrubaram o restore: o `Microsoft.Bcl.Cryptography` 10.0.2, que chegava pelo `Microsoft.IdentityModel` do OpenID Connect e do SqlClient, reprovava com `NU1903`, porque o build trata vulnerabilidade como erro.

- **Pacotes da plataforma**, sem mudança de API: `Secco.SharedKernel` 0.7.17, `Secco.SDK.AspNetCore` 0.11.2, `Secco.SDK.ClientCredentials` 0.1.25, `Secco.SDK.Logging` 0.2.1, `Secco.SDK.Testing` 0.2.1, `Secco.SecureGate.Client` 0.27.1 e `Secco.LogStream.Client` 0.5.1. O SDK 0.11.2 declara o `Microsoft.Bcl.Cryptography` 10.0.16, e os demais acompanham a cadeia de versões.
- **.NET:** a família 10.0.15 (EF Core, OpenID Connect, `Microsoft.Extensions.*`, `System.Security.Cryptography.Pkcs` e `Microsoft.AspNetCore.Mvc.Testing`) sobe para a 10.0.16, que os pacotes novos exigem.
- **Imagens da plataforma 0.4.0:** o contrato é o mesmo das 0.3.0, sobre o runtime 10.0.16. As 0.1.0 a 0.3.0 rodam sobre runtime vulnerável à CVE-2026-136581. O AdminPortal 0.4.0 cria, altera e rotaciona os clients de produto do tenant pela tela (seção **Clients**), inclusive o de gestão e o de integração da Intranet.
- **Imagem da Intranet:** a base `aspnet:10.0` já traz o runtime 10.0.16, mas só com `--pull` o build deixa de usar uma base antiga do cache.

## [0.5.1] - 2026-12-04

Correção da 0.5.0, cuja imagem Docker não construía. Nada muda na aplicação, no banco ou na
configuração: o "Antes de subir" é o da 0.5.0. A partir desta versão, o CI constrói a imagem a cada
commit.

### Imagem Docker

- **Correção:** a imagem da 0.5.0 não construía. O `HEALTHCHECK` do `src/Secco.Intranet.Web/Dockerfile` tinha um `\n` literal no lugar da quebra de linha, e o `docker build` parava com `Unknown type "\N" in HEALTHCHECK`. Quem constrói a própria imagem a partir da tag `v0.5.0` precisa desta correção.

## [0.5.0] - 2026-12-04

Quinta versão marcada. Traz o "Acessar como": o `intranet-admin` vê a intranet como os perfis
efetivos de outra pessoa a mostram, só para leitura, com faixa, expiração e trilha. Junto vêm o tema
próprio sem editar o core, os scripts das páginas no core, a correção das cores no modo escuro do
sistema, e o proxy reverso e o healthcheck pelo SDK, que mudam a configuração. As seções listam o que
muda para quem já roda a 0.4.0.

**Antes de subir:**

- Atualizar a plataforma para as **imagens 0.3.0** ou mais novas (`SECCO_VERSION=0.3.0`, pelo [guia de implantação](https://github.com/rafsecco/secco-platform/blob/main/docs/guia-de-implantacao.md) dela). Esta versão usa o `Secco.SecureGate.Client` 0.27.0, e só as imagens 0.3.0 devolvem os perfis efetivos do usuário. Com as 0.2.0, o "Acessar como" fica sem perfis para pré-visualizar, e as permissões efetivas em `/acesso` ficam sem as do perfil "Todos os membros". As imagens 0.3.0 não têm migration nem mudança de configuração.
- Rodar o `migrate` da Intranet, que aplica a migration `PreVisualizacoes`.

### "Acessar como"

Detalhes na [spec](docs/specs/2026-12-04-acessar-como-design.md). Destravado pela [secco-platform#6](https://github.com/rafsecco/secco-platform/issues/6) (ADR-0060 da plataforma).

No detalhe de um usuário em `/acesso`, o `intranet-admin` tem o botão "Ver como esta pessoa". A intranet passa a mostrar menu, setores, páginas e botões como os perfis efetivos daquela pessoa mostram, inclusive "Todos os membros". A identidade continua sendo a de quem vê: notificações, pendências e o que vem de outros sistemas seguem sendo os seus.

- **Só leitura:** com o modo ligado, todo envio de formulário, download de documento ou anexo e exportação é recusado com uma página explicando o modo.
- **Faixa** em todas as telas, nos dois temas, com a pessoa, os perfis, o aviso quando a conta está desativada, bloqueada ou com vínculo suspenso, a hora em que expira e o botão "Sair da pré-visualização". O modo vence sozinho em 30 minutos.
- **Trilha:** o início vai para a trilha de forma obrigatória (sem registro, o modo não começa); o fim, por saída ou expiração, também é registrado.
- **Banco:** migration `PreVisualizacoes` (tabela `tb_pre_visualizacoes`, uma linha por pessoa que está pré-visualizando). Nada vai no cookie.
- **Temas de terceiros:** o contrato ganhou `Components/PreVisualizacao/Default.cshtml` (`PreVisualizacaoModel`), invocado pelo `_Layout` logo depois do cabeçalho ([docs/temas.md](docs/temas.md)). Um tema que não o invoque esconde a faixa.

### Temas

- **Correção:** os badges de estado ("Ativo", "Bloqueado", "Desativado"), o anel da publicação urgente e o ícone dos avisos de sucesso e de erro ficavam com as cores do modo claro quando o modo escuro vinha da preferência do sistema, sem escolha explícita no alternador. Os `--bs-*-subtle` do Bootstrap só trocam com `data-bs-theme="dark"`. Passam a usar os tokens `--sc-sucesso-*`, `--sc-aviso-*` e `--sc-perigo-*` do tema, definidos nos três blocos (claro, escuro do sistema, escuro explícito). **Temas de terceiros** que copiaram o tema padrão têm o mesmo problema e podem seguir o mesmo caminho.

### Tema próprio sem editar o core

Detalhes na [spec](docs/specs/2026-12-04-tema-proprio-isolado-design.md) e na ADR-0020.

- **Quem adota:** para ter um tema próprio, crie `src/Secco.Intranet.Themes.<Nome>` (passo a passo em [docs/temas.md](docs/temas.md)) e configure `Intranet:Theme:Nome=<Nome>`. A Web referencia todo projeto com esse nome por curinga, então o `Secco.Intranet.Web.csproj` não é mais editado e não gera conflito ao puxar uma versão nova. A imagem Docker leva o tema sem mudança.
- **Falha na subida:** `Intranet:Theme:Nome` com tema inexistente, que antes subia quebrado, agora impede a subida, com a lista dos temas encontrados na mensagem. A comparação é exata, inclusive maiúsculas e minúsculas. Nome vazio, que antes deixava as páginas sem tema, passa a valer `Vertical`. O `migrate` não valida o tema.
- **`dotnet test`:** os testes do contrato (classes do core, modo claro e escuro, parciais obrigatórias e renderização de uma página) passam a rodar para todo tema em `src/Secco.Intranet.Themes.*`, não só para os oficiais.

### Scripts das páginas no core

Os scripts das páginas (editor, votação, processos, salas e recorte da foto) passam a vir da Web; os temas ficam só com a aparência (ADR-0019). Tema de terceiro não precisa copiar JavaScript. Quem tem tema próprio que copiou esses scripts pode apagá-los: as views do core já não os procuram no tema. O build do editor e do Cropper agora é `npm --prefix src/Secco.Intranet.Web run build`.

### Proxy reverso e healthcheck pelo SDK

**Quebra de configuração.** A confiança em proxy reverso e o healthcheck do container passam a vir do `Secco.SDK.AspNetCore` 0.11 (ADR-0062 da plataforma), no lugar das versões próprias da Intranet.

- `Secco:ReverseProxy:Habilitado` vira `Secco:ReverseProxy:Enabled`. Ligado, exige `Secco:ReverseProxy:KnownNetworks` com a rede do proxy em CIDR, senão a aplicação não sobe. No mesmo host da plataforma, é a sub-rede da rede `secco` (`SECCO_NETWORK_SUBNET`, padrão `172.30.0.0/24`). Antes, a Intranet aceitava `X-Forwarded-*` de qualquer endereço que a alcançasse; agora só da rede listada e de um salto só.
- A imagem traz o próprio `HEALTHCHECK` (`dotnet Secco.Intranet.Web.dll healthcheck`, que consulta `/health/ready` com `Host: localhost`). O healthcheck em `bash` saiu do compose. Com `AllowedHosts` fixo, inclua `localhost`.
- Pacotes: `Secco.SecureGate.Client` 0.27.0, `Secco.SDK.AspNetCore` 0.11.1 e `Secco.SDK.ClientCredentials` 0.1.24. Com o client novo, as permissões efetivas no detalhe do usuário (`/acesso`) passam a incluir as do perfil "Todos os membros", que antes ficavam de fora.

### Testes

- **Correção:** a suíte completa (`dotnet test`) falhava de vez em quando por timeout ao preparar o banco das fixtures, cada vez num teste diferente. Cada classe de integração subia o próprio SQL Server, e o xUnit roda uma classe por núcleo: numa máquina de 12 núcleos eram 12 SQL Servers, que esgotam um Docker de 10 GB. Com o `Secco.SDK.Testing` 0.2.0, as factories do processo dividem um único SQL Server, e as 4 classes de `BancosDeMigracaoFixture` dividem um par de containers ([ADR-0017](docs/adr/secco-intranet-adrs.md) e [ADR-0018](docs/adr/secco-intranet-adrs.md)). A suíte caiu de ~4 min para ~2 min. Teste novo que crie objeto de servidor (login, credential) precisa de nome com sufixo aleatório, porque o servidor é dividido.

## [0.4.0] - 2026-11-29

Quarta versão marcada. Traz a votação no Mural (aberta ou secreta, uma ou várias escolhas, prazo
opcional, para a empresa, o setor ou setores escolhidos, com um voto por pessoa) e a visibilidade
"setores escolhidos" para todas as publicações. Junto, ajustes que valem para o produto inteiro:
calendário nos campos de data, cadastros em sanfona nas telas do setor e borda visível nas caixas de
marcar. As seções de quebras listam o que muda para quem já roda a 0.3.0.

**Antes de subir:** rodar o `migrate`, que aplica a migration `Votacoes`.

### Votação

Detalhes na [spec](docs/specs/2026-11-29-votacao-design.md).

Quem escreve no setor publica, na aba Avisos, uma publicação do tipo Votação: a pergunta, de 2 a 10 opções, votação aberta (quem organiza vê os nomes) ou secreta (só os números ficam guardados, sem ligação entre pessoa e opção), uma escolha ou várias, e prazo opcional. O público é a empresa, o setor ou setores escolhidos. Cada pessoa vota no cartão do Mural (aba "Votações") ou na página da publicação; na aberta pode trocar o voto até o encerramento, e na secreta o voto não muda. Quem organiza abre o resultado em `/publicacoes/{id}/resultado`, encerra a votação na hora ou muda o prazo.

**Banco:** rodar o `migrate` antes de subir a versão (migration `Votacoes`, gerada em 2026-11-29; tabelas `tb_votacoes`, `tb_opcoes_das_votacoes`, `tb_participacoes_nas_votacoes`, `tb_votos_abertos` e `tb_setor_do_publico`).

**Correção:** as abas do Mural (`sc-tabs`) passam a quebrar linha no celular; com a aba nova, a página rolava na horizontal a 375 px.

**Ajustes depois do primeiro teste:**

- Votar não recarrega mais a página: o `votacao.js` envia o voto em segundo plano e troca só a parte do cartão que muda. Na votação aberta, clicar na opção já vota, sem o botão "Votar"; na secreta, que não deixa trocar, o botão continua. Sem JavaScript, o botão aparece nas duas.
- **Correção:** as barras do resultado apareciam cheias mesmo sem votos. O CSS gerado tinha `width: 40 %`, com espaço, que o navegador descarta.
- O resultado aberto pela aba "Avisos" volta para os Avisos do setor (`?voltar=`, só caminho local); aberto pelo Mural, volta ao Mural. O campo do prazo e o botão "Mudar prazo" ficam no mesmo grupo, alinhados.
- "Publicar aviso" e "Publicar documento" ficam numa sanfona (`<details>`), fechada por padrão e aberta ao editar ou quando o envio volta com erro.
- Campos de data ganham um botão de calendário, que abre o seletor do navegador e preenche o campo no formato configurado (`data-formato`, vindo de `Intranet:Formatos:Cultura`).
- Caixas de marcar e botões de opção têm borda mais escura, visível no tema claro.

### Quebras — Votação

**Enums:** `Visibilidade.SetoresEscolhidos` (valor 2) e `TipoPublicacao.Votacao` (valor 3) são novos. `Documento` não suporta `SetoresEscolhidos` e lança `DomainInvariantException` ao criar ou editar com ele; um `switch` sobre os enums num fork precisa tratar os valores novos.

**Comandos:** `PublicarPublicacaoCommand` e `EditarPublicacaoCommand` ganharam, no fim, os parâmetros opcionais `SetoresDoPublico` (`IReadOnlyList<Guid>?`) e `Votacao` (`DadosDaVotacao?`). Quem os constrói por posição não quebra; quem os desconstrói precisa conferir.

**Construtores:** `PublicarPublicacaoHandler` ganhou `IVotacaoRepository` e `TimeProvider`; `EditarPublicacaoHandler` ganhou `ISetorRepository`, `IVotacaoRepository` e `TimeProvider`; `SetorController` ganhou `SearchSetoresHandler`, `ObterResultadoDaVotacaoHandler` e `EleitorDaRequisicao`. Quem os cria à mão (testes de fork) precisa passar os novos.

**Contratos:** `PublicacaoDto` ganhou as propriedades de inicialização `SetoresDoPublico` e `VotacaoId`; `PublicacaoComSetor` ganhou `SetoresDoPublico` e `VotacaoId` (opcionais, no fim); `IPublicacaoRepository` ganhou `TentarGravarAsync`, que um repositório próprio precisa implementar; `PublicacaoViewModel` ganhou `Votacao` e `PodeOrganizar` (opcionais, no fim).

**Tema próprio (fork):** os temas passam a usar as classes `sc-votacao*` (cartão, formulário e resultado, com as barras em `sc-votacao__barra--N`, passos de 10, sem `style`) e o script `votacao.js` (mostra os campos de votação e a lista de setores conforme o tipo e a visibilidade; sem ele tudo fica visível). Um tema que não as estilize mostra as telas sem estilo. As abas do Mural ganharam `flex-wrap` em `.sc-tabs`. Novos também: `.sc-sanfona` (painéis de cadastro), `.sc-calendario` e o botão de calendário no `theme.js` (campos com `data-formato`), a borda de `.form-check-input` e a parte do cartão `_VotacaoEstado.cshtml`, que o `votacao.js` troca depois do voto.

## [0.3.0] - 2026-11-28

Terceira versão marcada. Traz o motor de processos (modelos por setor com etapas, prazos, itens e
dependências; casos com painel, avisos e contagem no menu), os recursos do setor na edição e a
implantação dos serviços da plataforma pelas imagens publicadas. As seções de quebras listam o que
muda para quem já roda a 0.2.0.

**Antes de subir:** rodar o `migrate`, que aplica a migration `MotorDeProcessos`.

### Recursos do setor na edição

A edição do setor ganha o bloco "Recursos do setor" (Documentos, Avisos, Vencimentos, Links e Processos), como na criação, marcado conforme o que está ligado. Marcar cria o item que falta na raiz do menu do setor ou religa o desligado; desmarcar desliga sem excluir, e o conteúdo volta quando o recurso é religado. Ordem, nome e itens personalizados continuam em "Itens de menu".

**Correção:** o item Processos não aparecia no menu do setor; agora aponta para `/{setor}/processos`.

**Processos:** marcar um item da etapa não recarrega mais a página: o item, quem marcou e o botão "Concluir etapa" se atualizam no lugar (`processos.js` nos dois temas). Sem JavaScript, o formulário de cada item continua funcionando como antes.

### Motor de processos

Detalhes na [spec](docs/specs/2026-11-28-motor-de-processos-design.md).

Cada setor cadastra, em `/{slug}/processos`, os modelos dos seus processos: etapas na ordem, com setor responsável, prazo em dias, instruções em Markdown, checklist e dependências (uma etapa só abre quando todas as que ela depende forem concluídas, então etapas sem dependência entre si correm em paralelo). Qualquer pessoa (ou só o setor dono, por modelo) abre um caso em `/processos`; o caso copia as etapas do modelo, de modo que editar o modelo depois não mexe em caso aberto. Quem escreve no setor responsável marca os itens e conclui a etapa, com comentário e anexos; o caso aceita comentários, anexos e cancelamento com motivo. O setor é avisado, pelo NotificationHub, quando uma etapa abre e quando ela passa do prazo (um worker em processo varre as etapas vencidas). O painel `/processos` lista as etapas dos setores da pessoa, os casos que ela abriu e os modelos que ela pode abrir, e o item "Processos" do menu principal mostra a contagem de etapas abertas. Setor novo pode nascer com o item `Processos` (opção na criação) e o administrador liga nos existentes pela tela do menu do setor.

**Chaves:** `Intranet__Processos__FusoHorario` (padrão `America/Sao_Paulo`, fuso em que os prazos são contados) e `Intranet__Processos__IntervaloEmMinutos` (padrão 60; abaixo de 1 o worker de prazos fica desligado). Ver o [guia de deploy](docs/guia-de-deploy.md).

**Banco:** rodar o `migrate` antes de subir a versão (migration `MotorDeProcessos`, gerada em 2026-11-28; tabelas `tb_modelos_de_processo`, `tb_etapas_do_modelo`, `tb_casos_de_processo`, `tb_etapas_do_caso`, `tb_itens_das_etapas`, `tb_comentarios_dos_casos` e `tb_anexos_dos_casos`).

### Quebras — Motor de processos

**Slug e chave reservados:** o slug `processos` passa a ser reservado, e a chave `processos` também no menu principal. Um setor com esse slug sai do menu até ser renomeado.

**Tipo de item de menu:** `TipoDeItemMenu.Processos` é novo; o item `Processos` de um setor só existe se for ligado (nasce desligado em `CreateSetorCommand.HabilitarProcessos`, parâmetro opcional novo no fim do comando).

**Tema próprio (fork):** os temas passam a usar as classes `sc-processos*` e `sc-nav__contagem` (contador ao lado do item do menu); um tema que não as estilize mostra as telas e o número sem estilo. O `Default.cshtml` de `Components/Navigation` desenha o número quando `NavigationItemModel.Contagem` é maior que zero.

**Contratos de tema:** `NavigationItemModel` ganhou `Contagem` (opcional, último parâmetro) e `NavigationRequest` ganhou `MostrarProcessos` e `ContagemDeProcessos` (opcionais, no fim). Quem constrói esses registros por posição ou implementa o próprio componente de navegação precisa conferir.

**Código:** `TravaDeSala` virou `TravaDeLinha` (mesma trava de linha por `SELECT ... FOR UPDATE`/`UPDLOCK`, agora usada também pelo caso de processo); quem a referenciava num fork precisa trocar o nome.

**Testes:** o `IntranetWebFactory` passa a definir `Intranet:Processos:IntervaloEmMinutos=0` para o worker de prazos não rodar nos testes; testes de fork que usam outra fábrica de host precisam fazer o mesmo.

### Implantação — serviços da plataforma pelas imagens publicadas

- **SecureGate, LogStream, NotificationHub e AdminPortal** passam a vir das imagens públicas da
  plataforma no GHCR (versão 0.2.0 ou mais nova, para a Intranet 0.2.0), pelo [guia de implantação](https://github.com/rafsecco/secco-platform/blob/main/docs/guia-de-implantacao.md)
  dela. Não é mais preciso compilar o monorepo.
- **Mesmo host:** a Intranet entra na rede `secco` da plataforma e usa o proxy dela. O site da Intranet
  vai no `Caddyfile` da plataforma, e o segundo proxy sai do compose. Com a plataforma em outro host, a
  Intranet segue com o proxy próprio.
- **Clients da Intranet no SecureGate:** passam a ser declarados como variáveis na âncora
  `x-securegate-clients` do compose da plataforma (índices 4 e 5), com o
  `SecureGate__PermissionCatalog__Products__0=intranet`, e são aplicados pelo `securegate-migrate`.
- **Client de integração, ação necessária para quem usa LogStream ou NotificationHub:** a trilha de
  auditoria, o log e as notificações saíam com o client de plataforma `intranet`. O token dele não tem
  tenant, e os dois serviços recusavam a chamada. Crie no tenant da Intranet um client **de produto**
  (escopos `logstream` e `notificationhub`) com o perfil `intranet-integracao` e as seis permissões do
  guia, e configure-o em `Secco__LogStream__ClientId`/`ClientSecret` e
  `Secco__NotificationHub__ClientId`/`ClientSecret`. O client `intranet` perde os escopos `logstream` e
  `notificationhub`. O NotificationHub só resolve esse perfil a partir das imagens 0.2.0. Nenhuma linha
  de código da Intranet muda.
- Ver "`docker-compose` de HML e PRD" e "SecureGate: quatro clients e o `migrate`" no
  [guia de deploy](docs/guia-de-deploy.md).

## [0.2.0] - 2026-11-26

Segunda versão marcada. Traz as ferramentas do dia a dia (links do setor, link de chat do Teams no
Diretório, links do menu principal e reserva de sala), os atributos do Entra no Diretório, as datas
dos formulários na cultura configurada, a cifragem dos arquivos pelo SDK da plataforma e a troca da
chave mestra pelo `migrate`. As seções de quebras listam o que muda para quem já roda a 0.1.0.

**Antes de subir:** rodar o `migrate`, que aplica as migrations novas e reembrulha as chaves dos
arquivos.

### Pacotes da plataforma

- `Secco.SharedKernel` 0.7.13 → 0.7.14
- `Secco.SDK.EntityFrameworkCore` 0.6.0 → 0.7.0

### Endereços com caractere de controle

Links do setor e item personalizado do menu passam a recusar endereço com caractere de controle
(tab, quebra de linha) em qualquer posição, como os links do menu principal já faziam. O navegador
descarta esses caracteres, e `/<TAB>/outro.host` passava por caminho local para virar
`//outro.host`, outro domínio. A regra mora num lugar só (`RotaEhValida`). Um link já gravado com
esse caractere segue funcionando até ser editado.

### Cifragem dos arquivos

Detalhes na [spec](docs/specs/2026-11-25-cifragem-de-arquivo-pelo-sdk-design.md) e na ADR-0005.

A cifragem dos arquivos (documentos, imagens do Mural, fotos do Diretório) passa a ser a do
`Secco.SDK.EntityFrameworkCore` (`ISeccoFileCipher`, ADR-0061 da plataforma, secco-platform#54):
formato `SECCOENC` v1, blocos de 64 KiB. O `EnvelopeCipher` próprio saiu. A troca da chave
mestra está na seção "Troca da chave mestra", abaixo.

### Troca da chave mestra

Detalhes na [spec](docs/specs/2026-11-25-troca-da-chave-mestra-design.md) e na ADR-0005.

O `migrate` passa a reembrulhar, em todos os tenants, as chaves dos arquivos (documentos, imagem de
destaque e imagem no texto do Mural, foto do Diretório) embrulhadas por uma chave aposentada para a
chave ativa, logo depois das migrations de cada tenant. Nenhum arquivo é lido nem regravado, só a
coluna da chave, e não há migration de banco. O log traz, por tenant, a tabela, as chaves
reembrulhadas e as "sem chave conhecida", nunca chave nem caminho.

**Falha:** se uma chave de arquivo não abre com nenhuma chave configurada (em geral, uma aposentada
retirada cedo demais), o tenant conta como falho, o `migrate` sai com código 1 e o seed de referência
não roda. Os demais tenants e as outras chaves do tenant são reembrulhados mesmo assim.

**Procedimento:** o guia de deploy ganha a seção "Troca da chave mestra". A aposentada só pode sair da
configuração depois que todos os containers estiverem na configuração nova e um `migrate` terminar
com código 0 sem reembrulhar nenhuma chave em nenhum tenant.

### Quebras — Cifragem dos arquivos

**Arquivos:** os gravados antes, no formato antigo (`SCCOFILE`), não abrem mais. Para limpar, apague
os arquivos e os registros que apontam para eles, ou zere o banco e a pasta de armazenamento de dev.

### Reserva de sala

Detalhes na [spec](docs/specs/2026-11-16-reserva-de-sala-design.md).

O `intranet-admin` cadastra as salas em `/salas/gerenciar`; qualquer pessoa logada vê a ocupação do dia em `/salas`, reserva um horário livre (de 15 em 15 minutos, no mesmo dia) com convidados do Diretório, e acompanha as suas em "Minhas reservas". A Intranet impede duas reservas da mesma sala no mesmo horário, também com gravações simultâneas, e funciona sozinha. O item "Salas" entra no menu principal de toda instalação.

**Espelhamento (opcional):** com `Intranet__Agenda__Provedor=Microsoft`, um processo em segundo plano envia cada reserva à agenda do Microsoft 365 (cria, atualiza e apaga o evento, pelo Microsoft Graph, a partir de uma caixa de serviço). Vazio, que é o padrão, nada sai da Intranet. Reservas anteriores a ligar o espelhamento não são enviadas. Chaves: `Intranet__Agenda__*` e `Intranet__Salas__FusoHorario` (padrão `America/Sao_Paulo`). O passo a passo do administrador do Microsoft 365 está no guia de deploy, seção "Espelhar as reservas no Microsoft 365".

**Banco:** rodar o `migrate` antes de subir a versão (migration `SalasEReservas`, gerada em 2026-11-25, depois da `LinksDoMenuPrincipal`; tabelas `tb_salas`, `tb_reservas`, `tb_convidados_das_reservas` e `tb_exclusoes_de_evento_pendentes`).

### Datas nos formulários

Os campos de data das salas, dos vencimentos e dos avisos do setor deixam de usar o seletor do navegador, que mostra o formato do idioma do navegador (mm/dd/aaaa, AM/PM), e passam a ser texto no padrão da cultura configurada em `Intranet__Formatos__Cultura` (padrão `pt-BR`: dd/mm/aaaa e 24 horas). O formato aaaa-mm-dd continua aceito. Ao digitar, os separadores entram sozinhos (26112030 vira 26/11/2030), por uma máscara gerada da mesma cultura. Data que não pode ser lida volta com o texto digitado e a mensagem do formato esperado. Na reserva de sala, início e fim viram listas de 15 em 15 minutos, a grade mostra o dia por extenso, o formulário mostra a capacidade da sala com aviso quando os participantes passam dela, e o `intranet-admin` ganha o atalho "Gerenciar salas".

**Correção:** a aplicação não subia em Development sem provedor de agenda configurado (o processamento do espelhamento era registrado sem a agenda).

### Quebras — Datas nos formulários

**Integração por formulário:** quem envia datas aos formulários sem passar pela tela precisa usar dd/mm/aaaa (data e hora: dd/mm/aaaa hh:mm) ou o ISO aaaa-mm-dd(Thh:mm). Outros formatos que o leitor padrão aceitava, como mm/dd/aaaa, deixam de valer.

**Tema próprio (fork):** os campos `Form.DataVencimento`, `novaData`, `Form.PublicadoEm` e `Form.ExpiraEm` são texto, sem `type="date"`/`datetime-local`; script de tema que dependa do seletor nativo precisa ser revisto. `_ViewImports` passa a injetar `FormatoDeDatas` como `Formato`.

### Quebras — Reserva de sala

**Setores:** o slug `salas` passa a ser reservado. Um setor com esse slug sai do menu até ser renomeado.

**Menu principal:** a chave `salas` fica reservada para o item fixo; item de extensão (RCL) com essa chave deixa de aparecer, com aviso no log.

**Tema próprio (fork):** a grade usa classes `sc-salas` novas no CSS do tema e um `salas.js`. Tema que não as tenha mostra a grade sem o desenho.

**Código que chama a navegação:** `IntranetNavigation.PrincipalNaOrdemPadrao` e `NavigationRequest` ganharam o parâmetro `MostrarSalas`, antes de `LinksDoMenu` no `NavigationRequest`; chamada posicional precisa ser ajustada.

### Links do menu principal

Detalhes na [spec](docs/specs/2026-11-18-links-do-menu-principal-design.md) e na ADR-0016.

O `intranet-admin` cadastra, edita e exclui links no card **Links** de `/menu`; eles aparecem no
grupo principal do menu para todos, depois dos extras, e entram na ordenação.

**Banco:** rodar o `migrate` antes de subir a versão (migration `LinksDoMenuPrincipal`, tabela
`tb_links_do_menu_principal`).

**Extensões (RCL):** item de menu principal cuja chave comece com `link-` deixa de aparecer, com
aviso no log; troque a chave.

### Atributos do Entra no Diretório

Detalhes na [spec](docs/specs/2026-11-17-atributos-do-entra-no-diretorio-design.md) e na ADR-0015.

**Dependências:** `Secco.SecureGate.Client` 0.26.0, `Secco.SharedKernel` 0.7.13,
`Secco.SDK.AspNetCore` 0.10.3 e `Secco.SDK.ClientCredentials` 0.1.23.

**SecureGate:** o Diretório passa a ler as pessoas com o escopo `directory:read` do client de gestão
(`Secco:SecureGate:TenantManagement`), que o guia de deploy já mandava conceder. Sem ele, nada
quebra: o Diretório volta à leitura de antes, sem os atributos do Entra, e avisa no log. Para ter os
atributos, o SecureGate precisa da versão com a ADR-0059 e do `User.Read.All` concedido no Entra
(ver o README do SecureGate).

**Comportamento:** cargo, setor e gestor que vêm do Entra ficam só leitura na edição da pessoa e são
ignorados (com aviso na linha) na importação por CSV. Os valores manuais guardados não são apagados.

**Tema próprio (fork):** `PessoaDto` ganhou `Telefone`, `CargoDoEntra`, `SetorDoEntra` e
`GestorDoEntra` (opcionais, no fim); `LinhaDoRelatorio` ganhou `Aviso`.

### Quebras — Link de chat no Diretório

Detalhes na [spec do link de chat](docs/specs/2026-11-16-chat-no-diretorio-design.md).

**Tema próprio (fork):**

- `NoOrganogramaModel` ganhou o parâmetro opcional `ChatUrl`, e o cartão do Organograma ganhou a
  classe `sc-org__chat`. Tema que não desenha o botão continua funcionando, só não o mostra no
  Organograma.

### Quebras — Links do setor

Detalhes na [spec dos links do setor](docs/specs/2026-11-15-links-do-setor-design.md).

**Banco:**

- A migration `ItemMenuNovaAba` acrescenta a coluna `fl_nova_aba` à tabela `tb_itens_menu`. Rode o
  `migrate` antes de subir a versão nova.

**Tema próprio (fork):**

- `NavigationItemModel` ganhou o parâmetro `NovaAba`. Quando for verdadeiro, o tema precisa escrever
  `target="_blank" rel="noopener noreferrer"` no link do menu; sem isso tudo abre na mesma página.

## [0.1.0] - 2026-11-15

Primeira versão marcada. As seções abaixo listam o que muda para quem já rodava a Intranet a partir
da `main`.

### Quebras — Docker e dados da instalação

Detalhes no [guia de deploy](docs/guia-de-deploy.md), no [README](README.md) e na
[ADR-0014](docs/adr/secco-intranet-adrs.md).

**Desenvolvimento:**

- `docker compose up -d` passa a construir a imagem e subir a aplicação, e exige `NUGET_PAT` no
  `.env` (token classic do GitHub com `read:packages`). Para subir só o SQL, use
  `docker compose up -d sqlserver-init`; os scripts `dev.ps1` e `dev.sh` já fazem isso.
- O banco de DEV sai do volume `mssql-data` e passa para `.dados/sql`: o banco recomeça vazio, e o
  volume antigo fica órfão (`docker volume rm <projeto>_mssql-data` para apagá-lo).
- O banco e o login de DEV passam a ser `intranet_alfa` e `intranet_alfa_app`: troque os dois nomes
  na connection string do `.env`.
- Os documentos de DEV saem de `bin/.../documentos` e passam para `.dados/documentos`. Os antigos
  não são migrados.
- A aplicação em container responde só em `127.0.0.1:8080`, porque em Development sem SecureGate ela
  roda em modo aberto.

**Imagem e HML/PRD:**

- Dentro da imagem, `/var/lib/secco-intranet` passa a ser `/var/lib/intranet`. Mounts e variáveis
  que apontem para o caminho antigo precisam mudar.
- Serviço e imagem `secco-intranet-web` passam a ser `intranet-web`, inclusive no `reverse_proxy` do
  proxy e nos comandos de deploy.
- O compose do guia troca os volumes nomeados por pastas do host em `${INTRANET_DADOS:-/srv/intranet}`.
  Quem seguiu o exemplo anterior copia os documentos do volume para a pasta nova antes de subir:

  ```bash
  sudo install -d -o 1654 -g 1654 -m 0700 /srv/intranet/documentos /srv/intranet/chaves
  docker run --rm -v <projeto>_documentos:/de -v /srv/intranet/documentos:/para busybox \
    sh -c 'cp -a /de/. /para/ && chown -R 1654:1654 /para'
  ```

- O exemplo anterior do guia não configurava o tenant: o Compose não interpola chave de mapa, e
  `Secco__Tenancy__Tenants__${TENANT_ID}__ConnectionString` saía com o nome literal. O compose novo usa
  a sintaxe de lista.
- As chaves do DataProtection passam a ficar em `/var/lib/intranet/chaves`, com nome de aplicação
  fixo. Na primeira subida com a versão nova, todos entram de novo uma vez.
- O log chega ao LogStream com `ServiceName` `intranet`: filtro ou painel que use `secco-intranet`
  precisa mudar.

### Quebras — Editor do Mural

O Toast UI deu lugar ao Tiptap. Detalhes na
[spec do editor](docs/specs/2026-11-06-editor-do-mural-design.md).

**Banco:**

- A migration `AumentarCorpoDaPublicacao` leva `ds_corpo` a `nvarchar(max)` no SQL Server e a
  `character varying(20000)` no PostgreSQL. Rode o `migrate` antes de subir a versão nova.

- A migration `ImagensNoTexto` cria a tabela das imagens do texto dos avisos. Rode o `migrate` antes
  de subir a versão nova.

**Avisos existentes:**

- O corpo passa a aceitar até 20.000 caracteres, e tabela acima de 10.000 células estimadas é recusada
  ao publicar e ao editar.
- Aviso com tachado (`~~...~~`) perde esse elemento quando é reaberto e salvo no editor visual. O
  texto guardado não muda até alguém salvá-lo. Imagem no texto (`![](...)`) com endereço externo
  vira marcador de imagem pendente, que a pessoa troca enviando o arquivo.

**Tema próprio (fork):**

- Saíram `vendor/js/toastui-editor.js`, `vendor/js/i18n/pt-br.js`,
  `vendor/css/toastui-editor.css`, `vendor/css/toastui-editor-dark.css` e a classe `.sc-legenda`.
- O editor passa a ser `vendor/js/editor-tiptap.js`, com o global `seccoEditor`, mais
  `wwwroot/js/editor.js`. A view de avisos continua carregando os dois do tema Vertical.
- O CSS do editor fica em cada tema: copie para o seu tema o bloco `.sc-editor` e as regras de tabela
  de `.sc-card__body` do `_components.scss` do Vertical. Sem esse bloco, o editor sobe sem estilo,
  porque o Tiptap não injeta CSS para não violar a CSP.
- O bloco `.sc-editor` ganhou as regras do marcador de imagem pendente (`sc-editor__pendente`) e da
  imagem selecionada no texto: o tema de fork precisa copiá-las também.

**CSP:**

- `EstilosDeTerceirosPermitidos` fica só com `display:none`. Saíram `display: none`,
  `display: block` e `null`, que existiam pelo Toast UI. Código de fork que escreva esses valores em
  `style` passa a ser bloqueado.
