# Design system: interface, sprites 2D e fontes

O modelo de tudo é o **menu de pausa** (pedido do Igor, 2026-12-31, decisão 151). Uma tela nova parte destas peças; se faltar uma, ela entra aqui e em `Design.cs`, nunca solta numa tela.
Os modelos 3D estão em `docs/MODELING_3D.md`.

## 1. Medidas

- Tudo é medido em **pixels virtuais**. `PixelViewport` escolhe quantos pixels da tela cada um ocupa, sempre um número inteiro, para o desenho ficar nítido.
- Duas formas: **em pé** (180 de largura ou mais) e **deitado** (320x200 ou mais, `_view.Wide`). Toda tela funciona nas duas.
- **Tamanho por aparelho** (pedido do Igor): no celular a interface é maior, para o dedo. No PC, na web com mouse e no Switch ela é menor e cabe mais coisa. Quem diz é `Platform.Compact`; quanto menor, é `interfaceRoom` em `content/graphics.json` (1,2 = um quinto).

| | Celular | PC, web com mouse e Switch |
|---|---|---|
| Altura dos botões do rodapé | 24 | 20 |
| Distância entre linhas de opção | até 23 deitado, 26 em pé | 20 |
| Botão de voltar, deitado | um terço da folha | 80 |

O Switch fora da base fica com a mesma escala do celular, porque a tela tem 720 linhas e a escala é inteira.

## 2. A folha

Cada menu é **uma folha só** sobre a paisagem, sem véu por cima do resto. `OpenSheet(título)` desenha:

- a moldura de 1 pixel (`Ui.Border`) e o fundo (`Ui.Panel`, 232 de 255 de opacidade);
- o título, no meio e em dourado; à direita, em letras pequenas, o dinheiro (`note`) ou o FPS (`keep` guarda o lugar);
- **janelas** (`windows`): buracos no fundo por onde se vê um corpo 3D, que é desenhado embaixo da interface.

A folha devolve `Left`, `Right`, `Top`, `Bottom` e `Foot`. Nada é desenhado fora disso.

| Peça | Função | Quando usar |
|---|---|---|
| Nome de grupo | `Section`, `RowGroup` | Letras pequenas: dourado no primeiro grupo, claro no segundo |
| Linha fina | `Divide` | Entre grupos, em pé ou deitada; meio pixel, `PauseLine` |
| Espaço trancado | `Cross` | Espaço de poder ou melhoria que a conta ainda não tem: caixa com X, e embaixo onde se libera |
| Cadeado | `Padlock` | Algo que existe e ainda não pode ser usado: desenho escuro, cadeado e o nível da conta |
| Barra da conta | `AccountBar` | Ouro ganho até o próximo nível; a parte clara é o Ouro desta partida |
| Linha de opção | `OptionRow`, ou `Ui.Button` com `"Nome: valor"` | O nome vai à esquerda e o valor à direita, em dourado |
| Texto que explica | `Explain` | Letras pequenas, `Ui.Soft`; corta no fim da folha |
| Voltar | `FootBack` | Sempre embaixo, à esquerda |
| Ação da tela | `FootGo` | Sempre embaixo, à direita, com borda dourada quando pode |
| Páginas | `FootPages` | Embaixo, à direita |

Deitado, a folha tem duas colunas com uma linha fina no meio: o que se escolhe à esquerda, o que muda por causa disso à direita. Em pé, uma coluna.

Ficam fora da folha, de propósito: a tela inicial (só os botões têm moldura, ver `START_SCREEN.md`), as cartas da partida, o painel da partida e os Ajustes, que são ferramenta de desenvolvimento.

## 3. Cores

| Nome | Cor | Uso |
|---|---|---|
| `Ui.Panel` | do mapa (`panel` em `content/themes.json`) | Fundo da folha e dos botões |
| `Ui.Border` | do mapa (`border`) | Molduras e botões comuns |
| `Ui.Gold` | `#FFD850` | Escolhido, ação principal, valor atual, dinheiro |
| `Ui.Bright` | `#A8ECE0` | Texto comum; borda do que abre outra tela |
| `Ui.Soft` | `#96A0C8` | Explicação e o que está desligado |
| `Ui.Token` | `#D99BFF` | Fichas, o dinheiro da partida |
| `Ui.Short` | `#807C96` | Preço que não dá para pagar |
| `SlotFill` | `#0C0C20` | Fundo de ícone; com 120 de opacidade, fundo de campo ou item indisponível |
| `Dim` | `#606482` | Borda e ícone do que está bloqueado |
| `PauseLine` | `#505078` | Linhas finas e molduras de janela |

Raridade usa `RarityColors` e cada jogador usa `PlayerColors`. A cor nunca é a única pista: bloqueado também tem texto, escolhido também tem moldura.

## 4. Botões e controle

- Tudo que se toca passa por `Ui.Button` ou `Ui.Hit`. Só isso já deixa o botão ao alcance do controle.
- Sem marca de A/B ou X/O. L1/R1 aparecem só sobre a fileira de cima da tela, que eles percorrem (`Ui.Tabs`), e nos cartões da sala local.
- O texto que não cabe no botão diminui sozinho (`CenterWithin`). Se diminuir muito, use uma versão curta em `strings.json`.
- Todo texto vem de `content/strings.json`.

### Alinhamento por pixel

Pedido do Igor (2026-12-31, decisão 152): nada é alinhado a olho. O meio é o meio do que se **vê**, não do espaço que a letra ocupa.

| Para | Use |
|---|---|
| Texto no meio de uma caixa | `_font.CenterIn(texto, x, y, w, h, cor)`: mede a tinta das letras e deixa a mesma sobra dos dois lados |
| Texto que começa numa borda | `_font.StartAt(texto, x, meio, largura, cor)`: a primeira letra encosta em `x` |
| Partes iguais lado a lado | `Part(esquerda, largura, i, quantas, vão)`: a última termina na borda exata |
| Botões com palavras de tamanhos diferentes | `PartsFor(esquerda, largura, vão, palavras)`: a mesma margem em volta de cada palavra |
| Botão de controle (A, LB, R1) | `DrawGlyph`: 14 de altura, borda de 1 pixel, letra no meio |

- Dentro de um cartão a margem é `CardMargin` (4) em volta de tudo e entre as linhas. Não cabe? Tire uma linha, não a margem.
- `AlignmentTests` desenha os botões e mede os pixels: a sobra de um lado e a do outro não podem diferir em mais de 3 pixels da tela, ou seja, 1,5 fora do meio.

## 5. Fontes

- `GameFont` escreve, `GlyphSheet` pinta as letras uma vez por escala, com contorno e sombra, numa textura só. Cada letra é um retângulo: não desenhe contorno à parte.
- Dois tamanhos: **normal** (`_font`, linha de 11) para títulos, botões e nomes; **pequeno** (`_smallFont`, 0,6 do normal, linha de 8) para grupos, explicações e contagens.
- Padrão: Audiowide. Outras em Opções > Outros: Audiowide pixel, Oxanium, Russo One, Tektur e Lilita One, todas com licença SIL OFL em `assets/fonts`. Um teste confere se cada uma cabe em todas as telas (`EveryFontFits`).
- Fonte nova: um `LetterFont`, o arquivo e a licença em `assets/fonts`, e os testes.

## 6. Sprites 2D

Nada é desenhado à mão num editor: os programas de `tools/` escrevem as imagens, e o que muda é o código.

| O que | Programa | Tamanho |
|---|---|---|
| Ícones de tudo que se escolhe | `tools/IconGen` | 24x24 (`Icon`), 28x28 com moldura (`IconSlot`) |
| Direcional, botões e desenhos dos controles | `tools/SpriteGen` | controles: 42x30 |
| Nome do jogo | `tools/SpriteGen` (`Logo.cs`) | |

Regras dos ícones (`tools/IconGen/Art.cs`):

- Estilo de 16 bits: 5 tons por material mais a linha escura, luz de cima e da esquerda, matiz do frio na sombra ao quente na luz.
- Use as rampas prontas (`Red`, `Fire`, `Gold`, `Green`, `Teal`, `Blue`, `Ice`, `Purple`, `Pink`, `Steel`, `Dark`, `Wood`, `Paper`, `Bone`, `Bronze`, `Night`).
- `Part` é uma parte com linha em volta; `Glow` é luz ou detalhe, sem linha; `Dots` acerta pixel por pixel.
- Uma ideia só por ícone, reconhecível pela silhueta.
- O nome é o grupo mais o id do conteúdo: `power_saw`, `map_cabos`. Sem ícone aparece uma interrogação, e `IconTests` acusa.
- Retratos de monstros, pessoas e chefes saem dos modelos 3D: rode `IconGen` depois de `ModelGen`.

Regras dos sprites do painel:

- Desenhe na escala 1 para 1 e em pixel inteiro. O que é simétrico é desenhado pela metade e espelhado, com o meio entre dois pixels (`Pads.cs`).
- Desenhos da mesma família têm a mesma célula, para trocar um pelo outro sem mexer na tela.

## 7. Conferir uma tela

1. `tools/test.sh menus`: nada sai da tela, nada cobre nada, nas duas formas e com cada fonte.
2. Uma imagem deitada e uma em pé, com `Compact` ligado e desligado.
3. Com o controle: dá para chegar em tudo e voltar.
