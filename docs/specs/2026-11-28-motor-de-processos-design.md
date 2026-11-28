# Motor de processos — design

**Estado:** aprovado em 2026-11-28; aguardando implementação.

Terceiro dos três projetos que saíram do item "Ferramentas do dia a dia" do [roadmap](../roadmap.md), depois de [Links do setor](2026-11-15-links-do-setor-design.md) e [Reserva de sala](2026-11-16-reserva-de-sala-design.md). Abre a Fase 3 do roadmap ("Controle de processos").

## Por quê

Os processos da empresa (o onboarding de um colaborador novo é o primeiro caso real) vivem hoje na cabeça de quem os conhece. O objetivo é padronizar: escrever cada processo uma vez, com as etapas, quem responde por cada uma e o que cada uma exige, e fazer cada ocorrência seguir esse caminho. Os problemas a resolver, todos:

- **Esquecimento:** a etapa tem dono, e o dono é avisado quando ela abre.
- **Atraso:** a etapa tem prazo, e fica visível (e avisada) quando passa dele.
- **Visão:** dá para ver em que pé cada caso está e com quem.
- **Documentação:** o processo fica escrito, e cada caso guarda o que foi feito, por quem e quando.

## Conceitos

- **Modelo de processo** ("Onboarding de colaborador"): pertence a um setor, o **setor dono**. Tem etapas.
- **Etapa do modelo:** setor responsável, prazo, instruções, lista de itens a marcar e as etapas de que depende.
- **Caso** ("Onboarding da Maria Souza"): uma ocorrência de um modelo. Ao abrir, recebe uma cópia das etapas do modelo e passa a seguir só essa cópia.

## Objetivos

- Quem tem escrita no setor dono escreve, altera e desativa os modelos do setor.
- Quem pode (por modelo) abre um caso; as etapas abrem conforme as dependências se cumprem.
- Quem tem escrita no setor responsável marca os itens e conclui a etapa, com comentário e anexos.
- Cada pessoa vê, num lugar só, o que está com os setores dela, o que está atrasado e os casos que abriu.
- Avisos pelo sino quando uma etapa abre, quando passa do prazo e quando o caso termina.

## Fora do escopo

- Condições ("se for gerente, pula a etapa 3").
- Formulários com campos próprios por etapa (entram depois, por cima da lista de itens).
- Pessoa como responsável de etapa: pessoa fixa no modelo, pessoa indicada no caso, "assumir a etapa", e o gestor da pessoa do caso.
- Campos próprios por modelo na abertura do caso.
- Reabrir etapa concluída ou caso terminado.
- Versões do modelo (histórico de alterações, rascunho e publicação).
- Relatórios (tempo médio por etapa, gargalos).
- Registro dos passos no LogStream (`LogProcess`, reservado pela ADR a este motor): o histórico desta versão fica no banco da intranet; o espelho no LogStream é etapa seguinte.
- Aviso por e-mail ou canal corporativo: só o sino.

## O que não pode acontecer

- Um caso aberto mudar porque o modelo foi alterado.
- Uma etapa abrir antes de todas as etapas de que depende estarem concluídas.
- Um ciclo de dependências travar um caso para sempre.
- Alguém fora dos setores envolvidos, e que não abriu o caso, ver o caso, os comentários ou os anexos.
- Duas pessoas concluírem a mesma etapa, ou abrirem a mesma etapa seguinte duas vezes, gravando ao mesmo tempo.
- A falta do NotificationHub impedir abrir caso ou concluir etapa.

## Abordagens

1. **Cópia do modelo no caso (escolhida).** Ao abrir, o caso recebe uma cópia das etapas (setor, prazo, instruções, itens, dependências). Editar o modelo é livre e nunca mexe em caso aberto; cada caso é completo sozinho, bom para a documentação. Custa repetir o texto das etapas em cada caso, o que é pouco espaço.
2. **Modelo com versões.** Cada alteração gera uma versão congelada e o caso aponta para a versão. Nada se repete e há histórico de versões, mas exige a regra "versão em uso não muda" e telas de versão, rascunho e publicação, que pesam agora e não entregam nada pedido. Pode entrar depois por cima da 1.
3. **Biblioteca pronta de fluxo (Elsa Workflows, Workflow Core).** Traz editor visual e condições, mas tem banco e modelo próprios, fora da convenção de nomes e do banco por tenant. Custa mais encaixar do que escrever um fluxo com dependências.

**Plataforma:** um motor de processos poderia servir a outros produtos da Secco Platform. Hoje só a intranet precisa dele, e o roadmap o põe aqui; nasce na intranet, separado do resto, sem issue na plataforma por enquanto.

## Regras

### Modelo

| Assunto | Regra |
|---|---|
| Quem escreve | Quem tem escrita no setor dono (e o `intranet-admin`) |
| Campos | Nome (obrigatório, até 120, único no setor), descrição (até 1000), ativo, e **quem pode abrir caso**: só o setor dono ou qualquer pessoa logada |
| Etapas | De 1 a 30 por modelo, numa ordem |
| Etapa | Nome (obrigatório, até 120), setor responsável (qualquer setor ativo), prazo em dias (1 a 365), instruções (até 4000, Markdown como no Mural), itens (0 a 20, cada um até 200), dependências |
| Dependências | Só de etapas anteriores na ordem, o que impede ciclo. Etapa nova nasce dependendo da anterior; a primeira, de nenhuma |
| Reordenar ou excluir etapa | Dependência que deixaria de apontar para trás é retirada, com aviso na tela |
| Modelo inativo | Não aparece para abrir caso; casos abertos seguem |
| Excluir modelo | Só sem nenhum caso; com casos, desativar |
| Alterar modelo | Não mexe em caso aberto |

### Caso

| Assunto | Regra |
|---|---|
| Quem abre | Conforme o modelo: quem tem escrita no setor dono, ou qualquer pessoa logada |
| Campos | Título (obrigatório, até 200), descrição (até 4000), anexos |
| Ao abrir | Copia as etapas do modelo; abre as que não têm dependência e avisa os setores delas |
| Etapa | Estados: **aguardando** (dependências não concluídas), **aberta**, **concluída**, **cancelada** (o caso foi cancelado). "Atrasada" é aberta com o prazo vencido |
| Prazo | Dias corridos a partir da abertura da etapa; vence no fim do último dia, no fuso da instalação |
| Itens | Quem tem escrita no setor responsável marca e desmarca cada item de uma etapa aberta; cada marca guarda quem e quando |
| Concluir etapa | Mesmo público; exige todos os itens marcados; comentário (até 4000) e anexos opcionais; guarda quem e quando |
| Depois de concluir | Abre cada etapa aguardando cujas dependências ficaram todas concluídas e avisa os setores delas |
| Fim do caso | Todas as etapas concluídas: o caso termina e quem abriu é avisado |
| Cancelar | Quem abriu, ou quem tem escrita no setor dono; motivo obrigatório (até 1000); etapas não concluídas viram canceladas |
| Comentário no caso | Quem vê o caso pode comentar a qualquer momento (até 4000), fora da conclusão de etapa |
| Quem vê | Quem abriu; quem tem escrita no setor dono; quem tem escrita em algum setor responsável por etapa do caso; o `intranet-admin`. Para os demais, 404 |
| Concorrência | Concluir, marcar item e cancelar travam o caso no banco, como a reserva trava a sala; a segunda gravação vê o estado novo e recusa o que não vale mais |

### Decididos na escrita da spec (a confirmar)

| Assunto | Regra |
|---|---|
| `intranet-admin` | Faz tudo o que o setor dono e os setores responsáveis fazem, em qualquer caso. Cobre etapa de setor que foi desativado com o caso aberto |
| Leitura do setor | Quem só lê o setor vê a lista de modelos dele (sem editar) e pode abrir caso dos modelos abertos a qualquer pessoa |
| Vencimento | Etapa aberta em 28/11 com prazo de 3 dias vence no fim de 01/12 |
| Histórico imutável | Comentários e anexos não são editados nem apagados; caso não é excluído |
| Link do aviso | Leva à página do caso |

### Anexos

Guardados cifrados pelo mesmo armazenamento dos documentos (`IArquivoStore`, com a cifragem do SDK), com o mesmo limite de tamanho por arquivo dos documentos. Baixar exige ver o caso.

### Avisos (sino)

| Quando | Para quem |
|---|---|
| Etapa abre | Quem tem escrita no setor responsável |
| Etapa passa do prazo | Os mesmos, uma vez por etapa |
| Caso termina ou é cancelado | Quem abriu |

Sem `Intranet:Notificacao:HubUrl` não há aviso; o resto funciona. A falha no envio não desfaz a gravação, como no Mural. Um processo em segundo plano por tenant, no molde do de vencimentos, encontra as etapas que passaram do prazo e manda o aviso, guardando que já avisou.

## Como fica para quem usa

**No menu do setor:** recurso "Processos" (tipo novo de item de menu, como Documentos e Vencimentos), com os modelos do setor. Quem tem escrita vê "Novo modelo" e edita; o cadastro de setor ganha a caixa "Processos", marcada por padrão.

**Na raiz do menu:** item fixo "Processos", depois de Salas, para qualquer pessoa logada, com o número de etapas abertas dos setores da pessoa. A página `/processos` tem três listas:

```
Processos
┌ Com os meus setores (3)                          ┐
│ ● ATRASADA  Notebook — Onboarding da Maria   TI  2 dias │
│   E-mail e acessos — Onboarding da Maria      TI  vence hoje │
│   Conferir contrato — Admissão do João        RH  3 dias │
└────────────────────────────────────────────────────┘
┌ Que eu abri ┐  Onboarding da Maria — 2 de 5 etapas
┌ Abrir um caso ┐  Onboarding de colaborador (RH)  [Abrir]
```

**Página do caso** (`/processos/casos/{id}`): título, quem abriu, estado, e as etapas na ordem, cada uma com setor, prazo, estado, instruções, itens, comentário de conclusão e anexos. A etapa aberta mostra os itens para marcar e o botão "Concluir etapa" para quem pode. Embaixo, os comentários do caso e o histórico (abertura, cada conclusão, cancelamento).

**Editor do modelo:** formulário do modelo e lista das etapas na ordem, cada uma com subir e descer, editar e excluir. No formulário da etapa, as dependências são caixas de marcar com as etapas anteriores. Funciona sem JavaScript.

## Como é construído

- **Domain:** `ModeloDeProcesso` e `EtapaDoModelo`; `CasoDeProcesso`, `EtapaDoCaso`, `ItemDaEtapa`, comentários e anexos do caso. A regra de abrir etapas (dependências todas concluídas) e de terminar o caso fica no `CasoDeProcesso`.
- **Application:** casos de uso de modelo, caso, item, conclusão, cancelamento e comentário; o processamento de prazos vencidos; consulta "com os meus setores" por setores com escrita do usuário.
- **Infrastructure:** tabelas novas com migration em par (SQL Server e PostgreSQL), nomes pela convenção da ADR-0017; a trava do caso no padrão da trava da sala; o processo em segundo plano por tenant.
- **Web:** item de menu do setor, item fixo da raiz, telas. Sem estilo ou script embutido (CSP em Enforce); classes novas do tema para a página do caso e a lista de pendências, nos dois temas.
- **Permissões:** "escrita no setor" usa a mesma regra dos outros recursos do setor (`AcessoAoRecursoDoSetor`); os destinatários dos avisos são os usuários com essa escrita.

## Quebras a registrar no CHANGELOG

- Migration nova.
- Tipo novo de item de menu do setor (`Processos`); setores existentes ganham o recurso pela tela de menu do setor.
- Slug `processos` reservado; chave `processos` reservada no menu principal.
- Classes novas no CSS do tema.

## Testes

- **Unidade:** abertura de etapas por dependência (fila, paralelo, a etapa 5 dependendo da 2 e da 4), fim do caso, cancelamento, prazo e atraso no fuso, validações do modelo (ciclo impossível, reordenar retirando dependência inválida, limites), quem pode abrir, ver, marcar e concluir.
- **Integração, nos dois bancos:** duas conclusões simultâneas da mesma etapa, só uma entra, e a etapa seguinte abre uma vez; cópia do modelo no caso (alterar o modelo não muda o caso); telas e 404 para quem não vê; anexos cifrados e download autorizado; avisos com Hub falso; processo de prazos com dois tenants.
- **Tela (opt-in):** caso de ponta a ponta nos dois temas (abrir, marcar, concluir, ver a próxima etapa abrir), editor do modelo sem JavaScript, celular sem rolagem horizontal, sem violação de CSP.
