# Balance guide

Working notes for balance passes after the December 2026 session. Keep this file focused on **rules, decisions and what is left to do**; raw numbers and comparison tables live in `docs/BALANCE_RESULTS.md` so they only load when needed. The short operational skill is `.claude/skills/balance-lab/SKILL.md`.

## How balance must be done

- Every gameplay number lives in `content/*.json`, with a comment on its own line or after it (a test enforces comments). Prefer tuning JSON; change C# only when adding a mechanic.
- Measure every change with the balance lab before and after. Iteration: 100 seeds per hero (~1 min on 16 threads). Documented snapshot: **1000 seeds per hero** (~9 min; run it in two halves if needed). Seeds are fixed and deterministic.
- The lab runs without luck: separate RNG streams for spawns, cards, loot and combat (`Simulation.SeparateStreams`, lab only), a deterministic card/chest policy, autopilot movement. Normal play is unchanged (same single RNG stream).
- Long-term target (Igor): **45–50% win rate per hero** with the autopilot on map 1 Normal. Current milestone of this session was to bring every hero near **15%** without touching Marombyte; that was not fully reached yet (see open tasks).
- Do not touch Marombyte unless explicitly asked for that pass. Keep internal file names and ids (`protocols`, `modules`, etc.) unchanged even when names shown to players change, so saves and links keep working.
- Balance changes are made in small commits. Run `tools/test.sh rules` after changes; the full `tools/test.sh` (including screen tests) needs a display or `xvfb-run`. Never push unless the user explicitly asks in that conversation.
- The autopilot is not a human. Use the lab to flag outliers, then replay/play before big conclusions.
- Every future change must be considered in terms of balance: check effect on all heroes and on the full progression, not just the affected card or enemy.

## Megabonk-style refactor (2026-12-31, branch `megabonk-refactor`)

This pass supersedes older rules below where they conflict (see `docs/MEGABONK_REFACTOR.md` for the full spec):

- **Slots:** start with 2 weapon + 2 tome slots; co-op uses fixed 4 + 4. Account levels unlock the 3rd weapon slot then the
  3rd tome slot; the 4th of each is bought in the shop (80 Ouro) only after the 3rd is unlocked.
- **Account:** `content/account.json`; account level rises with its own XP (decision 161), won in every run; Ouro is for the shop.
  Initial unlocks: 2 heroes (`nevi`, `voltik` — the two weakest in the initial test matrix), 8/17 weapons, 11/22 upgrades. Order (`order` in `account.json`, decision 160) after the two 3rd slots:
  hero -> new weapon -> new upgrade. Level stops when everything is unlocked.
- **Draft:** equal weights for every eligible weapon/upgrade/tome; **no boost, no pity of any kind**; `Dry*` counters gone;
  rarity rolled after picking the card from the Luck table in `cards.json` (interpolated, clamped at 1000%); Light/Dark
  split uses 2/3 Semi-raro + 1/3 Raro of the shared Rare/Uncommon band. Rarity multipliers `[1, 1.2, 1.4, 1.6, 2]`.
  Weapon cards: Common rolls 1-2 attribute lines, Uncommon+ always 2; each line base `upgradeMin` (0.18) times rarity.
  Tomes roll their single stat times rarity; no multi-attribute widening.
- **Tomes/improvements:** all 22 have weight 1. `algorithm` and `malware` removed; new `tigrinho`
  ("Tenho a senha do Tigrinho") gives +8% Luck base times rarity. Drain = 0.10; Repair = 40 HP/min (0.6667/s);
  Quantity keeps fractional bonus in `Bonus["count"]` and rounds in `RecomputeStats`; Difficulty and Luck are independent.
  No chest rarity floors: every chest uses the pure Luck table.
- **Items:** 17 items with fixed rarity, **no copy cap**, converted to `kind/trigger/effect/stack/condition` data:
  linear stat items; hyperbolic proc chances (Cabo/freeze/deathBlast/doubleAttack/fatal/freeZip); conditional elite damage;
  unique revive. Sources unchanged.
- **Heroes:** one innate `passive` object per hero in `monsters.json` (name/text/effect/trigger + up to two scaling stats);
  Marombyte ult cooldown 60 s, `secondsPerKill` 0.05, leap invulnerability 0.15 s; survival `damageCurve` 6.
- **Lab:** `tools/Balance` supports `standStill`, `build`, `extraPowerSlots`, `extraProtocolSlots`, `playOn`; scenario
  `baseline-100-parado`. Current post-refactor lab snapshot (2026-12-31, 4 slots, 25 seeds/hero/build, Normal):
  no first-minute calibration yet — standstill 100 seeds/hero: Brasito 80, Voltik 52, Nevi 97, Glub 36, Zunzo 10,
  Marombyte 58 survivors out of 100 each. Normal win rates: damage 88.7%, tank 84.7%, agility 74.7% overall;
  details in `docs/BALANCE_RESULTS.md`.

## Progression and levels (state after this session)

- Caps: `maxPowerLevel` = **15**, `maxProtocolLevel` = **15**; **item copies have no cap** after the 2026-12-31 refactor (the old `maxModuleCopies` 15 was removed). The old `maxLevel` stat is no longer used by the power cap.
- Weapon card frequency (`content/cards.json`): **all eligible cards have equal weight 1** after the 2026-12-31 refactor; `powerUpWeight`, `newPowerWeight`, `newPowerBoost`, `pityWeaponAfter` and all rarity/chest pity were removed (rarity comes only from the Luck table). The 2026-12-30 measurement (Nevi 250 seeds, Desafio raw mean weapon levels 21.09, Hardcore 20.52) belongs to the old weighted/pity system and must be re-measured.
- Player-facing names: Protocolo(s) → **Melhoria(s)**, Módulo(s) → **Item/Itens**; internal files/ids stay `protocols.json`, `modules.json`.
- XP: explicit 80-entry table `xpPerLevel` in `content/balance.json` (fixed per-level requirement, quadratic curve; currently `4 + 0.4*(level-1)^2` rounded). `XpFor` reads this table. Level cap `maxLevel` = **80** per map.
- Internal vs visible level: `Player.Level` is per map, resets to 1 when travelling to the next map (`Journey.NextMap`); `Player.TotalLevel` keeps counting and drives HUD, passives, ult ranks, evolutions, missions and gold bonus. Passives and second passives use `TotalLevel`. Ult levels use `TotalLevel`. Level-up decisions/cards and XP use internal `Level`. At cap, XP is clamped to the bar.
- Evolutions: `evolutionLevels` = **[25, 35]** (checked against `TotalLevel`), still only two per run; `Stage` persists across maps.
- Run clock: `runSeconds` = **450** (7:30); the boss comes by itself at 7:30 (survival/siege). Boss life no longer scales with time: it uses `bossHpBase` (**60**, the old 7:00 moment) in `finale.json`. Minibosses still use the time moment **40 → 60** from 0:00 to **6:00** (`bossMomentRampSeconds` 360), divided by `minibossMomentDivisor` **6**, with `minibossHpBonus` **1.1** (+10%). Events in `waves.json` are at 1:30, 2:30, 3:30, 4:30, 5:30, **6:00** and 6:30 (7 events per map).
- The 6:00 event (`*_mil`) is a simple horde of **2000** random simple enemies of that map (`random: true` picks one from `horde` on each birth; no captains/weak copies; one elite carries the chest). It arrives **all at once in tight rings forming a closed circle around the hero** (`shape: circle`; `clumpGap` 4 px, tighter than the global 6.5; `alive` 2000, `seconds` 1), closing in from every side, all kinds at the same faster pace (`hordeSpeed` 1.5; `hordeHp` **2**, 8× the old 0.25 so at 6:00 common enemies take a few 30–115 hits instead of one, elites ~2,000+ HP; `hordeDamage` 0.8). Pack shapes (`clump`/`circle`) bypass the normal `enemyCap` 1000 spawning ceiling so the whole 2000 are present; wall points of a circle are pulled inward along their ray. It has its own reward system: `loot: false` means its enemies give **no XP, Bits, items or power-ups** (no loot drops at all; `NoLoot` on the enemy, inherited by splitter children), and `chestLevels: 1` means its bearer chest grants **exactly +1 level** to every player when picked up (in `PickupSystem`, adding one level's XP before opening the normal kind-0 chest options). Previously 1000 enemies with normal loot gave ~4 levels on average; the new 2000 horde gives only the fixed +1 from the chest.
- Level pacing: the old 1000-run snapshot (7:30 clock) had level ~27 at 4:00, ~35 at 6:00, ~40 at 7:00–7:30; the 2026-12-30 interim 100-seed run with the old 6:00 horde reached ~27–30 at 4:00, ~31–33 at 5:00 and ~34–39 at 6:00, with the 1st evolution around 3:00–3:45 and the 2nd around 5:15–6:00 (see `docs/BALANCE_RESULTS.md`). The new 2000 horde no longer injects XP; re-check pacing after the change.
- Travel enemy scaling still comes from `finale.json` `travel*` multipliers; it was not recalibrated after the level reset/balance changes. This is an open task.

## Bosses, minibosses and difficulty

- `finale.json`: `bossHpBase` **60** is the fixed boss life basis (the old 7:00 moment); boss HP has no time multiplier. The moment **40 → 60** (`bossMomentStart`, `bossMomentEnd`, `bossMomentStep` 30 s, `bossMomentRampSeconds` 360; 12 steps of 20/12 each) stays for minibosses, which divide it by `minibossMomentDivisor` **6** and multiply by `minibossHpBonus` **1.1**.
- The boss comes by itself when the clock ends at **7:30** (`runSeconds` = 450). At that moment with no boss called, `FinaleSystem.Siege` still brings the boss (×`siegeBossHp` 1.25) plus every miniboss of the map and starts survival. A boss called earlier keeps its fixed moment until then.
- Minibosses use the **same boss moment formula** while not in survival:
  - HP = base × `moment / minibossMomentDivisor` (**6**) × difficulty boss multiplier × trial/travel multipliers × difficulty × co-op share.
  - **No band rule** (removed 2026-12-30): each miniboss uses the full `moment / 6` on its own; `minibossGroupBonus`, `Enemy.Band` and the group split are gone. Multiple minibosses of the same event/siege are each as tough as a single one.
  - Applies to both nanochefes and captains. Survival keeps its own scaling (`SurvivalSystem.Hp`).
  - Every non-poor miniboss leaves a chest of kind 2 (powers/improvements, minimum Semi-raro), whether it came alone or with others.
- Difficulty and Luck are independent stats after the 2026-12-31 refactor: `difficulty` affects enemies/spawn/XP only, and `luck` is raised only by luck sources (Mineração, tigrinho, Pixel da Sorte, shop).

## Offers, rarity and chests

- All improvements (`protocols.json`) have **weight 1** (equal draw). `Malware` and `Algoritmo` were removed; `tigrinho` ("Tenho a senha do Tigrinho") is the single Luck tome with base +8% times rarity. Drenagem = **0.10**; Autorreparo = **40 HP/min**; no early new-power boost; Difficulty no longer adds Luck.
- `cards.json`: rarity comes only from `luckTable` (Megabonk table, linear interpolation, clamped at 1000%); there are no `rarityChances`, `moduleChances`, pity or boost fields. Each rarity roll (`Offers.RollRarity`) and item rarity (`ModuleRarity`) consumes seeded `CardRng`; card Semi-raro/Raro split the shared Rare/Uncommon band 2/3 and 1/3. Statues use `RollRarity`; items use `ModuleRarity` (4 fixed tiers).
- Item classification: current 17 items are **4 common, 4 rare, 5 epic, 4 legendary** (at least 1–2 per tier, as asked). Kernel Aberto is legendary with **+0.5% damage per character level above 1, per copy** (`damagePerLevel`, `kind: passive`); its mythic/game-breaking version is planned for V1.0.0 in `docs/V1.0.0.md`.
- Chests: every chest now shows **3 options and the player picks 1** (`Decision.PickOne`), while chest bits are granted immediately. Titles/kind:
  - kind **0** regular chest (horde bearer or other regular drop): options of **items (modules) and status (statue attributes)**; no rarity floor.
  - kind **1** boss chest: options of **powers and improvements**, `bossChestBits` = 300; no rarity floor.
  - kind **2** miniboss chest (every non-poor miniboss, alone or in a group; the band chest rule was removed): options of **powers and improvements**, `chestBits` = 60; no rarity floor.
  - All chests use the pure Luck table (a chest can offer Comum cards); horde bearer (elite, not a miniboss) treated as kind 0.
  - Chest pool is valid-only: owned powers/improvements below cap are offered even when slots are full; maxed/banned/unusable entries never appear; if no power/improvement option exists it falls back to status options (then Heal). There is no chest pity.
- `drops.json` fields: `chestOptions` 3, `chestBits` 60, `bossChestBits` 300 (no min rarity fields). Old take-all chest UI path remains for backwards compatibility (`Decision.Chest && !PickOne`), but `Offers.OpenChest` always creates PickOne chests.

## Survival (after the 7:30 clock or the boss)

Rules in `content/survival.json` and `SurvivalSystem.cs`; set 2026-12-30:

- Enemy **status multipliers** (HP, damage, speed) are frozen for a grace period, then grow in levels:
  - No boss alive when survival begins (boss beaten before survival / map already won): multipliers start at `hpStart` **1.3** and `damageStart` **1.1**, frozen for `freezeSeconds` **120 s** (2:00). At the end of the freeze the first level applies; then one more level every `stepSeconds` **60 s** (HP × `(1 + levels / hpCurve)^3`, damage with `damageCurve`; speed steps `speedStepSeconds` **60 s** over `speedRampSeconds` **300**, so 5 steps).
  - A boss is alive when survival begins (called earlier or brought by `Siege`): the bonus is reduced to the base multipliers `bossHpStart` **1.0** and `bossDamageStart` **1.0**, and the multiplier freeze lasts until **all bosses of the map are defeated**, capped at `bossFreezeSeconds` **180 s** (3:00), whichever comes first. The first level applies when the freeze ends, then one every 60 s. `SurvivalBossAtStart` and `SurvivalBossFellAt` track this and are part of the checksum.
- Only the multipliers are frozen: spawn rate, elite chance, the `survivalUp` message and survival minibosses still follow whole minutes of survival (`Minutes(sim)` unchanged).
- `SurvivalSystem.Run` still spawns minibosses and raises spawn/elite rates by survival minute; `SurvivalSystem.Hp/Damage/Speed` use the frozen/levelled clock above.
- **Survival horde comes in one block from one side:** `Survive` picks a fixed `SurvivalSide`; every normal survival enemy spawns at the ring on that side, spread in `blockColumns` 5 lanes of `blockGap` 12 px side by side and queued one behind another (`SurvivalSpawn` cycles the lanes), with `Tight = true`. Tight enemies follow the hero's flow field at the same pace, so they arrive as a marching block/queue instead of from every corner. Splitter children in survival also become tight; survival minibosses keep their `SpawnEmerging` rise near the hero. `SurvivalSide`/`SurvivalSpawn` are in the checksum.
- Speed ramp and level math are covered by `JourneyTests`; a multi-volley captain keeps its place in the floor queue (`EnemySystem`) so another captain cannot take the floor forever.

## Weapon upgrade cards (4 attributes, rarity rolled first, then 1-2 lines)

- Every power in `content/powers.json` has exactly **4 upgradeable attributes**:
  - damage and attackSpeed (common, attributes **3 and 4**);
  - two own attributes in `upgrades` (dictionary of 2 labels) ordered in `upgradeRank`: **[0] high synergy = attribute 1 (rare)**, **[1] medium synergy = attribute 2 (uncommon)**.
  - New own stat `count` is used for extra arcs/jumps/orbs/packets/beams/drops/mines (labels in `upgrades`); total count added by upgrades per weapon is capped by `upgradeQuantityMax` = 3. `cache_hole` keeps only `speed` and `range` to stay at 4.
- Offer weights: every eligible entry in `UpgradePool` has equal weight 1 after the refactor; there is no `powerUpWeight`, `newPowerWeight`, early boost or pity. `Deal` is a uniform shuffle without replacement.
- If `UpgradePool` has fewer than 3 cards (all powers at their cap, protocols maxed/capped), `LevelUp` fills the offering with **items (`ModuleCard`) and attributes (`StatCard`)**, then Heal/Bits as last resort. It never returns an empty choice.
- Weapon card rarity is rolled independently from the Luck table after the card is selected (`Offers.RollRarity`): no composition rule. Common rolls 1-2 lines from the 4-attribute pool; Uncommon or higher always rolls 2 distinct lines. Each non-count line is `upgradeMin * rarityScale[rarity]`; `count` grants +1 whole and never exceeds `upgradeQuantityMax`.
- `cards.json` weapon numbers: `upgradeMin` 0.18 base per line, `rarityScale` `[1, 1.2, 1.4, 1.6, 2]`, `upgradeQuantityMax` 3. There is no `upgradeHigh`, `upgradeReward` or `upgradeRank1Share`; `Offers.Improve` returns `(gains, rarity)` without downgrading rarity. Quantity lines are always +1 (whole) regardless of rarity by design.
- Protocol/improvement cards always give their single stat multiplied by `rarityScale[rarity]`; there is no `Widen`/`Spread` multi-attribute family effect; `upgradeOne/Two/Three` were removed.
- Tests: `tests/Game.Core.Tests/UpgradeRuleTests.cs` checks 4 attributes per weapon, that Common rolls 1-2 lines, Uncommon+ rolls 2, and gains match `upgradeMin * rarityScale[rarity]`. Quantity fractional gains from tomes accumulate in `Bonus["count"]` and are rounded into `Player.Quantity` by `RecomputeStats` (tested).

## Heroes: final state

Every hero has one innate `passive` object in `monsters.json` with `name`, `text`, `effect`, `trigger`, and up to two scaling stats (`stat/perLevel/cap`, `stat2/perLevel2/cap2`); special fields `speedToDamage`, `poseSeconds`, `coinSeconds` are active only through the matching `effect`. Current values after the 2026-12-31 refactor (base starter damage is in `content/powers.json`):

| Hero | Starter | First passive / level | Cap 1 | Second passive / level | Cap 2 |
|---|---|---:|---:|---|---:|
| Brasito | fire_arc (27) | damage +0.015 | 0.70 | crit +0.017 (Chama Crítica) | 0.68 |
| Voltik | chain (27) | moveSpeed +0.007, speedToDamage 0.5 | 0.30 | shock +0.026 (Cadeia Condutora) | 0.90 |
| Nevi | ice_orbit (13.5) | maxHp +0.6 | 25 | freeze +0.00015 (Toque Congelante) | 0.003 |
| Glub | boomerang (25) | pickup +0.02 | 0.825 | doubleAttack +0.016 (Bumerangue Duplo) | 0.60 |
| Zunzo | drone (14) | attackSpeed +0.024 | 0.80 | killCooldown +0.004 (Abate Acelera) | 0.18 |
| Marombyte | axe (11) | armor +0.02 | 0.80 | damage +0.015 (Dano de Guerra) | 0.50 |

These were tuned on 100-seed lab runs toward the 45% Desafio / 25% Hardcore targets (values in `content/monsters.json` are authoritative). Two Nevi/Marombyte-specific fixes in the last pass: the blizzard ult no longer freezes bosses/captains (`UltSystem` respects `EnemyDef.IsBig`, as normal freeze does), reducing Nevi Hardcore from 30% to 21% without lowering Desafio (41%); the autopilot does not cast Marombyte's leaping guillotine while charging an objective, which raised Marombyte with the adjusted passives to 43%/22%. With the 2000 horde arriving whole in a tight faster closed circle around the hero and hordeHp 2, final 100-seed rates: Desafio overall 43.7% (Brasito 51, Voltik 46, Nevi 45, Glub 42, Zunzo 45, Marombyte 33); Hardcore overall 21.2% (16, 26, 19, 21, 19, 26). See `docs/BALANCE_RESULTS.md`.

## Balance lab (`tools/Balance`)

- Commands:
  - `make balance SCENARIO=baseline` → `artifacts/balance/baseline.csv` + `.offers.csv`; add `BALANCE_THREADS=N` to limit threads.
  - `make balance-report SCENARIO=baseline` → HTML report from CSV.
  - Scenarios in `tools/Balance/scenarios/`: `baseline.json` (20 seeds, ~20 s), `baseline-100.json` (100 seeds, Normal), `baseline-100-desafio.json` (100 seeds, difficulty 1), `baseline-100-hardcore.json` (100 seeds, difficulty 2), `baseline-1000.json` (1000 seeds per hero, ~9 min; can split by hero in temporary scenario files).
  - Full field documentation: `tools/Balance/README.md`.
- Deterministic: same seed + scenario gives identical CSV (verify after changes). Separate RNG streams are enabled via scenario `"separateStreams": true` (default).
- Policy (tools/Balance/Policy.cs): picks power/protocol upgrades by level priority, scores chest options, visits structures, uses chest options, answers evolution with branches `[0,0]`, buys from download tower etc. It is a fixed scripted player, not a human. Keep it in sync when adding new card/chest kinds.
- Metrics per run: outcome/win (boss defeated + objective; stops at first `Victorious`), time, level at 240/360/450, evolution time/level, damage, damage taken, lifesteal healed, boss call/defeat times, final powers/protocols/modules/stats/damageBy; offers and picked counts aggregated in `.offers.csv`.

## Open tasks (next balance passes)

1. **Rebalance the 2026-12-30 rule changes** (boss moment 40→60 maxing at 6:00 with 7:30 clock, 2000-enemy lootless random horde at 6:00 (+1 level chest) + 6:30 event, no band miniboss rule, evolution 2 at 35, survival freeze and block horde): the 100-seed lab is at **82.3%** on Normal, **40.2%** on Desafio and **22.5%** on Hardcore overall (Hardcore: Nevi 53%, Glub 26%, Brasito 18%, Marombyte 14%, Voltik 13%, Zunzo 11%). Most wins now happen after 7:30 during survival; the 1000 horde then added many levels/bits (later replaced by the 2000 lootless horde with a fixed +1 level chest). Bring every hero back toward the 45–50% target with balanced changes, leaving Marombyte untouched unless asked; confirm with 1000 seeds when stable. Previous 1000-run snapshot (before these rules): overall 13.0%, Voltik 9.0%, Nevi 11.7%, Glub 15.8%, Brasito 14.2%, Zunzo 13.4%, Marombyte 13.9%.
2. **Long-term target 45–50% per hero** on map 1 Normal with autopilot. Use lab layers to find outliers: weapons/pairs, protocols, items, synergies; examine offer frequencies and card rarity distribution. Chest option strength (one of three) may need buffing if raising the overall level.
3. **Test Persistência (duration)** effect; only touch its weight/value if it shows up as an outlier. Also monitor quantity (`combat.json` `quantityMax` 5, `quantityDamage` 1) and lifesteal after rarity/chance changes.
4. **Recalibrate travel maps (2 and 3)**: internal level reset to 1, visible level kept; enemy HP/damage multipliers (`finale.json` travel*) need lab measurement with journey scenarios.
5. **Recalibrate XP table** if pacing drifts: the clock ends at 7:30 (`runSeconds` 450) and the table targets level 40 around 7:00; the old 1000-enemy horde added many levels; the current 2000-enemy horde gives no XP and only +1 level at its chest. Re-check pacing after tuning the event.
6. **Full screen test suite**: run `tools/test.sh` (rules + menus + graphics + run + rest); rules now have **495** tests passing. Screen groups need a display (this environment has one at `:0`).
7. **V1.0.0** (not part of 0.5 balance): mythic rarity, item distribution 8 common / 5 rare / 4 epic / 3 legendary / 2 mythic, mythic total-item cap 10 with random removal (legendaries/mythics kept preferentially), Kernel Aberto mythic cap 5 game-breaker, random passives. See `docs/V1.0.0.md`.

## Key files touched in the session

`content/balance.json`, `content/cards.json`, `content/combat.json`, `content/drops.json`, `content/finale.json`, `content/monsters.json`, `content/modules.json`, `content/powers.json`, `content/protocols.json`, `content/strings.json`, `content/shop.json`, `content/deals.json`; `src/Game.Core/{Simulation,State,Offers,Content,Tuning,Journey,Profile,Cheats,Deals}.cs`, `src/Game.Core/Systems/{LevelSystem,Spawning,SpawnSystem,WaveSystem,FinaleSystem,DeathSystem,PickupSystem,StructureSystem,DamageSystem,SurvivalSystem,WeaponSystem,UltSystem,EnemySystem,PlayerSystem,Skeletons,EventSystem}.cs`; `src/Game.Engine/{Hud,Reveal,Screens,WorldView}.cs`; `tests/Game.Core.Tests/{UpgradeRuleTests,LevelRuleTests,ChestTests,LuckTests,JourneyTests,SettingsTests,SimulationTests,WaveTests,BossAreaTests}.cs`, `tests/Game.Screen.Tests/ScreenTests.cs`; `tools/Balance/**`; `docs/V1.0.0.md`, `docs/BALANCE_RESULTS.md`.


## 2027-01-01 — Damage, boss life and hero level rules
- Enemy damage = `def.Damage × (1 + Dificuldade) × FormationDamageGrowth^over × mapDamage` (removed `damagePerMinute` time term). Mode `enemyDamage`: Normal **0.75**, Desafio **1.0**, Hardcore **1.25**.
- Boss HP = `def.Hp × bossHpBase (60) × mode bossHp × trip/players/towers (no time multiplier)`. Miniboss HP keeps the time moment / 6 and gets `minibossHpBonus` **1.1** (+10%). Normal enemies get `normalHp` **1.1** (+10%).
- Every hero gains `hpPerLevel` (**1**) max HP for each level above 1. Armor is capped at `armorMax` (**0.99**, 99%) — 100% is impossible.
- Item texts distinguish movement speed (`velocidade de movimento`) and attack speed (`velocidade de ataque`); chests/level-ups/downloads do not offer two options with the same stat; new common `turbo` item reduces ult cooldown by 2 s per copy.
## 2027-01-01 — Lifesteal like Megabonk
- Lifesteal is no longer a chance for one point only: each 100% guarantees 1 HP per hit and the fraction is a chance for one extra point (0.4 = 40% for 1 HP, 1.4 = 1 guaranteed + 40% for a second, 2.0 = 2 guaranteed). Every hit can trigger it, capped by Max HP.

- Raio em Cadeia: own upgrades are Saltos extras and Sobrecarga (damage), no range upgrade; every jump is capped within chainReach (90 px from the hero) so it cannot hit off-screen enemies.

## 2027-01-02 — Early game: no one-shot (bat exception), slower level-1 weapons, and recovery buff
- The bat (`swarm`) is the only enemy allowed to die in one hit. Every other level-1 base hit must leave at least 1 HP on the weakest non-bat early enemy: the small `chaser` skeleton on map 1 Normal at 0 s (**12 × 1.1 × 0.8 = 10.56 HP**). Base `damage` in `content/powers.json` was scaled by **0.28**: highest is `mines` **9.24** (leaves 1.32 HP); `compress` is 6.16 + 8% max HP = **7.01**; every other weapon is at most **7.71**. This covers base hits, not critical hits.
- Level-1 `cooldown` values in `powers.json` are multiplied by **1.5** for all weapons except `ice_orbit`, which is **0.8 s** (×2.0 from its 0.4 base). `orbitSpeed` in `combat.json` went from 3.2 to **1.6 rad/s** (half). The Ice Orbit values were lowered further after the damage/card buffs, because ×1.5 with orbitSpeed 2.133 left Nevi surviving the 60 s standstill test.
- Recovery buffs: `cards.json upgradeMin` **0.18 → 0.26** (0.30 was tried and left 1/1200 standstill survivor, so kept at 0.26); `protocols.json` Potency **0.08 → 0.11**, Clock **0.075 → 0.10**; `modules.json` Coffee **0.2 → 0.3**, Battery **0.08 → 0.12**.
- Final standstill test (map 1 Normal, 60 s, 200 seeds per hero): **0/1200 survivors** (average death 15.4–18.1 s per hero).
- Final measured matrix (25 seeds per hero per build, 4 weapon + 4 improvement slots, map 1): Normal **230/450 = 51.1%** (damage 62.0%, tank 43.3%, agility 48.0%), Desafio **55/450 = 12.2%** (20.0%, 5.3%, 11.3%), Hardcore **24/450 = 5.3%** (6.0%, 2.7%, 7.3%). The first early-game pass (damage ×0.22, no bat exception, no buffs) had measured 26.7% / 3.8% / 0.7%; before the early-game pass it was 93.3% / 63.6% / 38.4%. Full tables in `docs/BALANCE_RESULTS.md`.
