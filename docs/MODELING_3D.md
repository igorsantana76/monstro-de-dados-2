# Modelagem e texturas 3D

Todos os corpos, texturas e animações saem do código de `tools/ModelGen`, que escreve `assets/models/models.json` e `models.png`. Não há arquivos de Blender nem modelos importados.
O estilo é o das decisões 37 (três mundos), 51 (cel shading) e 135 (distância) em `docs/DECISIONS.md`. A interface está em `docs/DESIGN_SYSTEM.md`.

## 1. Estilo

- **Formas simples e cor chapada.** Um tom na luz, um na sombra, com corte duro entre os dois, e contorno de tinta. Quem faz isso é o shader: não pinte sombra nem brilho na textura.
- **Silhueta primeiro.** Cada inimigo é reconhecido só pelo contorno, visto de trás e de cima. Se dois se confundem em preto, mude a forma, não a cor.
- **Proporção de personagem.** Cabeça, mãos e arma maiores que o natural. Detalhe que some a 3 metros do celular não vale o custo.
- **Cada mapa tem o seu material.** Campos da Aurora: pedra clara com musgo, madeira e folhas. Acrópole Neon: mármore e luz de neon. Órbita Partida: metal, ferrugem e cabos.

## 2. Medidas

- 1 unidade do mundo = 1 pixel virtual. O corpo olha para +Z, o chão é y = 0 e y aponta para cima.
- Marombyte é só 5% mais alto que os outros heróis (regra do Igor).
- A hitbox não vem do modelo: fica no conteúdo. Mudou o tamanho visível, confira o arquivo do inimigo.

## 3. Como se monta um corpo

Um `Rig` é uma árvore de ossos (`Bone`), e cada osso leva caixas (`Box`) ou bolas (`Ball`):

```csharp
var rig = new Rig(sheet, scale: 1, light: false, fine: false);
Part body = rig.Bone("body", "root", 0, 8, 0);
body.Box("skin:teal", 9, 8, 7, y: 3, round: 0.6f, taper: 0.85f)   // material, largura, altura, fundura
    .Ball("glow:cyan", 2, 0, 5, 4);
rig.Clip("idle", "idle").Clip("walk", "walk");
```

- A **caixa arredondada** é a única forma. `round` vai de 0 (caixote) a 1 (bola), `taper` afina o topo e `seg` diz quantas divisões, se o automático não servir.
- `front`, `back` e `top` põem um desenho numa face, como o rosto.
- `light: true` para o que aparece às centenas; `fine: true` só para heróis e chefes, que são vistos de perto.
- Use os nomes de osso que já existem (`root`, `body`, `head`, `armL`, `armR`, `legL`, `legR`, `tail`, `wingL`, `wingR`): assim as animações prontas funcionam sem escrever nenhuma.

## 4. Quanto pode custar

Triângulos por corpo, medidos nos modelos de hoje (2026-12-31). Um corpo novo fica dentro da faixa do seu grupo.

| Grupo | Triângulos | Formas |
|---|---|---|
| Heróis | 6 mil a 18,5 mil | 24 a 78 |
| Chefes | 6 mil a 18,5 mil | 31 a 71 |
| Minichefes | 1,7 mil a 3,3 mil | 21 a 34 |
| Inimigos comuns | 170 a 4 mil | 11 a 45 |
| Pessoas | 1 mil a 1,4 mil | 15 a 22 |
| Torres | 600 a 900 | 21 a 26 |
| Paredes e enfeites | 24 a 600 | 2 a 14 |
| Moitas | 24 a 100 | 2 a 8 |
| Piso | 2 | 1 |

- Uma caixa custa 12 × `seg`² triângulos. Dividir menos é a primeira economia.
- Cada osso é uma chamada de desenho por grupo de corpos iguais. Junte no mesmo osso o que nunca se mexe separado.
- O inimigo que vem em multidão usa `light` e poucos ossos.

## 5. Texturas

- Uma folha só, de 1024x1024, para o jogo inteiro. Os materiais se repetem em quadros de 48x48; `Smooth` dobra a folha e arredonda os degraus.
- O material tem dois nomes, **padrão:rampa**, como `stone:granite`. Ele é pintado na primeira vez em que alguém pede.

| Uso | Padrões |
|---|---|
| Bichos | `skin`, `fur`, `scale`, `goo` |
| Tecido e corda | `cloth`, `stripe`, `rope` |
| Metal e máquina | `plate`, `vent`, `cable` |
| Pedra | `stone`, `rock`, `marble`, `flute` |
| Planta | `leaf`, `grass` |
| Luz | `glow`, `crystal`, `lava` |

- As rampas têm 5 tons, do escuro ao claro, e a **matiz muda** junto: a sombra nunca é a mesma cor mais escura. Estão em `Ramps.All` (`Paint.cs`); prefira uma pronta.
- Cor chapada com poucas marcas grandes. Sem ruído fino, sem degradê, sem foto.
- `glow` acende por dentro (metade do alfa é o sinal para o shader). Guarde para olhos, núcleos e tiros.
- Tiros de inimigo, tiros do jogador e itens do chão têm famílias de cor separadas. Não misture.
- O mesmo corpo com outras cores usa `Ramps.Dye`, sem modelar de novo.

## 6. Animações

- Um `Clip` mexe ossos pelo nome, então serve a todos os corpos que os têm. Prontos em `Clips.cs`; as ações de um herói são `idle`, `walk`, `attack`, `roll`, `ult`, `win` e `lose`.
- `Swing` balança, `Bob` sobe e desce, `Breathe` respira; `Turn`, `Move` e `Size` são quadros-chave de 0 a 1 do tempo do clipe.
- As poses mudam a cada 66 ms (`animationStep`, pedido do Igor). Lugar, giro e câmera são contínuos. Não corrija isso no clipe.
- Golpe: preparo curto para trás, ação rápida, volta mais lenta.

## 7. Passo a passo de um corpo novo

1. Escreva a função em `Creatures.cs`, `Captains.cs`, `Worlds.cs` ou num arquivo próprio, e ponha o nome em `Program.cs`.
2. `dotnet run --project tools/ModelGen`, depois `dotnet run --project tools/IconGen` para o retrato.
3. Veja o corpo: `dotnet run --project src/Game.Desktop -- --show e_novo,e_tank --action walk --yaw 0.5`.
4. Veja numa partida, de trás e de cima (`--chase 90` e `--above`), e em multidão.
5. Confira cada nível de distância: paredes, árvores e pedras ganham sozinhas a versão simples e a figura de longe.
6. Herói ou mapa: siga também `docs/START_SCREEN.md`.
7. `tools/test.sh`, e imagens para o Igor antes de publicar.

## 8. O que ainda pode evoluir

Ideias, nenhuma aprovada: dedos e mãos que seguram a arma, expressões do rosto por ação, materiais com desgaste próprio de cada mapa e versões simples dos inimigos para longe.
