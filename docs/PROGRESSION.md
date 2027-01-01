# Progression: the comics of the heroes

How a player opens the game, hero by hero, and what the branch `megabonk-refactor` changed. Decision 162, approved by Igor on 2027-01-01.
To add a hero, a weapon or a look, see `docs/CONTENT_GUIDE.md`. Numbers here are those of the day; the files are the truth.

## 1. The model in one minute

- There are **6 comics, one per hero**, each with **6 panels** opened in order (`content/comics.json`).
- Panel 1, the cover, is the **hero and its own weapon**. Panel 6 always has the **whole look and the pet**.
- Weapons, improvements and items are all inside the comics too. What a comic opens serves **every** hero.
- The XP of a run goes to **one active comic**. Switching is free at any time: each comic keeps its bar (`Profile.ComicXp`).
- What is left over goes to the next panel. When a comic is complete the game asks which one is next; XP without a comic waits in `Profile.SpareXp`.
- **Ouro is another money**: it only buys things in the shop. XP never buys, Ouro never opens a panel.
- Nothing that was opened is ever shut, even if a later version moves the reward (`Profile.Opened`).

### The first time

1. The game asks for the first hero. Its cover opens at once and its comic becomes the active one.
2. The player starts with that hero, its weapon and a small kit that is in no comic: homing weapon, 2 improvements and 3 items (`starterWeapons`, `starterUpgrades`, `starterItems` in `content/account.json`).

### What costs what (`content/account.json`)

| | Value |
|---|---|
| First panel the account opens with XP | 100 XP |
| Every other panel, covers included | 350 XP |
| The 35 panels left after the first cover | 12,000 XP |
| A minute played | 10 XP |
| 100 kills | 1 XP |
| Each level reached in the run, from 2 on | 1 XP |
| Each map beaten | 100 XP |
| First miniboss ever defeated | +80 XP, once |
| First win ever | +100 XP, once |
| Multiplier of the difficulty (`xp` in `difficulties.json`) | 1 / 1.3 / 1.6 |

The goal set by Igor: a first successful run opens about 2 panels, and one that passes the first miniboss and then loses opens about 1. Missions pay only Ouro.

Measured with the autopilot on 2027-01-01, 30 first runs with only the starting kit: a win gives 521 XP and 2.0 panels, a defeat after the first miniboss 388 XP and 1.0 panel. Measure again after changing `account.json` or the starting kit: `dotnet run -c Release --project tools/Balance -- run tools/Balance/scenarios/first-run.json`.

### Places for weapons and improvements

| Place | Opened by |
|---|---|
| 1st and 2nd | open from the start |
| 3rd weapon | 3 panels in all the comics together (`slotPowerPanels`) |
| 3rd improvement | 6 panels in all (`slotProtocolPanels`) |
| 4th of each | the shop, with Ouro, after the 3rd |

Co-op always has 4 and 4. Each person plays with what they have opened.

## 2. The comic of each hero

| Panel | Brasito | Voltik | Nevi |
|---|---|---|---|
| 1 | hero + Arco de Fogo | hero + Raio em Cadeia | hero + Orbes de Gelo |
| 2 | `firewall`, `precision`, `coffee`, 5 Ouro | `beam`, `clock`, `cable`, 5 Ouro | `rain`, `repair`, `cookie`, 5 Ouro |
| 3 | `persistence`, `junk`, colour Brasa azul | `latency`, `dual`, pink colour | `redundancy`, `frozen`, lilac colour |
| 4 | 25 Ouro, leather hat | 25 Ouro, headphones | 25 Ouro, wool hat |
| 5 | `trail`, `drain`, blue fire | `glitch_zone`, `resolution`, pink bolt | `anonymity`, 10 Ouro, lilac ice |
| 6 | `fatal`, look Cangaceiro, lizard | `loop`, look rocker, firefly | `restore`, look viking, penguin |

| Panel | Glub | Zunzo | Marombyte |
|---|---|---|---|
| 1 | hero + boomerang | hero + drone | hero + axe |
| 2 | `mines`, `signal`, `key`, 5 Ouro | `saw`, `broadband`, `capture`, 5 Ouro | `compress`, `crypto`, `turbo`, 5 Ouro |
| 3 | `monetize`, `lucky`, orange colour | `multitask`, `paste`, gold colour | `repulsion`, `retaliation`, red colour |
| 4 | 25 Ouro, straw hat | 25 Ouro, cap | 25 Ouro, bandana |
| 5 | `virus`, `dividends`, goldfish boomerang | `cache_hole`, 10 Ouro, paper plane drones | `random`, 10 Ouro, golden axe |
| 6 | `tigrinho`, look sumo, frog | `learning`, look flying ace, owl | `kernel`, look gladiator, bull |

The pattern to keep: **cover** (who you play), **new toys** (weapon + improvement + item), **first colour**, **hat and Ouro** (a light panel), **weapon effect**, **the big finale**. A panel without a colour, hat, effect, look or pet should have at least one weapon.

## 3. Looks and pets

- They **only change what is seen**. The simulation knows an `Outfit` only to carry it to the other players; nothing in `Systems` may read it.
- Five kinds (`content/cosmetics.json`): `color`, `hat`, `effect` (of the hero's own weapon), `look` (a whole other body) and `pet`.
- Colour, hat, effect and look belong to one hero. A pet goes with any hero; choosing it puts it on for all of them.
- A whole look replaces colour and hat. One body serves every form of evolution, scaled to its height, so evolving is still seen by size.
- In co-op everybody sees everybody's outfit and pet. Opções > Jogabilidade hides the person's own pet or those of the others (`HideMyPet`, `HideOtherPets`).

### How a pet behaves (`content/pets.json`, `src/Game.Engine/Pets.cs`)

Asked for by Igor: it is not glued to the hero, it lives its own life around it.

- It wanders to random spots within `radius` of the hero, never nearer than `near`, going around walls unless it flies.
- At each stop it rests, or does one of its habits: naps or searches the floor. Chances are per pet (`nap`, `sniff`, `dash`).
- Farther than `leash` it drops what it was doing and runs back, always a little faster than the hero. Farther than `lost` it appears again beside the hero.
- It celebrates a level, a chest or a win, and is sad at a defeat.
- It never collides, attacks, collects or blocks. With `crowd` enemies around it turns see-through (`crowdOpacity`).
- It uses its own random numbers in the drawing code, never those of the run, so replays and co-op checksums do not change.

## 4. Where it is in the code

| What | Where |
|---|---|
| Rewards, place of each one, cost of a panel, `Outfit` | `src/Game.Core/Comics.cs` |
| XP of a run, opening panels, moving old saves, what is worn | `src/Game.Core/Profile.cs` (`RunXp`, `Finish`, `Pour`, `KeepOpened`, `Follow`, `Wear`) |
| What a run may offer | `LockedIds` of each player, from `Profile.Has`; `Offers.cs` |
| First hero, shelf, one comic, end of a run, next comic | `src/Game.Engine/ComicScreens.cs` |
| Collection: everything, putting looks and pets on | `src/Game.Engine/CollectionScreen.cs` |
| Dressing a body (colour, hat, effect, look) | `src/Game.Engine/Wardrobe.cs` |
| Pets | `src/Game.Engine/Pets.cs` |
| Bodies of hats, colours, effects and pets / of whole looks | `tools/ModelGen/Companions.cs` / `Looks.cs` |
| Rules in tests | `tests/Game.Core.Tests/AccountTests.cs`, `tests/Game.Screen.Tests/ComicTests.cs`, `IconTests.cs` |

Fields of the save: `Comic` (the active one), `Panels` (how many of each comic are open), `ComicXp` (bar of each), `SpareXp`, `Opened` (everything ever opened), `Worn` (outfit of each hero), `FirstMiniboss`, `FirstWin`, `AccountVersion` (3 = comics).

### Old saves

- From before any lock (`LegacyUnlocked`): the whole game stays open; looks and pets are still to be won.
- From the account levels of decisions 156 to 161: everything those levels had opened stays open.
- In both, each hero already open has its cover, and the XP is turned into free XP, at most `oldSaveXpMax` (10 panels).

## 5. What is new in this branch

`megabonk-refactor` starts from v0.7.5. Specs: `docs/MEGABONK_REFACTOR.md`; each choice: `docs/DECISIONS.md` from 153 on.

| Theme | What changed | Decisions |
|---|---|---|
| Luck and rarity | Table of chances by Luck, rarity drawn after the card, no pity, no floor for chests | 153 |
| Items | Varied effects (chance, trigger, condition), stacking linear, hyperbolic or unique, no cap of copies | 154 |
| Heroes | One innate passive each; Marombyte's ult rebalanced | 155 |
| Places | Start with 2 + 2, up to 4 + 4; co-op always 4 + 4 | 156 |
| Damage, health, armour, life steal | New formulas; life steal above 100% guarantees life per hit | 158, 159 |
| Pause, turning the phone, graphics | Four places always shown, button that turns the screen, distance follows the quality | 160 |
| XP apart from Ouro | XP opens, Ouro buys | 161 |
| **Comics, collection, looks and pets** | This document; replaces the levels of 156, 160 and 161 | 162 |
| Switch and large screens | In the hands the Switch is a phone, in the dock a PC; smaller interface and centred menus on PC, dock and large tablet | 164 |
| English | Every document, skill, config comment and code comment is in English; texts for the players stay in Portuguese | 163 |
