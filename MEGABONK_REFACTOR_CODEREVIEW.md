# Code review: megabonk-refactor

Last reviewed commit: a2c250d
Current branch checked: megabonk-refactor
Review window: 2026-12-31 19:33 to 21:33 (America/Sao_Paulo)

What follows is the record of the review as it was at each round. Everything after `a2c250d` (account screens, pause, graphics, XP, comics) was built by the reviewer and is described in `docs/DECISIONS.md` (160 to 163) and `docs/PROGRESSION.md`.

## Round 4 (e3de62e to a2c250d) and assessment of UX/UI, 2027-01-01 (America/Sao_Paulo)

Tests at `a2c250d`: `rules` 593/593, `menus` 101/101, `graphics` 50/50, `run` 101/101, `rest` 171/171 (1016, no failures).

### The 12 commits

Files: `content/*.json`, `Game.Core` (damage, weapons, offers, life steal, killer on defeat), `Game.Engine`,
tests, `docs/` and the skill `make-web-up-tunnel`. Verdict: **OK with notes**.

- `43c77c7` closes R2-4.
- **R4-1, Important** (`.claude/skills/make-web-up-tunnel/scripts/share.sh`): the script ends any `ssh` to
  localhost.run, `cloudflared` and `ngrok` of the machine, even those of another project, and creates the link with a validity of 5256000
  minutes (10 years), against the 10-minute expiry of the skill `tunnel`. Access is still restricted to Tailscale.
- R4-2, Nit: the review of this round was by reading the diff and by tests. The balance numbers were not measured.

### UX/UI of the account levels and unlocks

Basis: desktop captures at 390x844 and 844x390 with a new account and a level 3 account, and reading the code. Not seen on a real phone.

| # | Severity | What the player finds |
|---|---|---|
| U1 | Important | The result screen shows the Ouro, but not the account level, the progress nor what was opened (`DrawResult` does not look at the account). The unlock goes by without notice. |
| U2 | Important | Missions still say "(libera Glub)", "(libera Zunzo)" and "(libera Marombyte)" (`missions.json:13,34,41`). They no longer do: `MonsterOpen` ignores missions. |
| U3 | Important | Shut weapons and improvements vanish from the screens. There is nowhere to see what exists, what is missing and at which level it comes. |
| U4 | Important | Only "Nv 1" shows up in the corner of the Shop and of the Missions. No Ouro to the next level, no next reward, and "Nv" is mistaken for the level of the run. |
| U5 | Important | When choosing a monster, shut and open ones are barely told apart: there is no padlock and every portrait that is not chosen is darkened. The required level only shows up on touch. In the local and online rooms the shut ones do not even show up. |
| U6 | Minor | In the Shop, "Slot de Poder: Libera o 3º espaço no nível 2" is on the card that sells the 4th. With the 3rd open, the card shows "0/1" and does not say how many places the person has. |
| U7 | Minor | An old account has everything open, but sees "Nv 1" and levels that mean nothing to it. |
| U8 | Minor | In the run, the pause shows 2/2 without saying that a 3rd and a 4th place exist. |

Pace: there are 26 rewards (level 27), 1,885 Ouro in all. A defeat pays up to 3 before the difficulty and a run
pays at most 20, that is, at least 95 runs at the cap. Worth deciding whether that is the wanted pace.

### Proposed order (nothing was built)

1. Result of the run: an Ouro bar to the next level and an "opened" card with icon and name.
2. Fix the texts of the missions.
3. An "Account" screen: level, bar, next reward and the whole way with padlocks. The shop and the header lead to it.
4. Padlock and required level on the monsters, and shut weapons and improvements shown with a padlock on the build screens.
5. Shop: show "Places: 2 of 4" and where each comes from.
6. Old account: show "everything open" in place of the level.

## Round 3 (ee80d4c), 2026-12-31 around 21:50 (America/Sao_Paulo), closing

### ee80d4c: Fixes findings of round 2

- Files: `docs/{DECISIONS,MEGABONK_REFACTOR}.md`, `Backup.cs`, `Profile.cs`, `Simulation.cs`, `State.cs`,
  `BuildScreens.cs`, `RefactorFixTests.cs`, `ScreenTests.cs`.
- Summary: moving old saves is the same in `Profile.Parse` and `Backup.Read`, a save started over does not become legacy,
  the conditional bonus is computed in `RecomputeStats`, the count of a build leaves out shut items.
- Findings of round 2: R2-1, R2-2, R2-3 and R2-6 fixed; R2-5 noted as a limit in the spec.
  - R2-4, Minor, partial: the solo editor was fixed, but the page of the local room (`BuildScreens.cs:136-139`) still
    counts shut weapons that the grid does not show.
  - Nit: the default save of the screen tests has no `accountVersion`, so most screens are tested as an old
    account (everything open). A screen test with a new account is worth adding.
- Tests at `ee80d4c`: `rules` 584/584, `menus` 101/101, `graphics` 50/50, `run` 101/101, `rest` 171/171 (1007, no failures).
- Verdict: **OK with notes**. No Blocker or Important of this review is open.

Not checked in this review: web and Switch builds, playing by hand, co-op against the real services
(`tools/net-check`, asked for by `CLAUDE.md` in connection changes). Balance calibration is still postponed and the
numbers on record are off the targets.

## Round 2 (4d2e1a9 and 6e5b19f), 2026-12-31 around 20:50 (America/Sao_Paulo)

Tests at `6e5b19f` (`tools/test.sh`): `rules` 582/582, `menus` 101/101, `graphics` 50/50, `rest` 171/171,
**`run` 95/101, 6 failures**. Verdict of the round: **Needs changes**.

State of the findings of round 1:

| # | Finding | State |
|---|---|---|
| 1 | Saves lose heroes | Fixed for a save read by `Profile.Parse`; see R2-2 and R2-3 |
| 2 | Bought place lost | Fixed (same caveat) |
| 3 | `Protocol` of co-op | Fixed (6) |
| 4 | Shut ones can be chosen | Fixed: now they are hidden; see R2-4 |
| 5 | Weapons in the local room | Fixed |
| 6 | Unused fields of items and passives | Partial: see R2-5 |
| 7 | Missing tests | Partly fixed (`RefactorFixTests`, `MarombyteTests`) |

### 4d2e1a9: Fixes findings of the code review

- Files: `modules.json`, `strings.json`, `docs/{BALANCE,DECISIONS}.md`, `Account.cs`, `Builds.cs`, `Content.cs`,
  `CoopSession.cs`, `Profile.cs`, `Simulation.cs`, `State.cs`, `DamageSystem.cs`, `BuildScreens.cs`, `LocalRoom.cs`,
  `Screens.cs`, tests.
- Findings:
  - **R2-1, Blocker**: `ThePauseShowsEachKindAndTheSlots` fails at the 6 sizes (`ScreenTests.cs:277`): it expects "1/2" and
    gets "1/3". The save of the test has no `accountVersion`, becomes `LegacyUnlocked` and gains the 3rd place. The publishing
    workflow runs this group, so it would not publish.
  - **R2-2, Important**: `Profile.Parse` marks as legacy a save that was just started over. `Usable()` calls
    `StartOver()` for an old version and sets `Version = CurrentVersion`; right after, `p.Version == CurrentVersion` is
    true and the emptied profile gets everything open. Keep the original version before `Usable()`. `StartOver()`
    should also clear `LegacyUnlocked`.
  - **R2-3, Important**: importing an old backup goes through `Backup.Read`, which deserialises and only calls `Usable()`,
    without the move. Without `accountVersion`, the field defaults to 1 and `LegacyUnlocked` stays false: heroes and
    places are lost. The move should live in one place used by both ways, with a test.
  - R2-4, Minor: a saved build with a shut weapon or improvement still takes a place in the count, but the item does not show in the
    grid to be taken out (`BuildScreens.cs`).
  - R2-6, Minor: `ConditionalBonus` goes through every item at each hit (`Simulation.cs`), and now there is no cap of
    copies. The total can be computed in `RecomputeStats`.

### 6e5b19f: The trigger of items matches the effect

- Files: `Content.cs`, `Simulation.cs`.
- Findings:
  - R2-5, Minor: `trigger` and the `effect` of the passives are now checked at load, but the behaviour still comes
    from the attribute. Changing the trigger in the JSON gives a load error instead of changing the game. Worth noting this as a limit in the
    spec, which asks for a generic dispatch.
- Verdict: **OK with notes**.

## Summary of round 1 (8 commits, b8eaaf6 to 0118973)

Tests at `0118973`, in a cloud clone (.NET 10.0.116, Linux): `rules` 577/577, `menus` 101/101,
`graphics` 50/50, `run` 101/101, `rest` 171/171. Total 1000, no failures. Web/Switch builds were not made.

Fix before the merge:

| # | Severity | Problem | Commit |
|---|---|---|---|
| 1 | Blocker | Existing saves lose the heroes already open | 35236ef |
| 2 | Important | Whoever bought a place in the old shop loses a place | 35236ef |
| 3 | Important | The co-op format changed without raising `Protocol` | 35236ef |
| 4 | Important | Shut weapons and improvements can still be chosen on the screens | 35236ef |
| 5 | Important | The local room with a low card no longer lets weapons be chosen | 0118973 |
| 6 | Important | `kind/trigger/effect/condition` of items and passives are not used by the code | fd035fc, cce0231 |
| 7 | Important | No tests for stacking of items, passives, the ult fix and moving saves | fd035fc, cce0231 |

Reviewed on 2026-12-31, around 19:50 (America/Sao_Paulo).

## b8eaaf6: Spec of the Megabonk-style refactor

- Files: `CLAUDE.md`, `docs/MEGABONK_REFACTOR.md`.
- Summary: spec and the rule of a worktree per task.
- Findings:
  - Nit: the spec names local paths (`/home/igor-dev/...`) that do not hold on other machines.
- Tests: not applicable.
- Verdict: **OK**.

## a58e3bd: luck by the table, no pity, Tigrinho, cap of items removed

- Files: `content/{balance,cards,drops,protocols}.json`, `Offers.cs`, `Builds.cs`, `Content.cs`, `Profile.cs`,
  `Simulation.cs`, `State.cs`, `Tuning.cs`, icons and rule tests.
- Summary: interpolated Luck table, rarity drawn after the card, equal weights, end of pity and of chest floors,
  `malware`/`algorithm` become `tigrinho`.
- Findings:
  - Minor: fractional quantity. `RecomputeStats` rounds (`Simulation.cs` ~466), it does not "add up until a whole one is
    complete" as the spec prefers. The card shows the gain and the rounded "before > after", which may not match
    the result. The spec asks for a test and there is none.
  - Minor: the +1 quantity of weapon cards (`Offers.Improve`) is not multiplied by the rarity. If intended,
    note it in the spec.
  - Minor: `docs/BALANCE.md` lines 72 and 100 still describe `rarityChances`, `moduleChances`, `powerUpWeight` and pity.
  - Minor: `docs/DECISIONS.md` was not updated in any commit of the branch (the spec, section 5, asks for it).
- Checked without problems: interpolation and limit at 1000%, draws only with `CardRng`, split 2/3 and 1/3 of the Rara band,
  moving saved builds.
- Tests: `LuckTests`, `LevelRuleTests` and `UpgradeRuleTests` updated.
- Verdict: **OK with notes**.

## fd035fc: items with varied effects

- Files: `content/modules.json`, `Content.cs`, `Simulation.cs`.
- Summary: new fields in the items and `ApplyItem` with linear, hyperbolic and unique stacking.
- Findings:
  - Important: `Kind`, `Trigger`, `Effect` and `Condition` are only checked at load (`Content.cs`), no system reads them.
    Changing `trigger` or `condition` in the JSON does not change the game. The spec (section 2, "Effect model") asks for a
    generic dispatch by these fields. In practice only `stat` and `stack` have an effect. The `docs` mark the conversion as done.
  - Minor: `ApplyItem` uses `GroupBy/OrderBy` inside `RecomputeStats`, which runs in the middle of the run (coin, level,
    revive). It allocates memory at each call.
- Tests: no new test for hyperbolic, unique or copies above 15.
- Verdict: **Needs changes**.

## cce0231: innate passives, Marombyte's ult and survival

- Files: `content/{monsters,survival,ults}.json`, `Content.cs`, `UltSystem.cs`.
- Summary: a `passive` object per hero; ult with a 60 s cooldown, 0.05 s per kill, 0.15 s of invulnerability; damage
  curve of the survival from 12 to 6.
- Findings:
  - Important: the passive is the same pair of attributes per level in another format. `Passive.Effect` and `Passive.Trigger` are
    not read, and `Passive.Name/Text` was not seen on any screen. The spec (section 3) asks for a real mechanic.
  - Minor: `damageCurve` affects every hero, not only the Marombyte/Tank case. The measurement of the fix has 5 seeds.
- Tests: no test for the invulnerability of the leap nor for the passives.
- Verdict: **Needs changes**.

## 35236ef: account progression, places 2 to 4, co-op with 4

- Files: `content/{account,balance,coop,shop,strings}.json`, `Account.cs`, `Profile.cs`, `CoopSession.cs`,
  `Screens.cs`, tests.
- Findings:
  - **Blocker**: existing saves lose heroes. In `main`, `unlockContent` is 1, so every hero was open.
    Here it becomes 0 (`content/balance.json:77`) and `MonsterOpen` (`Profile.cs:319`) ignores `Missions` and what was already played.
    A save with little Ouro kept goes back to only Brasito and Voltik. The spec (section 4) says to keep the
    content that was open.
  - Important: `Profile.cs:231` converts only the Ouro in hand. Ouro already spent in the shop does not count for the account level.
    The spec says "accumulated Ouro"; worth adding the price of the purchases kept in `Bought`.
  - Important: a bought place loses its worth. Before: 3 base + 1 bought = 4. Now: 2 base + 1 bought = 3 until the
    account level gives the 3rd (`Profile.cs:328`).
  - Important: `WriteGuest/ReadGuest` gained `LockedIds` (`CoopSession.cs:1327`), but `Protocol` is still 5
    (line 27). The host reads the guests before comparing the hash of the rules; an old guest causes a read error,
    which is swallowed, and does not get the "update the game" notice. Raise it to 6.
  - Important: nothing in `src/Game.Engine` looks at `WeaponUnlocked/UpgradeUnlocked`. The build screen lets a shut weapon
    or improvement be chosen, which is then never offered. The spec asks to show open and shut.
  - Minor: `unlockMonster` in `strings.json` and the field `unlock` of `monsters.json` are no longer used on the heroes screen.
  - Minor: `Account.LevelOfSlot` uses `MaxLevel + 1` and `UnlockLevel` uses `MaxLevel` when they find nothing (`Account.cs`).
- Tests: `AccountTests` covers cycle, level and locks. Moving an old save with heroes and bought places is missing.
- Verdict: **Needs changes**.

## 399bb5c: documentation and lab

- Files: `docs/BALANCE*.md`, `docs/MEGABONK_REFACTOR.md`, `tools/Balance/*`.
- Findings:
  - Minor: the numbers on record are far from the targets (standing still 60 s: 10 to 97 survivors in 100, target 0; Normal up to
    88.7%, ceiling 80%). Calibration is marked as postponed; do not release before it without Igor knowing.
  - Minor: the status says that items and passives were converted, which only holds for the data (see fd035fc and cce0231).
- Tests: the lab builds with the solution; the scenarios were not run in this review.
- Verdict: **OK with notes**.

## 04ba56a: screen tests for the new rules

- Files: `strings.json`, `Screens.cs`, `ControllerTests.cs`, `ScreenTests.cs`.
- Findings:
  - Minor: the local co-op test no longer changes the option from 3 to 4 weapons, since there is only 4. Consistent with the rule.
- Tests: the screen groups pass.
- Verdict: **OK**.

## 0118973: layout of the local card with 4 places

- Files: `LocalRoom.cs`.
- Findings:
  - Important: when the build is custom and the card does not hold three lines (`custom && !all`), the weapons line
    is no longer drawn (`LocalRoom.cs`, `return rows == 3 && Weapons(at)`). Before, the weapons took the place of the
    character. At those sizes there is no way to choose the weapons in the local room.
- Tests: they pass, but none covers choosing weapons on a low card.
- Verdict: **Needs changes**.
