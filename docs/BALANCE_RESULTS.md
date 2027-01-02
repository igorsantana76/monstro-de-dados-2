# Balance results

Numbers measured with the lab on map 1 (Cabos / Campos da Aurora), Normal, balanced autopilot, no forced build (scripted policy picks cards and best chest option), separate RNG streams. Win = boss defeated with objective met; run stops at `Victorious`.

## Interim after the 2026-12-30 rule changes — 100 runs per hero (600 runs)

Rules for this measurement: run clock 7:30, boss/miniboss moment **40→60** reaching maximum at **6:00** and staying 60 to 7:30, 7 events per map including the new **6:00 horde of 1000 random simple enemies** (chest on its elite) and the 6:30 event, no miniboss band rule (moment/6 each, all drop kind-2 chests), 2nd evolution at level 35, survival multiplier freeze/base rules and block horde (survival is after the victory condition except when a boss is still alive during survival; the lab counts `Victorious` whenever the boss falls). Scenario `baseline-100` (seedStart 1, 100 seeds per hero), map 1 Normal, autopilot 1, separate streams. Interim 100-seed check; the earlier 1000-seed snapshot is from the previous rules.

| Hero | Wins | Win rate | Avg time | Lv 4:00 | Lv 5:00 | Lv 6:00 | Evo 1 | Evo 2 | Avg damage | Avg taken | Avg lifesteal |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Brasito | 87/100 | **87.0%** | 512 s | 27.6 | 31.1 | 35.3 | 206 s | 360 s | 618,274 | 246 | 17 |
| Voltik | 73/100 | **73.0%** | 526 s | 26.7 | 30.9 | 35.0 | 217 s | 358 s | 643,656 | 267 | 26 |
| Nevi | 93/100 | **93.0%** | 650 s | 27.2 | 30.9 | 34.9 | 217 s | 361 s | 1,501,573 | 567 | 233 |
| Glub | 76/100 | **76.0%** | 525 s | 29.8 | 33.2 | 38.6 | 181 s | 314 s | 687,075 | 327 | 25 |
| Zunzo | 76/100 | **76.0%** | 530 s | 26.1 | 30.2 | 34.3 | 225 s | 362 s | 701,151 | 315 | 60 |
| Marombyte | 89/100 | **89.0%** | 604 s | 28.8 | 31.9 | 36.7 | 195 s | 336 s | 1,091,211 | 219 | 76 |

Overall **494/600 = 82.3%**. `baseline-100` results: `artifacts/balance/baseline-100.csv` (local, ignored by git). The intermediate 35→50 / 6:00-clock / 5:45-event attempt (later corrected by Igor back to 7:30 with 40→60 at 6:00) measured 63.7% in 100 seeds; both are far above the 45–50% target. Most new wins happen after 7:30 during survival (boss at ~9–10.5 min), helped by the survival multiplier freeze; the 1000-enemy horde also lifts final levels to ~46–54 (avg) versus ~42–47 before.

## Latest harder-difficulty pass (2026-12-30) — 100 runs per hero (600 runs each)

Rules: 2000-enemy lootless horde at 6:00 (+1 level chest) arriving all at once as a tight faster closed circle around the hero (`shape: circle`, `clumpGap` 4, `hordeSpeed` 1.5, `hordeHp` 2, common pace), weapon card weights (`powerUpWeight` 0.085, `pityWeaponAfter` 6, average ~21 weapon levels at the boss), boss moment 40→60 maxing at 6:00, 2nd evolution at 35, no band miniboss rule, survival multiplier freeze/block horde, passive caps in `content/monsters.json`, blizzard not freezing bosses/captains, and the autopilot not leaping away while charging an objective. Scenarios `baseline-100-desafio` and `baseline-100-hardcore`, seedStart 1, map 1, autopilot 1, separate streams.

| Hero | Desafio | Hardcore | Target gap (Desafio 45% / Hardcore 25%) |
|---|---:|---:|---|
| Brasito | 51.0% | 16.0% | HC low (-9) |
| Voltik | 46.0% | 26.0% | on/near target |
| Nevi | 45.0% | 19.0% | HC low (-6) |
| Glub | 42.0% | 21.0% | near target |
| Zunzo | 45.0% | 19.0% | HC low (-6) |
| Marombyte | 33.0% | 26.0% | Desafio low (-12) |
| **Overall** | **262/600 = 43.7%** | **127/600 = 21.2%** | near 45% / near 25% |

Previous pass (with hordeHp 0.25, before the tougher circle): overall 273/600 = 45.5% Desafio and 136/600 = 22.7% Hardcore. Results in `/tmp/opencode/hp2-{desafio,hardcore}.csv` (local, ignored by git).

## Previous snapshot — 1000 runs per hero (6000 runs, rules before 2026-12-30)

Scenario `tools/Balance/scenarios/baseline-1000.json` (seedStart 1, seedCount 1000). Ran in two halves of 3000 runs (same seeds/conditions); all 6000 rows merged in `artifacts/balance/baseline-1000.csv` (ignored by git). Overall **780/6000 = 13.0%**. With 1000 runs per hero the margin is about ±0.7–1.5 percentage points around these rates.

| Hero | Wins | Win rate | Avg time | Lv 4:00 | Lv 6:00 | Lv 7:30 | Evo 1 | Evo 2 | Avg damage | Avg taken | Avg lifesteal |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Brasito | 142/1000 | **14.2%** | 490 s | 27.3 | 35.3 | 40.5 | 210 s | 420 s | 549,790 | 474 | 23 |
| Voltik | 90/1000 | **9.0%** | 489 s | 26.6 | 34.9 | 40.5 | 217 s | 421 s | 533,879 | 395 | 33 |
| Nevi | 117/1000 | **11.7%** | 562 s | 27.0 | 35.3 | 40.7 | 216 s | 426 s | 1,287,949 | 1,499 | 629 |
| Glub | 158/1000 | **15.8%** | 497 s | 30.0 | 38.6 | 42.4 | 181 s | 383 s | 592,085 | 517 | 48 |
| Zunzo | 134/1000 | **13.4%** | 485 s | 26.6 | 35.1 | 40.5 | 221 s | 421 s | 544,483 | 386 | 37 |
| Marombyte | 139/1000 | **13.9%** | 533 s | 28.7 | 36.9 | 41.0 | 195 s | 412 s | 887,185 | 481 | 72 |

Notes: Marombyte was not modified in the last pass (its 12–16% variation across 100-seed runs is noise). Voltik (9.0%) and Nevi (11.7%) are clearly below the 15% milestone. The lab autopilot loses most runs during the boss fight; around 86–100% of runs reach the boss.

## Previous snapshots (100 runs per hero)

| Stage | Brasito | Voltik | Nevi | Glub | Zunzo | Marombyte | Total |
|---|---:|---:|---:|---:|---:|---:|---:|
| Pre-buff (before hero passives/weapon buffs and new weapon card system; after chest pick-one + min rarity) | 3% | 2% | 6% | 3% | 3% | 14% | 5.2% |
| Hero passives/base buffs only (old weapon upgrade system) | 16% | 10% | 17% | 4% | 13% | 16% | 12.7% |
| Both changes, first calibrated pass (final 100-seed run) | 14% | 13% | 14% | 14% | 18% | 12% | 14.2% |
| Final 1000-seed snapshot | 14.2% | 9.0% | 11.7% | 15.8% | 13.4% | 13.9% | 13.0% |

Tuning iterations (100 seeds each) between the hero-buff stage and the final pass, all with the new 4-attribute weapon cards:

| Stage | Brasito | Voltik | Nevi | Glub | Zunzo | Marombyte | Total |
|---|---:|---:|---:|---:|---:|---:|---:|
| After both changes, first pass | 7% | 12% | 18% | 2% | 7% | 14% | 10.0% |
| Tuning pass 2 | 11% | 10% | 20% | 33% | 26% | 15% | 19.2% |
| Tuning pass 3 | 20% | 8% | 18% | 10% | 20% | 13% | 14.8% |
| Tuning pass 4 (final values) | 14% | 13% | 14% | 14% | 18% | 12% | 14.2% |

Historical artifacts from those 100-seed runs (ignored by git): `artifacts/balance/baseline-100.csv`, `baseline-100-heroes.csv`, `baseline-100-post.csv` … `baseline-100-post4.csv`, and `baseline-1000.csv`/`.html`.

## Reproduce

```bash
make balance SCENARIO=baseline            # 6 heroes x 20 seeds, ~20 s
make balance SCENARIO=baseline-100        # 6 heroes x 100 seeds, ~1 min
make balance SCENARIO=baseline-1000       # 6 heroes x 1000 seeds, ~9 min on 16 threads
make balance-report SCENARIO=baseline-1000
```

For a faster 1000-run check split heroes into two temporary scenario files and merge the CSVs (conditions are identical and independent per run).

## What changed in the hero pass (final values)

See `docs/BALANCE.md` for the rule descriptions and `content/monsters.json` / `content/powers.json` for the source of truth. Final: Brasito fire_arc 27 dmg + crit +1.7%/lvl; Voltik chain 27 dmg + shock +2.6%/lvl; Nevi ice_orbit 13.5 dmg + freeze +0.7%/lvl; Glub boomerang 25 dmg + doubleAttack +1.6%/lvl; Zunzo drone 14 dmg + killCooldown +0.002 s/lvl; Marombyte unchanged (axe 11 dmg, armor +0.004/lvl).


## 2026-12-31 — post Megabonk-style refactor snapshot (branch `megabonk-refactor`)

Conditions: current refactor content, lab `tools/Balance`, 4 weapon + 4 improvement slots (`extraPowerSlots=2`,
`extraProtocolSlots=2`), automatic builds, 25 seeds per hero/build, Normal map 1. No first-minute calibration applied yet.

- Standstill 60 s, 100 seeds per hero (survivors/100): Brasito 80, Voltik 52, Nevi 97, Glub 36, Zunzo 10, Marombyte 58.
- Normal win rate (wins/25 per hero): damage 88.7% overall (Brasito 96, Voltik 80, Nevi 96, Glub 80, Zunzo 84,
  Marombyte 96); tank 84.7% (100, 92, 64, 96, 100, 56); agility 74.7% (80, 68, 64, 80, 64, 92).
- Desafio (25 seeds/hero/build, 4 slots): damage 50.7% overall (Brasito 48, Voltik 24, Nevi 56, Glub 48, Zunzo 52, Marombyte 76);
  tank 55.3% (72, 64, 24, 72, 64, 36); agility 33.3% (28, 20, 20, 28, 24, 80).
- Hardcore (25 seeds/hero/build, 4 slots): damage 20.7% overall (Brasito 20, Voltik 12, Nevi 12, Glub 24, Zunzo 16, Marombyte 40);
  tank 39.3% (56, 44, 20, 32, 60, 24); agility 14.7% (4, 4, 0, 16, 16, 48).
- Marombyte tank 4 slots + `playOn` 1500 s (5 seeds after fix): 0/5 survived to 1500 s (3 losses before boss at ~700-722 s,
  1 win at 1143 s then death, 1 win at 1450 s then death); the old loop reached 1500 s in 4-5/5.

## 2027-01-02 — early-game nerf with bat exception and recovery buffs (1st map, 25 seeds/hero/build)

Rules: bat (`swarm`) may be killed in one hit; all other level-1 base hits leave at least 1 HP on the small chaser (10.56 HP); base weapon damage ×0.28; cooldowns ×1.5 (Ice Orbit 0.8 s); `orbitSpeed` 1.6 rad/s; `upgradeMin` 0.26; Potency 0.11; Clock 0.10; Coffee 0.3; Battery 0.12; map 1; 4 weapon + 4 improvement slots; automatic builds; balanced autopilot; separate streams.

First early-game pass for comparison: damage ×0.22 (no bat exception), cooldowns ×1.5, `orbitSpeed` 2.133, no recovery buffs: Normal 26.7%, Desafio 3.8%, Hardcore 0.7%. Before any early-game nerf: Normal 93.3%, Desafio 63.6%, Hardcore 38.4%.

### Standstill 60 s — 200 seeds per hero, Normal (survivors after 60 s)

| Hero | Survivors/200 | Avg time |
|---|---:|---:|
| Brasito | 0 | 15.4 s |
| Voltik | 0 | 16.0 s |
| Nevi | 0 | 18.1 s |
| Glub | 0 | 17.0 s |
| Zunzo | 0 | 15.6 s |
| Marombyte | 0 | 16.9 s |
| **Total** | **0/1200** | — |

### Win rate on the first map by hero and build

**Fácil (Normal)**

| Hero | damage | tank | agility | Total |
|---|---:|---:|---:|---:|
| Brasito | 15/25 (60%) | 12/25 (48%) | 12/25 (48%) | 39/75 (52.0%) |
| Voltik | 19/25 (76%) | 16/25 (64%) | 16/25 (64%) | 51/75 (68.0%) |
| Nevi | 21/25 (84%) | 13/25 (52%) | 10/25 (40%) | 44/75 (58.7%) |
| Glub | 20/25 (80%) | 13/25 (52%) | 15/25 (60%) | 48/75 (64.0%) |
| Zunzo | 8/25 (32%) | 7/25 (28%) | 8/25 (32%) | 23/75 (30.7%) |
| Marombyte | 10/25 (40%) | 4/25 (16%) | 11/25 (44%) | 25/75 (33.3%) |
| **Total** | **93/150 (62.0%)** | **65/150 (43.3%)** | **72/150 (48.0%)** | **230/450 (51.1%)** |

**Desafio**

| Hero | damage | tank | agility | Total |
|---|---:|---:|---:|---:|
| Brasito | 6/25 (24%) | 0/25 (0%) | 1/25 (4%) | 7/75 (9.3%) |
| Voltik | 8/25 (32%) | 2/25 (8%) | 7/25 (28%) | 17/75 (22.7%) |
| Nevi | 4/25 (16%) | 2/25 (8%) | 4/25 (16%) | 10/75 (13.3%) |
| Glub | 8/25 (32%) | 2/25 (8%) | 3/25 (12%) | 13/75 (17.3%) |
| Zunzo | 2/25 (8%) | 2/25 (8%) | 2/25 (8%) | 6/75 (8.0%) |
| Marombyte | 2/25 (8%) | 0/25 (0%) | 0/25 (0%) | 2/75 (2.7%) |
| **Total** | **30/150 (20.0%)** | **8/150 (5.3%)** | **17/150 (11.3%)** | **55/450 (12.2%)** |

**Hardcore**

| Hero | damage | tank | agility | Total |
|---|---:|---:|---:|---:|
| Brasito | 1/25 (4%) | 1/25 (4%) | 0/25 (0%) | 2/75 (2.7%) |
| Voltik | 3/25 (12%) | 3/25 (12%) | 3/25 (12%) | 9/75 (12.0%) |
| Nevi | 1/25 (4%) | 0/25 (0%) | 2/25 (8%) | 3/75 (4.0%) |
| Glub | 3/25 (12%) | 0/25 (0%) | 2/25 (8%) | 5/75 (6.7%) |
| Zunzo | 1/25 (4%) | 0/25 (0%) | 1/25 (4%) | 2/75 (2.7%) |
| Marombyte | 0/25 (0%) | 0/25 (0%) | 3/25 (12%) | 3/75 (4.0%) |
| **Total** | **9/150 (6.0%)** | **4/150 (2.7%)** | **11/150 (7.3%)** | **24/450 (5.3%)** |
