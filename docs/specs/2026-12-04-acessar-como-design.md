# "Acessar como" — pré-visualização por perfis — design

**Estado:** entregue em 2026-12-04.

Item ⛔ da Fase 4 do [roadmap](../roadmap.md), destravado pela
[secco-platform#6](https://github.com/rafsecco/secco-platform/issues/6) (ADR-0060 da plataforma,
`Secco.SecureGate.Client` 0.27.0).

## Por quê

O `intranet-admin` cria perfis, distribui permissões e atribui perfis às pessoas, mas não tem como
conferir o resultado do ponto de vista de quem recebeu: que itens de menu aparecem, quais setores,
que páginas abrem e que botões surgem. Hoje a conferência é pedir para a pessoa olhar, ou atribuir o
perfil a si mesmo e lembrar de tirar depois.

A plataforma decidiu (ADR-0060) que não emite token de representação: o "acessar como" é uma
**pré-visualização por perfis feita no portal**. A identidade continua sendo a de quem
pré-visualiza, e os perfis do alvo servem só para avaliar a autorização do que é renderizado.

## Objetivos

- O `intranet-admin`, no detalhe de um usuário em `/acesso`, entra no modo "ver como esta pessoa".
- No modo, a intranet inteira (menu, setores, páginas, botões, conteúdo dos setores) se comporta
  como se comportaria para os perfis efetivos do alvo, inclusive "Todos os membros"
  (`tenant-member`).
- Uma faixa em toda tela diz que o modo está ativo, como quem, até quando, e tem o botão "Sair".
- O modo é só leitura e expira sozinho.
- Início e fim vão para a trilha de auditoria.

## Fora do escopo (decisão do dono do produto, ADR-0060)

- O que é **pessoal** do alvo: notificações, processos e pendências atribuídos só a ele, perfil
  "meu" do Diretório. No modo, essas áreas continuam mostrando os dados de quem pré-visualiza.
- Chamadas a outros produtos (NotificationHub, LogStream, SecureGate) em nome do alvo. Elas seguem
  com as credenciais de sempre (regra 5 da ADR-0060).
- Representação de verdade (agir como a pessoa). Exigiria ADR nova na plataforma.

## O que não pode acontecer

- Quem não é `intranet-admin` iniciar o modo, ou escolher o alvo por cookie, header ou parâmetro a
  cada requisição.
- Qualquer escrita durante o modo, por formulário ou por `GET` com efeito colateral.
- O modo começar sem a trilha de início registrada.
- O modo sobreviver ao prazo, ou a quem pré-visualiza perder o `intranet-admin`.
- Alcançar pessoa de outro tenant.

## Approaches

Avaliadas na conversa de 2026-12-04:

1. **Trocar as claims `role` do usuário da requisição pelos perfis do alvo** (escolhida). Toda a
   autorização da Intranet já sai das claims `role` (resolvidas em permissões pelo SecureGate,
   ADR-0021), do `AcessoAdministrativo` e do `IPermissoesDeSetor`. Trocar as claims num só ponto
   do pipeline faz menu, setores, `ExigePermissao` e o gate do `intranet-admin` se comportarem
   como para o alvo, sem tocar em nenhuma dessas peças.
2. **Parâmetro "perfis a avaliar" passado a cada serviço de autorização.** Mais explícito, mas
   obriga a mexer em todo ponto que decide acesso, e um ponto esquecido mostra o que o alvo não vê.
   Descartada.
3. **Pré-visualização genérica no SDK (`Secco.SDK.RelyingParty`).** A própria ADR-0060 adiou até
   haver um segundo portal. Descartada.

## Desenho

### Estado do modo

Tabela no banco do tenant, `tb_pre_visualizacoes` (entidade `PreVisualizacao`, no Domain), uma
linha por pessoa que pré-visualiza (índice único em quem vê). Colunas:

| Campo | Conteúdo |
|---|---|
| Quem vê | `sub` de quem pré-visualiza |
| Alvo | id do usuário alvo |
| Rótulo do alvo | nome de exibição, ou e-mail quando não há nome |
| Perfis | perfis efetivos do alvo, lidos uma vez no início |
| Aviso da conta | texto quando a conta está desativada, bloqueada ou com vínculo suspenso; vazio quando ativa |
| Início / expira em | instantes UTC; expira 30 min depois do início, sem renovação |

O cookie não carrega nada do modo. Isso atende a regra 3 da ADR-0060 (alvo só no estado do servidor)
e funciona com mais de uma réplica. **Minha decisão:** tabela, e não `IMemoryCache`, porque o guia de
deploy já prevê réplicas.

### Início

`POST /Acesso/PreVisualizar/{id}`, no `AcessoController` (`[SomenteIntranetAdmin]`, antifalsificação).
Botão "Ver como esta pessoa" no detalhe do usuário.

1. Lê o detalhe do usuário pelo `IGestaoDeAcesso` (tenant do portal; pessoa de outro tenant dá
   `404` na plataforma → "usuário não encontrado").
2. Recusa pré-visualizar a si mesmo (não há o que conferir).
3. Perfis = `effectiveRoles` do detalhe (`UsuarioDetalheDto.PerfisEfetivos`). **Minha decisão:**
   SecureGate antigo, sem o campo, cai nos perfis atribuídos, e a faixa não muda por isso.
4. Registra a trilha **fail-closed** (`ITrilhaObrigatoria`): verbo `acesso.pre-visualizacao-iniciar`,
   recurso `acesso`, id do alvo, metadata `{ usuarioId, email, perfis }`. Sem trilha, o modo não
   começa e a tela mostra o erro. É obrigatória porque a pré-visualização dá alcance sem o rastro
   que a atribuição deixaria (ADR-0060, consequências).
5. Grava a linha, substituindo uma anterior de quem vê, e redireciona para o Mural.

### Durante — middleware de pré-visualização

Depois de `UseSeccoTenancy()` (precisa do banco do tenant) e antes de `UseAuthorization()`, sempre
registrado (o ambiente Testing não chama `UseAuthentication`, e os testes usam o middleware de
claims de teste).

1. Usuário não autenticado, ou sem `intranet-admin`: segue sem consultar nada. Quem perdeu o
   `intranet-admin` perde o modo na hora, e a linha órfã é ignorada (e substituída no próximo início).
2. Busca a linha de quem vê (`sub`). Sem linha, segue.
3. Linha vencida: apaga, registra o fim (motivo `expirou`, trilha fail-open) e segue sem o modo.
4. Rota de saída (`POST /PreVisualizacao/Sair`): segue **sem** trocar as claims.
5. Troca o `HttpContext.User`: mesma identidade (`sub`, nome, demais claims), com as claims `role`
   substituídas pelos perfis do alvo. Guarda o estado do modo em `HttpContext.Features` para a faixa.

### Só leitura — filtro global do MVC

Um filtro de autorização global, ordenado antes de todos (antes do antifalsificação e dos gates de
papel), recusa com `403` e uma página do tema ("Pré-visualização é só leitura", com o botão de sair)
quando o modo está ativo e:

- o método não é `GET`/`HEAD` (exceto a saída); ou
- a action está marcada `[BloqueadoNaPreVisualizacao]` (`DocumentosController.Download` e o download
  de anexo do `ProcessosController`); ou
- a action tem a política de exportação (`EnableRateLimiting(PoliticaDeExportacao.Nome)`), o que cobre
  as RCLs sem que elas precisem saber do modo.

Filtro, e não o middleware, para a recusa sair como página do tema. O middleware só barra escrita em
endpoint que não é do MVC (hoje não há nenhum), como segunda linha.

Imagens servidas em linha (Mural, foto do Diretório, imagem no texto) continuam liberadas: são parte
do que o alvo vê.

### Saída

`POST /PreVisualizacao/Sair` (antifalsificação; sem exigir papel, porque as claims do modo não têm
`intranet-admin`). Apaga a linha do próprio `sub` (ninguém encerra o modo de outra pessoa), registra
o fim (motivo `saiu`, fail-open: sair nunca pode falhar por causa da trilha) e volta ao detalhe do
usuário em `/acesso`.

Verbo do fim: `acesso.pre-visualizacao-encerrar`, metadata `{ usuarioId, motivo }`.

### Faixa

View component `PreVisualizacao` no core e markup em cada tema
(`Components/PreVisualizacao/Default.cshtml`), com o model `PreVisualizacaoModel` no projeto de
contratos, como o `Feedback`. Os dois `_Layout` invocam o componente logo depois do `<header>`. Sem o
modo, não renderiza nada.

Conteúdo: "Você está vendo a intranet como **{rótulo}**", os perfis, o aviso da conta quando houver,
"Notificações, pendências e dados de outros sistemas continuam sendo os seus", "até HH:mm" e o botão
"Sair". Estilo de aviso (cor de alerta nos dois modos, claro e escuro), sem script nem estilo inline
(CSP). A documentação de temas (`docs/temas.md`) ganha o parcial no contrato.

## Segurança (ADR-0020)

- **Autoridade:** só `intranet-admin` inicia (gate do controller) e só `intranet-admin` tem o modo
  aplicado (middleware). Quem já pode atribuir qualquer perfil a si não ganha alcance; o que muda é
  o rastro, e por isso a trilha de início é fail-closed.
- **Input externo:** o único input é o id do alvo no início, validado pela plataforma no tenant do
  token. Depois, nada vem do cliente.
- **Escrita:** recusada pelo filtro global antes de qualquer outro filtro, inclusive sem token
  antifalsificação.
- **Tenant:** a linha mora no banco do tenant; a leitura do alvo usa o tenant do portal.
- **Expiração:** absoluta, 30 min, conferida a cada requisição.

## Testes

- Unidade: início (alvo inexistente, si mesmo, trilha recusada não grava, perfis efetivos com
  fallback), saída (só a própria linha, trilha fail-open), troca de claims.
- Integração: `intranet-admin` inicia e passa a ver o menu do alvo (sem "Acesso", com o setor do
  alvo); `POST` qualquer → `403`; download → `403`; saída volta ao normal; linha vencida é ignorada
  e apagada; quem não é `intranet-admin` não inicia nem tem o modo aplicado; faixa presente nos
  dois temas.
- Migration em par (SQL Server e PostgreSQL) com a tabela nova.

## Deixado para quem implementa

Nomes internos, a página de recusa (texto e layout dentro do tema) e a posição exata do botão no
detalhe do usuário.
