# Megabonk-style refactor — specification

Status: **implemented in phases on branch `megabonk-refactor` (2026-12-31).** The later/deferred items stay listed at the end.
This file is the reference for the refactor asked for by Igor on 2026-12-31, based on the Megabonk systems documented
during the planning conversation. Keep this file up to date when a decision changes.

## Branch, rules and delivery

- Start from updated `main`; for every task open a new branch with a git worktree in the same parent directory
  (`~/code/monstro-de-dados-2-<task>`), leaving the main checkout untouched (rule already in `CLAUDE.md`).
- This work lives on branch `megabonk-refactor` and its worktree `/home/igor-dev/code/monstro-de-dados-2-megabonk-refactor`.
- The interrupted first-minute calibration is parked on branch `balance-primeiro-minuto` (commits `57a40b2`, `70bf57b`
  plus uncommitted edits in `content/powers.json`, `content/combat.json`, `content/cards.json`). Do not mix it into the
  refactor; it stays untouched until the refactor's own calibration phase.
- Igor explicitly allowed `git push` **only on the task branch**. Never merge or push into `qa` or `main` without a new
  request. Never use `[skip ci]` on `qa`.
- Work in larger blocks and review nearer the end; still keep commits small and the project compiling/tests green.
- Every gameplay number lives in `content/*.json` with a comment on its own line (or after it); a test enforces comments.
  Internal ids, file names and save keys stay unchanged unless a migration is explicitly part of the change.
- Simulation stays deterministic with explicit seeded RNG, events/command buffers, no per-frame allocations, and co-op
  checksum covering all new run state. Preferences/shop/account state live in the profile, not in the run checksum.
- Do not add dependencies without asking.

## Goals

Make the game's build system closer to Megabonk's:

1. **Weapons and Tomes/Improvements** have no fixed rarity. Every eligible pool entry has equal weight. A card's rarity is
   rolled after it is picked and multiplies the gains; it is not derived from attribute composition.
2. **Items** are a separate system from weapon/tome slots: fixed rarity per item, unlimited copies, and varied passive
   effects (stats, hyperbolic chances, triggers, conditionals) instead of almost only flat attributes.
3. **Heroes** each have one unique innate passive (not an item), kept in `monsters.json`, with real mechanics and identity
   preserved from their current passives.
4. **Luck** is meaningful as the rarity engine: no pity/guaranteed rarity or weapon mechanics mask it. Luck only shifts
   rarity rolls; rarity multiplies the gain. Difficulty and Luck are independent stats.
5. **Account progression** is simplified and automatic: permanent Ouro (`chips`) raises account level and unlocks content
   one thing at a time; slot upgrades are visible in the shop.
6. Fix the known broken Marombyte/Tank interaction during the refactor.

## 1. Weapons and Tomes draft (level-up)

### Slots

- Start with **2 weapon slots** (1 starting weapon + 1 open) and **2 tome/improvement slots**.
- Maximum is **4** of each.
- The **3rd weapon slot** and **3rd tome slot** are unlocked by account level progression (3rd weapon comes first, then
  the 3rd tome).
- The **4th weapon slot** and **4th tome slot** are bought in the shop with Ouro, and only become available after the
  corresponding 3rd slot is already unlocked.
- Co-op: fixed **4 weapon + 4 tome slots** for every seat, to simplify (no slot-choice UI dependency for slots).
- Current values to change: `content/balance.json` `powerSlots`/`protocolSlots` start at 2; profile/shop logic;
  `content/coop.json` `slotChoices` becomes fixed 4 or is replaced by a fixed rule.

### Pool and selection

- Active pool at level-up:
  - while any weapon/tome slot is open: all unlocked, non-banned weapons/tomes plus the owned ones as upgrades;
  - once all slots of that kind are filled: only upgrades of equipped weapons/tomes;
  - banned entries are removed before rolling.
- **Every eligible entry has equal weight `1 / N`**. Remove separate weights/boost for weapon upgrades and new weapons:
  - remove `powerUpWeight` (was 0.085), `newPowerWeight` (was 1) or fix all weights at 1;
  - remove `newPowerBoost` and `newPowerBoostUntil`;
  - improvements (`protocols.json`) all already have weight 1 after the earlier parked pass; keep weight 1 (or remove field
    if the engine treats all equal).
- **No pity / no guarantees at all**:
  - remove `pityWeaponAfter`, `pityRareAfter`, `pityRareGuarantee`, `pityRareStep`, `pityLegendAfter`, `pityChestAfter`;
  - remove `DryRare`, `DryLegend`, `DryWeapon`, `DryChest` and their `Settle`/checksum/bookkeeping;
  - remove `KeepWeaponsComing`, the special boost branch in `Offers.Deal`, and chest `owed` Epic forcing;
  - remove/update tests and `docs/BALANCE.md` tied to these mechanics.
- Rarity is rolled **after** the card is chosen, using the Luck table (below). A card's rarity is independent of its
  attributes.
- Weapons:
  - all weapons keep their own attribute pool (currently damage, attackSpeed + two own attributes);
  - Common rolls **1 or 2** stat lines; Uncommon or higher always rolls **2**;
  - remove the old composition rule (rarity decided by which attributes a card has);
  - rarity multiplier applies to the rolled gains: **Common 1.0×, Uncommon 1.2×, Rare 1.4×, Epic 1.6×, Legendary 2.0×**.
- Tomes:
  - roll **1 stat** (their own) with base value; card rarity multiplies the gain by the same table.
  - Luck does not multiply a tome's stat directly; Luck only changes the probability of rolling higher rarity cards.
- Remove `rarityScale`/`upgradeReward` duplication only after consolidating into one documented multiplier set; current
  `rarityScale` is already `[1, 1.2, 1.4, 1.6, 2]`, current `upgradeReward` is `[1, 1.1, 1.2, 1.3, 1.5]` and changes to
  the doc table `[1, 1.2, 1.4, 1.6, 2]`.

### Luck table

Use the Megabonk-style table in `content/cards.json` (or a dedicated card-rules section), interpolated linearly between
the listed points and **clamped at 1000%** (no extra effect above that):

| Luck | Common | Rare/Uncommon (shared) | Epic | Legendary |
|---:|---:|---:|---:|---:|
| 0% | 75.68% | 16.22% | 6.49% | 1.62% |
| 100% | 62.43% | 20.39% | 12.43% | 4.74% |
| 500% | 33.80% | 21.54% | 25.62% | 19.04% |
| 1,000% | 19.20% | 17.69% | 30.42% | 32.69% |

- Card rarities in our UI have five labels (`Comum`, `Semi-raro`, `Raro`, `Épico`, `Lendário`); the Megabonk table has
  Common / Uncommon+Rare shared / Epic / Legendary. Map the shared 16.22% etc. across our Semi-raro/Raro labels in a
  fixed documented way (e.g., split or merge labels) before implementation and keep labels/tests consistent.
- This table applies to both level-up cards and item/chest rarity (same luck source: player's `luck` stat).

### Tomes content alignment and new Luck tome

Current `content/protocols.json` (23 entries) is already nearly the 23 Megabonk Tomes:

- Base values that match the document: XP 7%, attack speed 7.5%, damage 0.08, crit 7%, quantity 1, size 10%, maxHp 25,
  shield 25, armor 12%, thorns 15, duration 15%, pickup 75%, evasion 10%, move speed 15%, bits/chips 12%, knockback 20%,
  projectile speed 15%, random stat.
- **Drenagem (`drain`)**: change base from 0.05 to **0.10** (+10% lifesteal, Bloody Tome).
- **Autorreparo (`repair`)**: change base from 0.4 HP/s to **0.667 HP/s (40 HP/min)**; keep units/comments clear.
- **Quantidade (`multitask`)**: rarity values in the doc are fractional (1.2/1.4/1.6/2). Decide and document how fractional
  quantity accumulates/rounds (prefer preserving fractional progress until an integer is granted; test it). To settle in
  the item/tome implementation and lab.
- **Malware (`malware`) and Algoritmo (`algorithm`) are removed and replaced by one new improvement**:
  - new internal id **`tigrinho`** (create a new id; old ids removed; migrate saves/builds — see migration);
  - display name **"Tenho a senha do Tigrinho"**;
  - effect: **+8% Luck base** (0.08), with rarity multiplier applying: 8 / 9.6 / 11.2 / 12.8 / 16%;
  - text: `+{0}% de sorte`; family empty, weight 1; new icon in `IconGen` (`protocol_tigrinho`);
  - there is no longer any level-up Tomo that raises Difficulty (no Cursed Tome); Difficulty only comes from intentional
    interactions (Mining tower, etc.).
- `Malware` removal also means the current automatic `Difficulty → Luck` coupling in `Simulation.RecomputeStats`
  (`s.Add("luck", s["difficulty"])`) must be removed. Difficulty affects enemy strength/spawn/XP, not Luck. Review
  `Offers.Told` special-case for `difficulty` and screen tests accordingly.
- Crit/Overcrit already works as tiers beyond 100% (`critMultipliers`); evasion already uses diminishing returns
  (`evasion / (evasion + EvasionConstant)`); armor already uses percentage mitigation; lifesteal can exceed 100% and
  heals per hit. Keep these and document in `docs/BALANCE.md`; adjust values only where the doc above says.

## 2. Items (`content/modules.json`, internal id/file stays)

### Rules

- **17 existing items converted**, same internal ids and save compatibility, same theme (files/bugs/hardware/network).
- Item **rarity is fixed per item** (4 tiers: Comum, Rara, Épica, Lendária). No Common/Legendary variants of the same item.
- **No copy cap**: remove `maxModuleCopies`/`ModuleAtCap` limit and its validation; unlimited copies can stack. Watch
  performance and balance in the lab.
- Item drops use the **same Luck table** as cards:
  1. roll rarity from the Luck table;
  2. pick uniformly among the items of that rarity.
- **All chest rarity floors are removed** (`chestMinRarity`, `minibossChestMinRarity`, `bossChestMinRarity` and
  `ModuleLeast` clamping), including boss/miniboss chests; every chest uses the pure Luck table.
- Keep existing item sources: Zip, Download tower, regular chest, Copier, arena free module. No new map interactables or
  world objects in this refactor (future task). Anvil/Credit Card/Key style **economy/draft-modifying** effects are a later
  phase too; first wave covers stats, hyperbolic chance, triggers and conditionals.
- Items are independent from weapon/tome slots and stack on the character (no slot limit), as in Megabonk.

### Effect model (new data-driven engine)

Extend `ModuleDef` (and shared passive effect definitions for heroes) with JSON-driven fields; keep old stat items working:

- `kind`: `stat` | `chance` | `proc` | `conditional` | `aura` | `passive` (first wave: `stat`, `chance`, `proc`,
  `conditional`; `aura`/`passive` can be added when needed).
- `trigger` for `proc`: `onHit`, `onKill`, `onHurt`, `onRoll`, `onPickup`, `onChest`, `periodic`, `onDraft`/`onLevelUp`
  (the last ones later for Anvil-style effects).
- `stack`: `linear`, `hyperbolic` (`1 - (1 - p)^copies` or equivalent diminishing-return curve), `perCopy`, `unique`.
- Effect parameters and values in JSON with comments; generic dispatch in `Game.Core` using existing subsystem hooks
  (damage, death, hurt, chest, etc.). No per-item C# branches; effects must be deterministic and included in checksum
  if they hold cooldown/state.
- `Builds.Worth`/lab policy must understand the new item kinds (or at least score them by declared tags/weights).

### Conversion intent for current 17 items (details finalized in phase)

- Keep as stat items: Pente de Memória (`ram`), Pilha (`battery`), Cooler (`cooler`), Pixel da Sorte (`lucky`),
  Cookie (`cookie`), Café do Dev (`coffee` tradeoff).
- Convert to varied effects: Cabo Desencapado (chain shock), Pasta Congelada (hyperbolic freeze chance), Lixo Eletrônico
  (death blast trigger, 3×?), Processador Duplo (double attack / hyperbolic or proc), Placa de Captura (conditional vs
  elites), Erro Fatal (fatal chance conditional/proc), Ponto de Restauração (`unique` revive), Chave de Acesso (free chest
  — initially maybe hyperbolic chance; economy interaction later), Copiar e Colar (+quantity with fractional/cap rules),
  Loop Infinito (kill cooldown reduction passive).
- Add only the item variety needed to cover the chosen effect categories; no need to copy all 85 Megabonk items or names.
- Icons: any new item id needs an icon in `IconGen`.

> **Limit noted in the code review (round 2, R2-5):** the `trigger` field of the passives is checked against the vocabulary
> `onHit/onAttack/onKill/onHurt/periodic`, but the behaviour still comes from the attributes and from `effect`
> (`crit_fire`, `speed_to_damage`, `freeze`, `double_attack`, `kill_cooldown`, `pose_coin`). Changing only the `trigger` does
> not change the mechanic; a generic dispatch by trigger is left for a later phase.

## 3. Heroes and innate passives (`content/monsters.json`)

- Each hero has **one unique innate passive**, data-driven inside `monsters.json` (no item dependency), keeping the
  hero's current identity; convert the current two per-level stat passives into this one passive with mechanic + scaling.
- Include the passive definitions in the same refactor as items (shared effect vocabulary where it fits).
- Current identities to preserve:
  - **Brasito** (`fire_arc`): damage/crit identity, crit/fire mechanic.
  - **Voltik** (`chain`): moveSpeed → damage (`speedToDamage`), chain shock.
  - **Nevi** (`ice_orbit`): maxHp and freeze/slow identity.
  - **Glub** (`boomerang`): pickup and double attack / double boomerang identity.
  - **Zunzo** (`drone`): attack speed and kill-cooldown identity.
  - **Marombyte** (`axe`): armor, Pose, coin, guillotine ult identity (and see fix below).
- Heroes move into account-level progression (see next section).

### Known Marombyte/Tank issue to fix in this refactor

Diagnostic measurements from the planning session (baseline branch, 3 seeds unless noted) found:

- Tank build with 4 weapons had ~29/30 wins with 3 slots and 30/30 with 4 slots on the 5-seed sample; Marombyte Tank 4
  weapons was 20/20 wins and survived 1500 s after victory easily (4/5 reached 1500 s, one died at 1360 s).
- Even with protocols/weapon upgrades/module copies ablated, Marombyte Tank (all-off: protocolSlots=0, maxPowerLevel=1,
  maxModuleCopies=1) survived ~1339-1445 s with his ult, versus ~783-865 s with the ult disabled or changed from
  `guillotine` to `storm`: **Sentença Final's leap invulnerability plus the per-kill cooldown reduction creates a
  near-permanent invulnerability loop** when many enemies die (`secondsPerKill` 0.25, cooldown reset by kills, each leap
  grants `seconds + hurtSafety` invulnerability).
- Disabling only this ult still left normal Tank Marombyte alive at 1500 s with huge damage taken (~20,641 vs 1,079
  with ult): **stacked defense protocols (armor/evasion/shield/regen/lifesteal/thorns at level 15) + survival scaling**
  is a second layer. Removing any single defense stat did not fix it; tank build consistently selects all of them.
- Increasing only the ult cooldown from 50 to 60 s did **not** fix it in diagnostics (all 3 seeds still alive at 1500 s);
  diagnose/propose combined fix (limit invulnerability per leap or cooldown reduction, cap/decay defense stacking,
  and/or review survival scaling) in this refactor.

## 4. Account progression, shop and saves

- **Account level currency:** permanent **Ouro** (`chips`, the shop currency), not in-run Fichas (`bits`). Old saves
  convert accumulated Ouro into an account level (not reset to max; Q39 = convert gold).
- **Starting unlocks:** at least **2 heroes**; about **half of weapons** and **half of improvements/tomes** unlocked
  initially (exact list/order proposed in JSON first implementation commit, Igor can adjust).
- **Every account level unlocks exactly one thing**, cycle:
  `3rd weapon slot → 3rd tome slot → character → new weapon → new tome → repeat`.
  After the two 3rd slots are done, only `character → new weapon → new tome` repeats.
- **4th weapon/tome slots** are shop purchases with Ouro and only become available after the corresponding 3rd slot is
  unlocked by account level. Costs and requirements are proposed in JSON first, adjusted later.
- When everything is unlocked, account level **stops increasing** (no infinite level).
- Co-op uses fixed 4 weapon + 4 tome slots for all seats.
- Existing hero unlock conditions/missions are replaced by account progression; preserve map/difficulty progression and
  migrate old saves (existing progress -> earned account level; unlocked content preserved as far as possible).
- Define profile fields + checksum exclusions carefully; shop UI shows unlocked/locked items and account level.

## 5. Verification and balance criteria

- After the refactor, run `tools/test.sh rules` (and screen tests when UI changes need them), plus deterministic lab
  checks; update `docs/BALANCE.md`, `docs/BALANCE_RESULTS.md`, `docs/DECISIONS.md` as rules change.
- Final balance criteria requested by Igor (details deferred to balance phase after refactor):
  - **25 seeds per build per character** (builds: damage, tank, agility) on first map;
  - maximum win-rate ceilings: **80% Normal (Fácil), 40% Desafio (Intermediário), 20% Hardcore (Expert)**; exact
    per-combo vs aggregate interpretation and minimum targets to be calibrated later;
  - **25 runs per character standing still** must yield **0% survival up to 60 s** (no standing-still hero survives
    the first minute);
  - redo first-minute calibration after refactor; previous calibration is not carried over.
- Lab must support builds with new passives/items and no-pity draft; add scenarios for 3 builds × 6 heroes and
  standstill 100 s test as needed.
- Break existing `greedy`/policy dependencies? Keep lab deterministic; builds auto-pick must be deterministic.

## 6. Implementation phases (larger blocks, review nearer end)

1. **Foundation:** data schema for item/passive effects and stack modes; remove item copy cap; generic effect hooks in
   `Game.Core`; ensure old stat items still load and tests/checksum cover new state; update content validation comments
   rules.
2. **Draft/tomes/items conversion:** remove pity/boost/unequal weapon weights; implement Luck table and rarity-after-pick;
   change weapon stat-line rule and multipliers; remove chest floors; convert 17 items to mixed effect set; add
   `tigrinho`, align Drenagem/Autorreparo/Quantidade, remove Malware/Algorithm and Difficulty→Luck coupling; icons and
   strings; migrate saves/builds.
3. **Hero passives + Marombyte/Tank fix:** one innate passive per hero in `monsters.json`; shared engine; fix ult/
   defense/survival interaction; tests.
4. **Account progression + slots/shop:** account level from permanent Ouro, old-save conversion, initial unlocks,
   one-unlock-per-level cycle, 3rd slots by account level and 4th slots in shop after 3rd, co-op fixed 4, shop UI/data.
5. **Later/explicitly deferred:** economy/draft-modifying items (Anvil, Credit Card, Key), map/interactable changes
   (Beacon/pots/secrets), final lab calibration against the criteria above.

## Implementation status (2026-12-31)

Done in this branch:
- Draft/luck: Luck table in `content/cards.json` (interpolated, clamped at 1000%), no pity/boost, equal weights, rarity rolled after
  selection, weapon cards Common 1-2 lines / Uncommon+ 2, rarity multiplier `[1, 1.2, 1.4, 1.6, 2]`.
- Tomes: `malware` and `algorithm` removed, `tigrinho` ("Tenho a senha do Tigrinho") added (+8% luck base), Drain 10%,
  Repair 40 HP/min; Difficulty no longer raises Luck; chest rarity floors removed.
- Items: no copy cap; 17 items converted to `kind/trigger/effect/stack/condition` data; hyperbolic chances for shock/freeze/
  deathBlast/doubleAttack/fatal/freeZip; conditional elite damage; unique revive; stats remain linear.
- Heroes: one `passive` object per hero in `monsters.json` with name/text/effect/trigger/scaling; Marombyte ult cooldown 60 s,
  kill cooldown 0.05, leap invulnerability 0.15 s, survival damage curve 6.
- Account: `content/account.json` and `Account.cs`; 2 initial heroes, 8/17 initial weapons, 11/22 initial upgrades; account level
  from `GoldEarned`; cycle 3rd weapon slot -> 3rd upgrade slot -> hero -> weapon -> upgrade -> repeat; 4th slots in shop
  (cost 80, after 3rd); co-op fixed 4 slots; old saves convert current Gold to `GoldEarned` and migrate old improvement ids.
- Lab: `tools/Balance` supports `standStill`, `build`, `extraPowerSlots`, `extraProtocolSlots`, `playOn` and the
  `baseline-100-parado` scenario.

Deferred as agreed: economy/draft items (Anvil, Credit Card, Key), map/interactable changes, exact balance criteria
calibration (25 seeds/build/hero ceilings 80/40/20% and 25 standstill runs), final first-minute weapon calibration.

## 7. Open details to propose in the implementation and adjust with Igor

- Exact initial unlocked heroes/weapons/tomes and unlock order (proposal: 2 heroes, ~half weapons/tomes; JSON-driven).
- Account level Ouro thresholds/curve; conversion formula for old saves; slot prices/requirements.
- Exact effect definitions/numbers/names for converted 17 items and any fill items; fractional quantity rounding rule.
- How old builds/saves referencing removed `malware`/`algorithm` migrate to `tigrinho` (and whether any blocked/banned
  flags need migration).
- How much of `docs/BALANCE.md` / `DECISIONS.md` to update as each phase lands; add decisions for the new systems.

## 8. Useful references

- `content/powers.json`, `content/protocols.json`, `content/modules.json`, `content/cards.json`, `content/drops.json`,
  `content/balance.json`, `content/shop.json`, `content/coop.json`, `content/monsters.json`, `content/strings.json`,
  `content/statue.json`.
- `src/Game.Core/Offers.cs`, `Simulation.cs`, `State.cs`, `Content.cs`, `Builds.cs`, `Profile.cs`, `Deals.cs`,
  `Systems/{WeaponSystem,UltSystem,DeathSystem,PlayerSystem,DamageSystem,Spawning}.cs`, `Map.cs`.
- `src/Game.Engine/Tune.cs` / screens for shop/account UI; `tools/IconGen` for new icons; `tools/Balance` for lab.
- `docs/BALANCE.md`, `docs/BALANCE_RESULTS.md`, `docs/DECISIONS.md`, `docs/V1.0.0.md`.
