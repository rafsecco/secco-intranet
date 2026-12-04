# Scripts de comportamento no core — design

**Estado:** entregue em 2026-12-04.

Primeiro passo do item "Marketplace de temas" da Fase 3 do [roadmap](../roadmap.md): tirar do pacote do tema Vertical o que as views do core carregam.

## Por quê

As views do core (`Secco.Intranet.Web/Views`) carregam os scripts de comportamento pelo caminho do tema Vertical (`~/_content/Secco.Intranet.Themes.Vertical/...`), seja qual for o tema ativo:

| Script | Usado em | Onde está hoje |
|---|---|---|
| `vendor/js/cropper.min.js`, `vendor/css/cropper.min.css`, `js/recorte-foto.js` | Diretório (`Perfil`, `Editar`) | só no Vertical |
| `vendor/js/editor-tiptap.js` | Avisos do setor | gerado pelo build de cada tema, idêntico nos dois |
| `js/editor.js`, `js/votacao.js`, `js/processos.js`, `js/salas.js` | Avisos, Mural, Processos, Salas | copiados idênticos nos dois temas; o core usa só a cópia do Vertical |

O Horizontal funciona porque a Web sempre referencia o Vertical. Um tema de terceiro, que é o que o marketplace quer permitir, não teria nenhum desses scripts, e a Web sem o Vertical quebraria a foto do colaborador, o editor, a votação, os processos e as salas.

## Objetivo

O tema cuida só da aparência; o comportamento das páginas do core vem do core. Um tema novo funciona com todas as telas sem copiar JavaScript nem montar o build do editor.

## Fora do escopo

- Empacotamento e documentação do marketplace (o restante do item do roadmap).
- Mudar o comportamento de qualquer script: é mudança de lugar, não de código.
- `theme.js` e `preferencias.js`: são do tema (alternador claro/escuro, sidebar, confirmação de envio) e o `_Layout` de cada tema os inclui. Ficam onde estão.
- Os estilos do editor e da área de recorte: são aparência e continuam no Sass de cada tema.
- `menu-arvore.js`, que já é compartilhado pelo contrato em `Secco.Intranet.Web.Theming` e é incluído pelo `_Layout` do tema.

## Abordagens

1. **Scripts de comportamento no core (escolhida).** Vão para `Secco.Intranet.Web/wwwroot`, e as views os carregam por `~/js/...`. O build com npm do Cropper e do Tiptap passa para a Web. Some a cópia duplicada, o editor é gerado uma vez, e o tema de terceiro não precisa de nenhum deles. Custa um `package.json` na Web e um alvo a mais no job de assets do CI.
2. **Cada tema entrega os scripts e o core resolve o caminho pelo tema ativo.** Mantém a duplicação e obriga o tema de terceiro a copiar ~700 linhas de JS mais o build do Tiptap e do Cropper. Contraria o objetivo do marketplace.
3. **Só o Cropper**, copiado para o Horizontal, com o caminho resolvido pelo tema ativo. É o menor, mas deixa editor, votação, processos e salas presos ao Vertical; o marketplace continua bloqueado.

A biblioteca de contratos (`Secco.Intranet.Web.Theming`) também serve arquivo estático, mas é para o que o `_Layout` do tema inclui. Script de página do core fica no core.

## Como fica

### Arquivos

| Origem (nos dois temas) | Destino em `src/Secco.Intranet.Web` | Servido em |
|---|---|---|
| `wwwroot/js/{editor,votacao,processos,salas}.js` | `wwwroot/js/` | `/js/...` |
| `wwwroot/js/recorte-foto.js` (só Vertical) | `wwwroot/js/` | `/js/recorte-foto.js` |
| `wwwroot/vendor/js/editor-tiptap.js` | `wwwroot/js/vendor/` (gerado) | `/js/vendor/editor-tiptap.js` |
| `wwwroot/vendor/js/cropper.min.js` | `wwwroot/js/vendor/` (copiado do npm) | `/js/vendor/cropper.min.js` |
| `wwwroot/vendor/css/cropper.min.css` | `wwwroot/css/vendor/` (copiado do npm) | `/css/vendor/cropper.min.css` |
| `scripts/editor-bundle.js` e módulos que ele importa (`colagem.js`, `imagem-no-texto.js`, `imagens-do-rtf.js`, `imagens-novas.js`, `markdown-colado.js`, `sublinhado-markdown.js`, `tabela-markdown.js`) | `scripts/` | n/a |

`js` e `css` já são slugs reservados para setor (`SlugsReservadosDasRotas`), por isso os arquivos de terceiros ficam em `js/vendor/` e `css/vendor/` e nenhum slug novo é reservado.

### Build

- **Web:** `package.json` próprio com `cropperjs` 1.6.2, os pacotes do Tiptap, `marked` e `esbuild`, nas versões travadas hoje no `package-lock` dos temas, e os scripts `build`, `build:js` e `copy:assets`. O resultado continua versionado: `dotnet run` e a imagem Docker seguem sem Node.
- **`Secco.Intranet.Web.csproj`:** tira `node_modules`, `package*.json` e `scripts` do conteúdo publicado, como os temas já fazem.
- **Temas:** saem `build:js`, os pacotes do Tiptap, `marked`, `esbuild` e `cropperjs`, e a cópia do Cropper no `copy-assets.mjs`. Fica o Sass, as fontes, os ícones e o `bootstrap.bundle.min.js`.
- **CI:** o job `theme-assets` ganha a Web como terceiro alvo da matriz, com a mesma verificação de "build em dia com o commit". Ajustar o nome do job se o atual (`theme-assets`) ficar enganoso.

### Views

As views do core trocam `~/_content/Secco.Intranet.Themes.Vertical/...` por `~/js/...`, `~/js/vendor/...` e `~/css/vendor/...`. Depois disso, nenhuma view em `Secco.Intranet.Web/Views` cita um tema pelo nome.

## Garantias

- **Teste de regressão:** com cada tema publicado ativo (Vertical e Horizontal), as páginas que carregam esses scripts (perfil e edição no Diretório, avisos do setor, mural, caso de processo, salas) devolvem HTML cujos `src` e `href` locais respondem 200. Hoje o teste com o Horizontal passa por acidente; o novo teste o mantém verdadeiro sem o Vertical na jogada.
- **Varredura:** um teste falha se alguma view de `Secco.Intranet.Web/Views` citar `_content/Secco.Intranet.Themes.`.
- Os testes que procuram `js/votacao.js`, `js/processos.js`, `/js/salas.js`, `recorte-foto.js`, `cropper.min.js` e `cropper.min.css` no HTML seguem valendo; o de `cropper.min.css` pode precisar só do caminho novo.
- Os testes de tela (Playwright, opt-in) do editor e da foto rodam uma vez antes do commit.

## Documentação

- ADR nova (ADR-0019): o tema entrega aparência; o comportamento das páginas do core é do core. Complementa a ADR-0003, cuja frase "só carrega o que o tema declara" passa a valer para a aparência.
- `docs/temas.md`: dizer o que o tema **não** precisa entregar (os scripts das páginas) e o que continua sendo dele (`theme.js`, `preferencias.js`, estilos do editor e do recorte).
- Skill `secco-intranet-temas`: a seção "Build de assets" passa a citar o build da Web.
- `CHANGELOG.md` em [Não lançado]; roadmap: o item do marketplace deixa de citar o Cropper como pendência.

## Fica para quem implementa

- A ordem dos commits (mover arquivos, trocar caminhos, ajustar build e CI).
- Se o `package.json` da Web merece um `README` curto ou só o comentário no `copy-assets.mjs`, como nos temas.
