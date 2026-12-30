---
name: balance-lab
description: Balance changes and win-rate checks for the game. Use when asked to balance, measure win rates, run the balance lab, tune numbers for heroes/weapons/items/enemies, or continue balance work. Points to docs/BALANCE.md and docs/BALANCE_RESULTS.md instead of loading everything into context.
---

# Balance lab (short guide)

Detailed rules, decisions and session state: `docs/BALANCE.md`.
Measurement tables: `docs/BALANCE_RESULTS.md`.
Lab options: `tools/Balance/README.md`.
V1.0.0 ideas (do not implement in 0.5.x): `docs/V1.0.0.md`.

## Workflow

1. Read `docs/BALANCE.md` first; read `docs/BALANCE_RESULTS.md` only if you need historical numbers.
2. Make one small, JSON-first change (`content/*.json`; every value needs a comment). Keep ids/file names unchanged
   (saves), even if player-facing names differ.
3. Run the lab before/after:
   - `make balance SCENARIO=baseline-100` (~1 min, 100 runs/hero) for iteration.
   - `make balance SCENARIO=baseline-1000` (~9 min; split by hero into temporary scenarios to fit timeouts).
   - `make balance-report SCENARIO=...` for the HTML report.
   - Results land in `artifacts/balance/` (ignored by git).
4. Continue only when changes are balanced across all heroes: target is 45–50% per hero long term; the current
   milestone is ~15% per hero with Marombyte untouched unless asked. Check outliers and the whole progression,
   not just the touched card.
5. Run `tools/test.sh rules` (488 tests). For gameplay/UI changes the full `tools/test.sh` needs a display/xvfb.
   Commit in small steps. Never push unless the user explicitly asks in that conversation.
6. Update `docs/BALANCE.md` / `docs/BALANCE_RESULTS.md` when rules or numbers change; keep them in English.

## Guardrails

- Lab is deterministic (fixed seeds, separate spawn/card/loot/combat streams). Same seed + scenario must give the
  same CSV; use it to verify changes.
- The autopilot/scripted policy is not a human: treat results as flags and compare with manual play.
- Do not roll back implemented decisions without asking: caps 15/15/15 (items per copy, no total cap); fixed
  80-level XP table and cap 80; evolutions at 25/35; internal level reset on travel with visible `TotalLevel`;
  run clock 7:30 (`runSeconds` 450), boss moment 40→60 reaching max at 6:00 and staying 60 to 7:30; events at
  1:30–6:30 including a 6:00 horde of 1000 random simple map enemies (`random: true`, no captains); minibosses
  use moment/6 each with **no band rule** (no group split/bonus; every non-poor miniboss drops the kind-2
  powers/improvements chest); difficulty adds equal luck; chests are 3 options pick-one (regular/horde bearer
  gives items/status, boss and miniboss give powers/improvements; always above Common); survival status
  multipliers frozen 2:00 without a boss (start 1.3× HP / 1.1× damage) or until all bosses fall / 3:00 max with
  a boss alive (base 1.0×/1.0×), then one level at freeze end and one every 60 s (spawn/elite/minibosses not
  frozen), and survival common enemies come in a tight block/queue from one fixed side (5 columns × 12 px);
  weapon cards have 4 attributes with rarity from composition; hero second passives and starter buffs in
  `content/monsters.json` / `content/powers.json`.
- Open tasks are listed at the end of `docs/BALANCE.md`; keep it current.
