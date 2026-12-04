# Tema próprio isolado — design

**Estado:** aprovado em 2026-12-04.

Substitui o item "Marketplace de temas" da Fase 3 do [roadmap](../roadmap.md). Vem depois de [Scripts de comportamento no core](2026-12-04-scripts-de-comportamento-no-core-design.md) (ADR-0019), que tirou do tema os scripts das páginas.

## Por quê

Não há demanda de terceiros por um marketplace. O que se quer é que **quem adota a intranet consiga fazer o próprio tema de forma isolada**, sem editar arquivos do core. Assim, puxar uma versão nova da intranet para o fork não gera conflito, e o tema dessa pessoa é conferido pelos mesmos testes que conferem os temas oficiais.

Hoje o tema já é bem separado: uma Razor Class Library que só referencia `Secco.Intranet.Web.Theming` (ADR-0003, ADR-0004). O que ainda obriga a tocar no core:

1. **Instalar o tema exige editar `Secco.Intranet.Web.csproj`**, que referencia o Vertical e o Horizontal por nome. Esse arquivo muda a cada versão, então a linha acrescentada vira conflito de merge.
2. **Nada confere se o `Intranet:Theme:Nome` existe.** Um nome errado sobe a aplicação, e o que aparece são views do core sem layout de tema ou erro na primeira página.
3. **Os testes do contrato só rodam nos dois temas oficiais**, com os nomes fixos em `[InlineData]`. Um tema próprio não é conferido.
4. **Não há um caminho escrito para começar:** o guia manda ler os dois temas e copiar.

## Objetivo

Quem adota cria `src/Secco.Intranet.Themes.<Nome>/`, configura `Intranet:Theme:Nome=<Nome>`, roda `dotnet test` e tem o tema funcionando e conferido, sem editar nenhum arquivo que o repositório da intranet também mantém.

## Fora do escopo

- **Publicar pacote:** `Secco.Intranet.Web.Theming` como NuGet ou tema num repositório separado. Hoje cairia no feed privado, que exige credencial até para leitura. Volta para a Fase 5, condicionado a demanda.
- **Carregar tema em tempo de execução** (arquivo posto numa pasta, sem reconstruir a imagem).
- **Modelo `dotnet new`** que gera o tema já renomeado. Exigiria manutenção e teste próprios; a lista de renomeações resolve enquanto não houver demanda.
- **As extensões** (RCLs de página, [extensao.md](../extensao.md)), que têm o mesmo problema do csproj. Podem usar a mesma ideia depois, com convenção de nome própria.
- **Catálogo ou vitrine de temas.**

## Abordagens

1. **Tema no próprio fork, descoberto pelo nome do projeto (escolhida).** Todo projeto `src/Secco.Intranet.Themes.*/Secco.Intranet.Themes.*.csproj` entra na Web por uma referência com curinga. O core já exige esse nome: o favicon redireciona para `_content/Secco.Intranet.Themes.{Nome}/favicon.svg` (`Program.cs`), e o `_content/<assembly>` dos assets segue o nome do projeto. Quem adota só cria a pasta, e o Dockerfile já copia todo o `src/`.
2. **Tema num repositório separado, consumido como pacote NuGet.** O isolamento é total, mas exige publicar o pacote de contratos, versioná-lo e resolver o acesso ao feed. É o marketplace, sem demanda hoje.

Dentro da 1, a regra pelo nome do projeto foi preferida a uma pasta dedicada (`src/temas/`). Uma pasta nova criaria um segundo lugar para tema, e o nome já é exigido pelo core.

## Como fica

### Descoberta

- Em `Secco.Intranet.Web.csproj`, as duas `ProjectReference` fixas dos temas viram uma com curinga: `..\Secco.Intranet.Themes.*\Secco.Intranet.Themes.*.csproj`. O comentário explica a convenção.
- `Secco.Intranet.Web.Theming` não casa com o padrão (`Web.Theming`, não `Themes.`).
- Pôr o tema no `Secco.Intranet.slnx` fica opcional, só para ele aparecer na IDE. O build da solução compila o tema pela referência da Web.
- A imagem Docker leva o tema sem mudança, porque o `Dockerfile` copia `src/` inteiro.

### Tema inexistente impede a subida

- Ao subir, se nenhum assembly carregado se chama `Secco.Intranet.Themes.<Nome>`, para o `<Nome>` de `Intranet:Theme:Nome`, a aplicação não sobe.
- A mensagem cita o valor configurado e lista os temas encontrados, por exemplo: "O tema 'Acme' não está instalado. Temas encontrados: Horizontal, Vertical. Crie src/Secco.Intranet.Themes.Acme ou corrija Intranet:Theme:Nome."
- A comparação é exata (ordinal), porque o caminho `Themes/<Nome>/Views` e o `_content/<assembly>` diferenciam maiúsculas no Linux. A mensagem lista os nomes como estão, e quem errou só a caixa vê a diferença.
- Vale também para o verbo `migrate`? Não: só o host web depende do tema. Quem implementa confere se o `migrate` passa pela composição do tema e, se passar, deixa a validação fora dele.

### Testes do contrato para todo tema encontrado

Uma fonte de dados única, `TemasInstalados`, lista os temas a partir das pastas `src/Secco.Intranet.Themes.*` na raiz do repositório e alimenta os testes do contrato:

| Teste | Confere |
|---|---|
| já existe: classe por matiz do `SetorHue` | `.sc-hue-{matiz}` no `css/theme.css` |
| já existe: barra da votação | `.sc-votacao__barra--{0..100}` com largura válida |
| novo: classes que o core exige | `sc-list__item--nivel-{0..10}` e `sc-recorte-foto` no CSS |
| novo: claro e escuro | o CSS tem o bloco de `prefers-color-scheme: dark` e o seletor `[data-bs-theme="dark"]`, como manda o contrato ([temas.md](../temas.md)) |
| novo: parciais obrigatórias | cada arquivo da árvore de "Estrutura" em [temas.md](../temas.md) existe em `Themes/<Nome>/Views` |
| novo: o tema renderiza | com o tema ativo, uma página com layout (a mesma que os testes de tema já usam, como `/diretorio`) responde 200 e traz o `_content/Secco.Intranet.Themes.<Nome>/` do tema |

- A lista falha se não contiver o `Vertical`, o tema padrão quando `Intranet:Theme:Nome` está vazio. Assim o teste não passa vazio se a busca das pastas quebrar, e quem adota pode apagar o Horizontal sem quebrar a suíte.
- Os testes de página que hoje usam `[InlineData("Vertical")]`/`[InlineData("Horizontal")]` continuam como estão: conferem as telas do core, não o contrato do tema.
- Os testes de tela (Playwright) também continuam só nos oficiais.

### Ponto de partida escrito

Uma seção "Criando o seu tema" em [temas.md](../temas.md), logo depois da introdução:

1. Copie `src/Secco.Intranet.Themes.Horizontal` para `src/Secco.Intranet.Themes.<Nome>`, sem `node_modules`, `bin` e `obj`.
2. Renomeie:
   - o `.csproj`;
   - a pasta `Themes/Horizontal` para `Themes/<Nome>`;
   - o caminho dos assets no `_Layout` (`~/_content/Secco.Intranet.Themes.<Nome>`);
   - o `name` no `package.json`.
3. `npm --prefix src/Secco.Intranet.Themes.<Nome> install` e `run build`.
4. `Intranet:Theme:Nome=<Nome>`.
5. `dotnet test`: os testes do contrato conferem o tema novo.

O Horizontal é o ponto de partida porque é o tema que já reaproveitou as parciais do primeiro e reescreveu só o estrutural. Quem implementa confere a lista de renomeações seguindo esses passos num tema de rascunho, que não é commitado, e corrige o texto se faltar algo.

### Documentação

- **ADR-0020 "Tema descoberto pelo nome do projeto":** a convenção `Secco.Intranet.Themes.<Nome>`, a referência com curinga, a falha ao subir e os testes do contrato para todo tema. Complementa a ADR-0003, cuja consequência "trocar de tema é configuração" passa a valer também para instalar tema no fork, sem editar o core.
- [temas.md](../temas.md): a seção nova. A frase "O projeto do tema precisa estar referenciado por `Secco.Intranet.Web`" vira a regra do nome.
- [guia-de-deploy.md](../guia-de-deploy.md), perto de "Todo projeto sob `src/` entra na imagem": um tema com o nome da convenção entra sem editar o csproj.
- Skill `secco-intranet-temas`: a convenção e a ADR-0020.
- Roadmap: "Marketplace de temas" vira "Tema próprio isolado", com link para esta spec. Na Fase 5 entra "Publicar tema como pacote (marketplace), se houver demanda".
- `CHANGELOG.md` em [Não lançado].

## Garantias

- Um tema de rascunho criado pelos passos de "Criando o seu tema", não commitado, compila, passa nos testes do contrato e sobe com `Intranet:Theme:Nome` apontando para ele. Quem implementa faz isso uma vez e apaga o rascunho.
- `Intranet:Theme:Nome` com tema inexistente: teste de integração que espera a falha na subida com a mensagem.

## Fica para quem implementa

- Onde a checagem do tema instalado roda (validação de options na subida ou serviço de inicialização), desde que a aplicação não aceite requisição com tema inválido.
- Como `TemasInstalados` acha a raiz do repositório: o padrão de subir até `Secco.Intranet.slnx`, já usado em `NavegacaoETemaTests`.
