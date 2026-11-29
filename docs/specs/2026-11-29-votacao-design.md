# Votação — design

**Estado:** aprovado em 2026-11-29; aguardando implementação.

Mais uma ferramenta do dia a dia, prevista no [roadmap](../roadmap.md) (Fase 3).

## Por quê

Hoje as perguntas rápidas para a empresa ou para alguns setores são feitas em enquete de grupo de WhatsApp, sem garantia de um voto por pessoa e fora do canal oficial. A intranet passa a ter votação parecida com a do WhatsApp: alguém faz uma pergunta com opções fixas, cada pessoa logada vota uma vez, e o resultado fica com quem organizou.

## Objetivos

- Quem tem escrita num setor abre uma votação pela aba "Avisos" do setor, como já publica avisos.
- A votação vai para a empresa toda, para o próprio setor ou para alguns setores escolhidos, e aparece no Mural só para quem pode votar nela.
- Dois tipos, escolhidos por quem organiza:
  - **Aberta** (a "simples"): quem já votou vê a quantidade por opção e pode trocar o voto até o encerramento; quem organiza vê a quantidade e quem votou em quê.
  - **Secreta:** quem vota não vê quantidades; quem organiza vê só a quantidade por opção. Ninguém, nem quem acessa o banco, descobre em que alguém votou.
- Uma escolha por padrão; quem organiza pode permitir mais de uma.
- Prazo opcional; quem organiza pode encerrar a qualquer momento.

## Fora do escopo

- Lembrete perto do prazo.
- Cobrar quem não votou (lista de quem ainda não votou).
- Opção "outro" com texto livre, ranking de opções, votação com peso.
- Votar sem login, ou de fora da intranet.
- Divulgar automaticamente o resultado da secreta depois do encerramento.

## O que não pode acontecer

- Uma pessoa votar duas vezes na mesma votação, também com dois cliques ou duas abas ao mesmo tempo.
- Alguém descobrir o voto de outra pessoa numa votação secreta: nem pelas telas, nem pela trilha de auditoria, nem pelos logs, nem pelo banco.
- Alguém fora do público escolhido ver a votação no Mural ou conseguir votar nela, inclusive mandando o formulário direto.
- Votar depois do encerramento.
- A pergunta ou as opções mudarem depois que alguém já votou.

## Abordagens

1. **Tipo novo de publicação do Mural (escolhida).** "Votação" entra ao lado de Aviso, Evento e Notícia, criada na aba "Avisos" do setor. A publicação continua cuidando do que já faz (aparecer no Mural com ordem e paginação, filtro por tipo, urgência, aviso no sino, agendamento de entrada no ar); a parte da votação (opções, tipo, escolha múltipla, prazo, participações e votos) fica à parte, presa à publicação. A visibilidade da publicação ganha "setores escolhidos". Custa mexer na visibilidade, que vale para todos os tipos — e por isso um aviso comum também passa a poder ir para alguns setores.
2. **Recurso separado com cartão próprio no Mural.** Não toca na publicação, mas o Mural teria de juntar duas listas com paginação, e aviso no sino, filtro e urgência seriam refeitos.
3. **Página própria fora do Mural.** Descartada: a votação precisa aparecer no Mural.

## Regras

### Visibilidade (vale para todos os tipos de publicação)

| Opção | Quem vê no Mural |
|---|---|
| Só o setor (hoje) | Quem tem leitura no setor dono |
| Empresa toda (hoje) | Todos |
| **Setores escolhidos (nova)** | Quem tem leitura em pelo menos um dos setores escolhidos (de 1 a 50 setores ativos). O setor dono só entra se for escolhido |

O aviso no sino segue a mesma regra de público, como já acontece com as outras duas opções. Quem tem escrita no setor dono vê e administra a publicação pela aba "Avisos", esteja ou não no público.

### Votação

| Assunto | Regra |
|---|---|
| Pergunta | O título da publicação (obrigatório). O corpo, opcional, explica a votação |
| Opções | De 2 a 10, cada uma até 200 caracteres, sem repetir (sem diferenciar maiúsculas) |
| Tipo | Aberta (padrão) ou secreta; não muda depois de criada |
| Escolha múltipla | Desligada por padrão; ligada, a pessoa marca quantas quiser, pelo menos uma; não muda depois do primeiro voto |
| Prazo | Opcional (data e hora no formato da instalação); deve ser no futuro; pode ser mudado a qualquer momento antes do encerramento |
| Encerrar | Quem organiza encerra a qualquer momento; com prazo, encerra sozinha no prazo |
| Quem vota | Quem vê a publicação no Mural, enquanto ela está no ar e a votação não está encerrada |
| Trocar o voto | Só na aberta, até o encerramento |
| Mudar pergunta ou opções | Só antes do primeiro voto |
| Arquivar | Como hoje: tira do Mural. A votação some do Mural, mas votos e resultado continuam na tela de resultado |
| Quem organiza | Quem tem escrita no setor dono, e o `intranet-admin` |

### Decididos na escrita da spec (a confirmar)

| Assunto | Regra |
|---|---|
| Setor dono no público | Não entra sozinho em "setores escolhidos": um setor pode abrir uma votação só para outros (o RH perguntando à TI). Quem organiza administra pela aba "Avisos" mesmo fora do público |
| Excluir | Em vez do "excluir só antes do primeiro voto" combinado, vale o "Arquivar" que as publicações já têm: tira do Mural a qualquer momento e guarda votos e resultado. Assim nenhum resultado se perde por engano |
| Quantidades na aberta | Aparecem para quem já votou e, depois do encerramento, para todos do público — como a enquete do WhatsApp, quem ainda não votou não é influenciado |
| Encerramento no prazo | Calculado na hora (prazo vencido = encerrada), sem processo em segundo plano |
| Limite de setores | Até 50 setores escolhidos por publicação |

### Sigilo da secreta

Para impedir o segundo voto, a intranet guarda **que** a pessoa votou, separado **do que** ela votou:

- uma participação (votação, pessoa, momento), única por pessoa;
- um contador por opção, somado no mesmo momento.

Nada liga a participação à opção. A trilha de auditoria registra só "votou na votação X", nunca a opção; os logs também não. Limite conhecido: quem observar o banco em tempo real, no instante do voto, poderia correlacionar a participação nova com o contador que mudou; o design não protege contra quem tem acesso de administrador ao servidor durante a votação.

Na aberta, cada voto guarda a pessoa (id e nome copiado) e as opções, para mostrar quem votou em quê e permitir trocar.

### Concorrência

O voto trava a votação no banco (a mesma `TravaDeLinha` das salas e dos processos) e a participação tem índice único por pessoa: dois envios ao mesmo tempo resultam num voto só, e o segundo vê "Você já votou".

## Como fica para quem usa

**Criar (aba "Avisos" do setor):** no formulário de publicação, o tipo "Votação" mostra os campos da votação: opções (uma por linha), "Votação secreta", "Permitir mais de uma escolha" e "Encerra em". A visibilidade ganha "Setores escolhidos", com a lista de setores para marcar. Sem JavaScript tudo aparece e funciona; com JavaScript os campos da votação só aparecem quando o tipo é Votação.

**No Mural:**

```
┌──────────────────────────────────────────────────────────┐
│ VOTAÇÃO · Secreta                 Recursos Humanos       │
│ Qual o melhor dia para a reunião geral?                  │
│ Encerra em 05/12 às 18:00 · 23 votos                     │
│                                                          │
│ ( ) Segunda    ( ) Quarta    ( ) Sexta                   │
│ [Votar]                                                  │
└──────────────────────────────────────────────────────────┘
```

- Etiqueta "Votação · Aberta" ou "Votação · Secreta", e na tela de votar a frase: "Quem organiza vê o seu voto, e você pode trocá-lo até o encerramento." ou "Ninguém vai saber em quem você votou, e o voto não pode ser trocado."
- O número de pessoas que já votaram aparece nos dois tipos.
- Depois de votar: na aberta, a quantidade por opção e "Trocar voto"; na secreta, "Seu voto foi registrado".
- Encerrada: na aberta, todos que podem ver veem o resultado final; na secreta, "Votação encerrada", sem números.
- Filtro do Mural ganha "Votações".

**Resultado (para quem organiza)**, a partir da aba "Avisos": quantidade por opção e total de participantes; na aberta, também quem votou em quê. Ali ficam "Encerrar agora" e a mudança de prazo.

**Aviso no sino:** ao entrar no ar, como as outras publicações, para o público da votação; a urgência decide os canais, como hoje.

## Como é construído

- **Domain:** a publicação ganha a visibilidade "setores escolhidos" com a lista de setores; nova `Votacao` presa à publicação (opções, tipo, escolha múltipla, prazo, encerramento), `ParticipacaoNaVotacao`, contador por opção e `VotoAberto` (só na aberta).
- **Application:** criar e editar publicação aceitam o tipo Votação e a visibilidade nova; votar, trocar voto, encerrar, mudar prazo, resultado; o filtro do Mural e o público do aviso passam a considerar os setores escolhidos.
- **Infrastructure:** tabelas novas com migration em par; o filtro do Mural no repositório.
- **Web:** campos novos no formulário da aba Avisos, cartão de votação no Mural nos dois temas, tela de resultado. Sem estilo ou script embutido (CSP em Enforce).

## Quebras a registrar no CHANGELOG

- Migration nova.
- `Visibilidade` ganha um valor; código que trata visibilidade com `switch` precisa do caso novo.
- `TipoPublicacao` ganha `Votacao`.
- Classes novas do tema para o cartão de votação.

## Testes

- **Unidade:** regras da votação (opções, tipo, escolha múltipla, prazo, encerrar, trocar voto só na aberta, mudar opções só antes do primeiro voto); público da visibilidade "setores escolhidos".
- **Integração, nos dois bancos:** dois votos simultâneos da mesma pessoa, só um entra; o voto secreto não deixa ligação entre pessoa e opção em nenhuma tabela; Mural mostra a votação só para o público; voto direto de quem está fora do público, recusado; votar depois do prazo, recusado; trilha de auditoria sem a opção na secreta.
- **Tela (opt-in):** votar e trocar na aberta, votar na secreta, nos dois temas, sem violação de CSP.
