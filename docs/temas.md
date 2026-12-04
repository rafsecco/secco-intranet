# Escrevendo um tema para a Secco.Intranet

Um tema controla a aparência inteira da Intranet sem tocar em nenhuma view de página. A
decisão que sustenta isso está em [ADR-0003](adr/secco-intranet-adrs.md#adr-0003-sistema-de-temas-via-razor-class-library-rcl)
e [ADR-0004](adr/secco-intranet-adrs.md#adr-0004-contrato-de-tema-em-projeto-próprio-seccointranetwebtheming).

> **A regra:** o core decide *o que* a página mostra; o tema decide *como* ela parece.

Para acrescentar itens ao menu principal sem escrever um tema, veja [`extensao.md`](extensao.md).

O core não sabe qual framework CSS você usa — carrega o que o seu tema declarar no
`_Layout`. O tema padrão usa Bootstrap, mas isso não é exigência.

Dois temas de saída existem hoje, e vale ler os dois antes de escrever o seu:
`Secco.Intranet.Themes.Vertical` (padrão, menu lateral) e `Secco.Intranet.Themes.Horizontal`
(menu no topo, paleta e tipografia próprias). São a prova de que o contrato abaixo não
esconde uma suposição do primeiro tema — o segundo reaproveita `_PageHeader`, `_Card`,
`_Badge`, `_EmptyState` e `_Pagination` **sem alterar uma linha**, e reescreve só o que é
genuinamente estrutural: cabeçalho, navegação e a folha de estilo.

## Criando o seu tema

Você não edita nenhum arquivo que o repositório da intranet também mantém: todo projeto
`src/Secco.Intranet.Themes.<Nome>/Secco.Intranet.Themes.<Nome>.csproj` entra na Web sozinho
([ADR-0020](adr/secco-intranet-adrs.md#adr-0020-tema-descoberto-pelo-nome-do-projeto)).

1. Copie `src/Secco.Intranet.Themes.Horizontal` para `src/Secco.Intranet.Themes.<Nome>`, sem
   `node_modules`, `bin` e `obj`. A cópia leva o `wwwroot/css/theme.css` já compilado, então o tema
   funciona antes de você rodar o npm.
2. Renomeie:
   - o `.csproj`;
   - a pasta `Themes/Horizontal` para `Themes/<Nome>`;
   - o caminho dos assets no `_Layout` (`~/_content/Secco.Intranet.Themes.<Nome>`);
   - o `data-theme="horizontal"` do `<html>` no `_Layout` (marcador só cosmético, mas renomeie);
   - o `name` e o `description` no `package.json`, e o `name` no `package-lock.json` (ou rode o
     `npm install` do passo seguinte, que reescreve o do lock). Não apague o lock;
   - os comentários que citam Horizontal (csproj, `scripts/copy-assets.mjs`, `wwwroot/js/theme.js`
     e os arquivos `.scss`), se quiser.

   O `_ViewImports` e os namespaces não precisam mudar.
3. `npm --prefix src/Secco.Intranet.Themes.<Nome> install` e `npm --prefix src/Secco.Intranet.Themes.<Nome> run build`.
   O build é necessário a partir da primeira vez que você editar o `.scss`.
4. `Intranet:Theme:Nome=<Nome>`. Um nome que não corresponde a um tema instalado impede a subida.
5. `dotnet test`: os testes do contrato conferem o tema novo.

O Horizontal é o ponto de partida porque reaproveitou as parciais do Vertical e reescreveu só o
estrutural. Pôr o tema no `Secco.Intranet.slnx` é opcional, só para ele aparecer na IDE.

## Estrutura

Um tema é uma Razor Class Library que referencia **apenas** `Secco.Intranet.Web.Theming`:

```
Secco.Intranet.Themes.<Nome>/
├── Secco.Intranet.Themes.<Nome>.csproj   ← Sdk="Microsoft.NET.Sdk.Razor"
├── Themes/<Nome>/Views/
│   ├── _ViewImports.cshtml
│   └── Shared/
│       ├── _Layout.cshtml
│       ├── _PageHeader.cshtml
│       ├── _Card.cshtml
│       ├── _Badge.cshtml
│       ├── _Avatar.cshtml
│       ├── _Organograma.cshtml
│       ├── _ListaDeDocumentos.cshtml
│       ├── _EmptyState.cshtml
│       ├── _Pagination.cshtml
│       └── Components/
│           ├── Navigation/Default.cshtml
│           ├── UserMenu/Default.cshtml
│           ├── Notificacoes/Default.cshtml
│           ├── Feedback/Default.cshtml
│           └── PreVisualizacao/Default.cshtml
└── wwwroot/                              ← servido em _content/<assembly>/
```

O caminho `Themes/<Nome>/Views` não é decorativo: é onde o `ThemeViewLocationExpander`
procura, e `<Nome>` é o valor de `Intranet:Theme:Nome`.

## O contrato

Cada arquivo acima recebe um modelo de `Secco.Intranet.Web.Theming.Contracts`:

| Arquivo | Modelo | Papel |
|---|---|---|
| `_Layout.cshtml` | — | Casca da página: cabeçalho, menu, área de conteúdo |
| `_PageHeader.cshtml` | `PageHeaderModel` | Título, linha de apoio e ações da página |
| `_Card.cshtml` | `CardModel` | Card de conteúdo das listagens |
| `_Badge.cshtml` | `BadgeModel` | Etiqueta curta de classificação |
| `_Avatar.cshtml` | `AvatarModel` | Foto da pessoa, ou as iniciais quando não há foto |
| `_Organograma.cshtml` | `OrganogramaModel` | Árvore de quem reporta a quem |
| `_ListaDeDocumentos.cshtml` | `ListaDeDocumentosModel` | Documentos do setor, com grupos e filhos |
| `_EmptyState.cshtml` | `EmptyStateModel` | Tela vazia, com a ação que a resolve |
| `_Pagination.cshtml` | `PaginationModel` | Navegação entre páginas |
| `Components/Navigation/Default.cshtml` | `NavigationModel` | Menu já resolvido para o usuário |
| `Components/UserMenu/Default.cshtml` | `UserMenuModel` | Identidade e menu do avatar |
| `Components/Notificacoes/Default.cshtml` | `NotificacoesModel` | Sino de notificações da barra superior |
| `Components/Feedback/Default.cshtml` | `ToastModel` | Confirmação da ação que acabou de acontecer |
| `Components/PreVisualizacao/Default.cshtml` | `PreVisualizacaoModel` | Faixa do modo "acessar como" |

O `CardModel` tem um campo `Imagem` (`CardImagemModel(Url, Descricao)`): o tema desenha
`<img class="sc-card__imagem" src alt loading="lazy">` **depois** do corpo, na largura do card, e
`alt` é a descrição ou `""` quando ela falta. O tema também estiliza `.sc-card__imagem` e a
miniatura `.sc-list__miniatura` da lista de avisos do setor. Um card sem corpo e sem imagem
continua válido: o tema não desenha bloco de texto vazio.

O `Feedback` é invocado **uma vez pelo `_Layout`**, e não pelas views de página: o controller
deixa a mensagem no `TempData` antes do redirect e o tema decide como ela aparece. Duas
consequências para quem escreve um tema: o componente não renderiza nada quando não há
mensagem — então o markup precisa suportar estar ausente —, e o aviso deve **chegar visível do
servidor**, com o JS servindo só para fechá-lo. Um tema que dependa de script para exibir a
confirmação engole o retorno da ação quando o script falha.

A faixa da `PreVisualizacao` é invocada **uma vez pelo `_Layout`, logo depois do `</header>`**, e o componente não renderiza nada fora do modo "acessar como". O tema escreve um elemento com `role="status"` e a classe `sc-pre-visualizacao`, em cor de aviso nos dois modos (claro e escuro), com o rótulo da conta, os perfis, o aviso da conta quando houver, a hora de expiração e um `<form method="post" action="@Model.AcaoDeSaida">` com `@Html.AntiForgeryToken()` e o botão "Sair da pré-visualização". Como o `Feedback`, ela chega visível do servidor, sem depender de script.

O sino mostra **apenas notificações não lidas**, e não oferece "marcar todas como lidas": o
`Secco.NotificationHub` expõe contar não lidas, listar não lidas e marcar **uma** como lida, e
um botão de marcar todas viraria uma chamada por item. Um tema pode mudar a aparência do sino
à vontade, mas não deve prometer o que a capacidade não entrega.

Não existe view de fallback no core: um tema que não traga um destes arquivos quebra em toda
página que o use. Ao acrescentar um item a este contrato, acrescente nos **dois** temas
publicados.

A lógica dos view components fica no core — o tema entrega só o markup. Por isso
nenhuma view de tema injeta serviço.

O `_Layout` precisa expor uma âncora `id="conteudo"` para o link de pular navegação, e
renderizar a seção opcional `Scripts`.

O menu (`NavigationModel`) é uma árvore: `NavigationItemModel.Filhos` traz os subitens, e
`Url` nulo quer dizer que o item só agrupa — é o caso de todo setor, que é o nível 0 da seção
"Setores" e não tem página própria. `Ativo` marca o caminho inteiro até a página atual; use
`aria-current="page"` só no item ativo sem filho ativo. Os dois temas publicados renderizam a
árvore inteira no servidor, em listas aninhadas (agrupador = `<button aria-expanded>`), e um
script **compartilhado pelo contrato** transforma cada lista em painel flutuante:

```cshtml
<script src="~/_content/Secco.Intranet.Web.Theming/js/menu-arvore.js" asp-append-version="true"></script>
```

O tema inclui o script no `_Layout` e só precisa seguir a marcação: gatilho com
`data-sc-submenu` e `aria-controls` apontando para um `<ul class="sc-nav__sub" data-nivel="N">`,
nó com filhos em `<li class="sc-nav__node">`, e `data-sc-abre-abaixo` no `<ul class="sc-nav">`
quando a barra fica no topo (o nível 1 abre abaixo do item; sem o atributo, abre à direita).
Duas armadilhas o script já resolve, e um tema com script próprio teria de resolver: o menu mora
num contêiner com rolagem, então o painel precisa de `position: fixed` com a posição calculada
(um painel `absolute` é cortado); e sem script a árvore tem de aparecer aberta, para tudo
continuar alcançável. Uma terceira fica com o CSS do tema: o contêiner do menu cria contexto de
empilhamento (`sticky`), então ele precisa de `z-index` acima do conteúdo, senão o painel fica
atrás dos cards.

`NavigationItemModel.NovaAba` marca o link que deve abrir em outra aba (é o caso dos links do
setor, que o `intranet-admin` ou quem escreve no setor cadastra). Quando for verdadeiro, o tema
escreve `target="_blank" rel="noopener noreferrer"` no `<a>` do item; sem isso tudo abre na mesma
página. Os dois temas publicados já fazem isso:

```cshtml
<a href="@item.Url" target="@(item.NovaAba ? "_blank" : null)" rel="@(item.NovaAba ? "noopener noreferrer" : null)">
```

**Organograma.** O core entrega a árvore pronta (`OrganogramaModel` → `NoOrganogramaModel`
recursivo) e o tema desenha. Para que CSS e testes de adotantes tenham onde se agarrar, os dois
temas publicados usam os mesmos ganchos: `sc-org` (contêiner), `sc-org__no` (cada pessoa, um
`<li>`), `sc-org__cartao` (o cartão), `sc-org__equipe` (a lista dos subordinados), e os atributos
`data-nivel` (0 na raiz) e `data-equipe` (tamanho da equipe direta; 0 em quem não tem equipe).
Cada gestor recolhe a equipe com `<details open>`/`<summary>`, o que funciona sem JavaScript e
no teclado. Os temas oficiais ficam no básico: linhas feitas só de CSS, rolagem horizontal
dentro do painel e lista recuada abaixo de 768px. Efeitos como destacar o ramo sob o mouse,
mostrar só os gestores ou animar as linhas são decisão do tema.

`NoOrganogramaModel.ChatUrl` traz o endereço da conversa com a pessoa; é nulo quando o chat não
está configurado, a pessoa não tem e-mail ou quem vê é ela mesma (o core decide, o tema só
desenha quando vier preenchido). Os temas publicados escrevem o botão como último item do cartão,
com a classe `sc-org__chat`, abrindo em outra aba:

```cshtml
@if (!string.IsNullOrWhiteSpace(Model.ChatUrl))
{
	<a class="sc-org__chat" href="@Model.ChatUrl" target="_blank" rel="noopener noreferrer"
	   title="Conversar com @Model.Nome no Teams">
		<i class="bi bi-chat-dots" aria-hidden="true"></i>
		<span class="visually-hidden">Conversar com @Model.Nome no Teams</span>
	</a>
}
```

O botão fica dentro do `<summary>` de quem tem equipe; clicar nele navega e não recolhe a equipe.

**Lista de documentos.** O core entrega a árvore pronta (`ListaDeDocumentosModel` →
`ItemDaListaDeDocumentosModel`, dois níveis) com URL, ícone, etiqueta, detalhe e badge já
calculados, e sem os grupos vazios; o tema só desenha, sem botões. O ícone do grupo é escolha do
tema (os oficiais usam `bi-folder2`); o dos arquivos vem pronto no model. Os temas publicados usam os
mesmos ganchos: `sc-doclist` (contêiner), `sc-doclist__item` (cada item, com `--grupo` no
grupo, que é um subtítulo) e `sc-doclist__filhos` (a lista recuada dos documentos abaixo do
item). Um tema que usa uma partial auxiliar para a recursão (`_ListaDeDocumentosItem`) a leva
junto.

**Testes de tela.** `tests/Secco.Intranet.Tests/Ui` roda o menu num Chromium de verdade, nos dois
temas (hover, clique, teclado, celular, sem JavaScript). São opt-in: instale o navegador uma vez
e ligue a variável.

```powershell
dotnet build tests/Secco.Intranet.Tests
./tests/Secco.Intranet.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
$env:SECCO_UI_TESTS = '1'; dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~Ui"
```

Sem a variável eles ficam ignorados. Mexeu em CSS ou JS de tema? Rode-os — e recompile antes:
o host serve as versões pré-comprimidas geradas no build, não o arquivo do `wwwroot`.

O tema decide como os grupos aparecem. O Vertical mostra o título do grupo como rótulo e os
itens embaixo; o Horizontal, sem largura para uma fileira por setor, transforma cada grupo com
título num nó que só agrupa (Setores ▾, Administração ▾) e renderiza os itens um nível abaixo.
Nada disso muda o contrato — é só outra forma de desenhar a mesma `NavigationModel`.

Ações irreversíveis (excluir perfil, excluir item de menu) vêm em
`<form data-confirmar="Pergunta?">`. O tema precisa, no JS dele, pedir confirmação com esse
texto antes de enviar o formulário e cancelar o envio se a pessoa desistir — os dois temas
publicados fazem isso em `wwwroot/js/theme.js`, com um listener de `submit` no `document`
(vale para qualquer view, inclusive as que ainda não existem). Sem o script, o formulário
envia direto: um tema que esqueça disso não quebra nada, mas perde a confirmação.
O mesmo atributo num `<input type="file" data-confirmar="...">` pergunta só quando há arquivo
escolhido (a tela de editar documento o usa para avisar que o arquivo atual será apagado);
sem arquivo escolhido, o envio segue sem perguntar. A pergunta do formulário, se houver, vem primeiro.

## Modo claro e escuro é obrigatório

Todo tema publicado declara as duas variantes por `data-bs-theme`. Não basta inverter as
cores: cores saturadas costumam precisar de tom diferente entre as variantes para manter
contraste legível — no tema padrão, a primária **escurece** no claro e **clareia** no escuro.

Defina a paleta completa em `:root`; redefina **apenas** os tokens nos blocos de variante.
Nenhuma cor pode existir só dentro de uma media query:

```scss
:root                      { --sc-primary: #0B8A64; --sc-surface: #FFFFFF; }
@media (prefers-color-scheme: dark) {
  :root:not([data-bs-theme="light"]) { --sc-primary: #34D399; --sc-surface: #161D26; }
}
[data-bs-theme="dark"]     { --sc-primary: #34D399; --sc-surface: #161D26; }
```

Os três blocos são necessários: o primeiro cobre o padrão, o segundo a preferência do
sistema, o terceiro a escolha explícita do usuário — e o `:not()` garante que escolher
"claro" vença um sistema em modo escuro.

Para não piscar no modo errado a cada carregamento, o `_Layout` aplica a preferência
guardada **antes** da primeira pintura, com um `<script src>` síncrono no `<head>`, antes do
CSS (`wwwroot/js/preferencias.js` nos dois temas publicados).

## Sem script nem estilo inline (CSP)

A Intranet responde com Content-Security-Policy (ADR-0057 da plataforma, `Secco.SDK.AspNetCore`):
`script-src` e `style-src` só aceitam arquivos da própria origem, e o atributo `style` só é aceito
para alguns valores exatos de bibliotecas de terceiros. Um tema precisa respeitar isso:

- **Nada de `<script>` sem `src`** nem `onclick=` e afins. O código vai para um arquivo do tema.
- **Nada de `style="..."`** nas views. O que variar por item vira classe no CSS do tema.
- Estilo aplicado **por JavaScript** (`elemento.style.x = ...`) continua permitido.

Na Intranet, a política bloqueia por padrão (`Intranet:Csp:Modo`, ver o
[guia de deploy](guia-de-deploy.md)): um tema que a desrespeite quebra. Para investigar, o modo
`ReportOnly` só relata as violações no console do navegador. Os testes de integração reprovam
qualquer página dos temas publicados que emita script ou estilo inline.

## A cor do setor

Todo conteúdo da Intranet pertence a um setor, e o tema padrão transforma isso em
informação: `SetorHue.Classe(slug)` devolve a classe `sc-hue-{matiz}`, de um matiz estável entre
os de `SetorHue.Matizes`. O tema define uma classe por matiz, que só declara `--sc-setor-hue`, e
deriva dela as cores. Saturação e luminosidade ficam por conta do tema, fixas por modo, para o
contraste não depender da cor sorteada:

```scss
$sc-matizes-de-setor: 152, 199, 221, 265, 291, 340, 18, 41;   // os de SetorHue.Matizes

@each $matiz in $sc-matizes-de-setor {
  .sc-hue-#{$matiz} { --sc-setor-hue: #{$matiz}; }
}
```

É classe, e não `style="--sc-setor-hue: …"`, por causa da CSP acima. O core também usa a classe
nas views dele (lista de setores, Diretório, Mural), então um tema que não a defina deixa essas
telas sem cor de setor.

Seu tema não é obrigado a usar isso — mas se usar cor por setor, use `SetorHue`: é o que faz
o mesmo setor ter a mesma cor no menu, no card e no cabeçalho.

Duas classes mais do core também precisam existir no CSS do tema: `sc-list__item--nivel-{0..10}`
(recuo da árvore de itens de menu em `/Setores/Menu`) e `sc-recorte-foto` (largura máxima da área
de recorte da foto no Diretório). Os temas publicados as definem no fim de `_components.scss`.

## Piso de qualidade

Um tema aceito no projeto entrega: layout responsivo com o menu acessível em telas
estreitas, foco de teclado visível, link de pular navegação, `aria-current` no item ativo e
`prefers-reduced-motion` respeitado.

## Ativando

```jsonc
{
  "Intranet": {
    "Theme": { "Nome": "Vertical" }
  }
}
```

O projeto do tema precisa se chamar `Secco.Intranet.Themes.<Nome>` e ficar em `src/`: a Web
referencia todo `src/Secco.Intranet.Themes.*/Secco.Intranet.Themes.*.csproj` por curinga, e assim os
assets da RCL são publicados sem editar o csproj. Trocar de tema é configuração.

Um `Intranet:Theme:Nome` que não corresponde a um tema instalado **impede a aplicação de subir**,
com a mensagem `O tema 'Acme' não está instalado. Temas encontrados: Horizontal, Vertical. Crie
src/Secco.Intranet.Themes.Acme ou corrija Intranet:Theme:Nome.` A comparação é exata, inclusive
maiúsculas e minúsculas. Nome vazio vale `Vertical`. O verbo `migrate` não valida o tema.

Um tema sob `src/` entra na imagem sem editar o `Dockerfile`; fora de `src/`, precisa de `COPY`
próprio nele.

## Scripts das páginas do core

O tema **não** entrega os scripts das páginas (editor, votação, processos, salas e recorte da foto):
eles vêm do core, em `/js/` ([ADR-0019](adr/secco-intranet-adrs.md)). O tema **entrega** `theme.js`,
`preferencias.js` e os estilos do editor (`.sc-editor…`) e da área de recorte.

## Assets do tema padrão

O tema `Vertical` compila Bootstrap e Bootstrap Icons por Sass e auto-hospeda as fontes.
A razão não é falta de internet — a aplicação tem saída para fora: é que nenhum CDN de terceiro recebe requisição do navegador de quem usa a intranet — e portanto não observa quem acessou, de onde e quando —, e o build fica determinístico, sem depender de um host externo continuar no ar:

```bash
npm --prefix src/Secco.Intranet.Themes.Vertical install
npm --prefix src/Secco.Intranet.Themes.Vertical run build
```

O CSS compilado e os assets copiados são **versionados**: `dotnet run` funciona sem Node
instalado. Rode `npm run build` sempre que mexer em `wwwroot/scss/`.

Os scripts das páginas do core têm build próprio, na Web (`npm --prefix src/Secco.Intranet.Web run build`),
também versionado; o tema não precisa dele.
