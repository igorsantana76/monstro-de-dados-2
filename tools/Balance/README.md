# Balance lab

Plays complete runs without a screen: autopilot moves, a fixed policy answers cards, chests, statues, evolutions,
shops and portals. Every run becomes one CSV row; the report is one HTML page. Normal play is unchanged: separate
draws (`separateStreams`) are only enabled inside the lab.

## Commands

```bash
make balance SCENARIO=baseline          # runs tools/Balance/scenarios/baseline.json -> artifacts/balance/baseline.csv
make balance-report SCENARIO=baseline   # builds artifacts/balance/baseline.html from the CSV
```

Or directly:

```bash
dotnet run -c Release --project tools/Balance -- run tools/Balance/scenarios/baseline.json artifacts/balance/baseline.csv
dotnet run -c Release --project tools/Balance -- report artifacts/balance/baseline.csv artifacts/balance/baseline.html
```

`BALANCE_THREADS=4` limits how many runs go at once (default: all cores). Each scenario also writes
`<name>.offers.csv` with how many times each card was offered and picked.

## Scenario fields

- `name`: scenario name, used in the CSV and file names.
- `map`, `difficulty`: indexes in `maps.json` and `difficulties.json` (0 = first).
- `heroes`: ids from `monsters.json`; empty or `["all"]` = every hero.
- `seeds` (list) or `seedStart` + `seedCount`: run seeds. Same seed + same scenario = same row.
- `newAccount`: the first run of a new account, with only its starting kit; also prints the XP and the panels of the comic it opens (`first-run.json`).
- `autopilot`: 0 cautious, 1 balanced, 2 greedy (`autopilot.json`).
- `powers`, `protocols`: desired builds in priority order. Empty = the policy plays with what appears,
  preferring upgrades of the lowest-level owned items (powers slightly before improvements).
- `branches`: evolution branch chosen at each stage (`[0, 0]` = first branch both times).
- `maxSeconds`: simulated time limit before marking `timeout` (default 900).
- `separateStreams`: `true` (default) splits enemy, card, loot and combat draws; lab only.
- `standStill`: `true` makes the hero stand still (no movement, dash or ult; attacks and card picks still happen).
- `build`: automatic build id from `builds.json` (`damage`, `tank`, `agility`, `random`); empty uses the scripted lab policy.
- `extraPowerSlots`: extra weapon slots on top of `balance.json` (2 + this = total, up to 4).
- `extraProtocolSlots`: extra improvement slots on top of `balance.json`.
- `playOn`: `true` keeps playing after the map is won, choosing to stay in survival instead of leaving by the portal.

## What each row measures

- `outcome`: `win` (boss defeated and objective met), `loss` or `timeout`.
- `time`: total run time; `bossCalledAt`, `bossAt`, `bossWait`: when the boss was called, when it fell and how much
  clock time the entrance waited.
- `evo1At`, `evo1Level`, `evo2At`, `evo2Level`: when and at which level each evolution appeared.
- `level240`, `level300`, `level360`: level at 4:00, 5:00 and 6:00 of the map clock (the clock ends at 6:00).
- `damage`, `damageTaken`, `lifestealHealed`: damage dealt, damage taken and health healed by lifesteal.
- `powers`, `protocols`, `modules`: final build (`id:level` / `id:copies`). `powersAtBoss`: weapon levels when the boss was first called.
- `stats`, `damageBy`: final stats and damage per power/ult.

A win is the map boss falling (with the objective when the difficulty requires it). The run stops at that moment;
post-boss survival is not measured yet.

## Scenarios included

- `baseline.json`: 6 heroes × 20 seeds (quick, ~20 s).
- `baseline-100.json`: 6 heroes × 100 seeds on Normal (~1 min).
- `baseline-100-desafio.json`: 6 heroes × 100 seeds on difficulty 1 (Desafio).
- `baseline-100-hardcore.json`: 6 heroes × 100 seeds on difficulty 2 (Hardcore).
- `baseline-1000.json`: 6 heroes × 1000 seeds (~9 min on 16 threads; may be split by hero into temporary files).
