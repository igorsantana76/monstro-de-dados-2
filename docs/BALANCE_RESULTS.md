# Balance results

Numbers measured with the lab on map 1 (Cabos / Campos da Aurora), Normal, balanced autopilot, no forced build (scripted policy picks cards and best chest option), separate RNG streams. Win = boss defeated with objective met; run stops at `Victorious`.

## Current snapshot — 1000 runs per hero (6000 runs)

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
