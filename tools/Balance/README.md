# Laboratório de equilíbrio

Joga partidas inteiras sem tela, com o piloto automático no comando do movimento e uma política fixa respondendo
cartas, baús, estátuas, evoluções, loja e portal. Cada partida vira uma linha de CSV; o relatório é uma página HTML.
O jogo normal não muda: os sorteios separados (`separateStreams`) só valem dentro do laboratório.

## Comandos

```bash
make balance SCENARIO=baseline          # roda tools/Balance/scenarios/baseline.json -> artifacts/balance/baseline.csv
make balance-report SCENARIO=baseline   # gera artifacts/balance/baseline.html
```

Ou direto:

```bash
dotnet run -c Release --project tools/Balance -- run tools/Balance/scenarios/baseline.json artifacts/balance/baseline.csv
dotnet run -c Release --project tools/Balance -- report artifacts/balance/baseline.csv artifacts/balance/baseline.html
```

`BALANCE_THREADS=4` limita quantas partidas rodam ao mesmo tempo (padrão: todos os núcleos).
Cada cenário também grava `<nome>.offers.csv` com quantas vezes cada carta apareceu e foi escolhida.

## Campos do cenário

- `name`: nome do cenário, vai no CSV e nos nomes dos arquivos.
- `map`, `difficulty`: índices em `maps.json` e `difficulties.json` (0 = primeiro).
- `heroes`: ids de `monsters.json`; vazio ou `["all"]` = todos.
- `seeds` (lista) ou `seedStart` + `seedCount`: sementes das partidas. Mesma semente + mesmo cenário = mesma linha.
- `autopilot`: 0 cauteloso, 1 equilibrado, 2 ganancioso (`autopilot.json`).
- `powers`, `protocols`: builds desejadas, em ordem de prioridade. Vazio = a política joga com o que aparecer,
  preferindo melhorar o que está em nível mais baixo (armas um pouco antes dos protocolos).
- `branches`: ramo de evolução escolhido em cada estágio (`[0, 0]` = primeiro ramo nas duas).
- `maxSeconds`: tempo simulado máximo antes de marcar `timeout` (padrão 900).
- `separateStreams`: `true` (padrão) separa os sorteios de inimigos, cartas, itens e combate; só o laboratório usa isso.

## O que cada linha mede

- `outcome`: `win` (chefe derrotado e objetivo cumprido), `loss` ou `timeout`.
- `time`: tempo total da partida; `bossCalledAt`, `bossAt`, `bossWait`: quando o chefe foi chamado, quando caiu e
  quanto o relógio esperou a entrada dele.
- `evo1At`, `evo1Level`, `evo2At`, `evo2Level`: quando e em que nível cada evolução apareceu.
- `level240`, `level360`, `level450`: nível aos 4:00, 6:00 e 7:30 do relógio.
- `damage`, `damageTaken`, `lifestealHealed`: dano causado, dano sofrido e vida recuperada por roubo de vida.
- `powers`, `protocols`, `modules`: build final (`id:level` / `id:cópias`).
- `stats`, `damageBy`: atributos finais e dano por arma/ult.

Vitória é o chefe do mapa cair (com o objetivo, quando a dificuldade pede). A partida para nesse momento;
sobrevivência depois do chefe ainda não é medida.
