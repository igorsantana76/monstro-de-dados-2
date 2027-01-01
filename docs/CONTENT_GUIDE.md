# How to add content

One recipe for each kind of thing. Written for whoever (or whichever AI) maintains the game next; the model of progression is in `docs/PROGRESSION.md`.

**Always true**

- An `id` is written in saves, comics, model names and icons. Choose it once, never change or reuse it.
- Names and descriptions for the players are in **Portuguese**; ids, comments and documents are in **English**.
- Each value in `content/*.json` has a comment at the end of its own line (`SettingsTests` enforces it).
- A new reward goes in a **new panel at the end** of a comic, never in the middle: a save knows a comic by how many panels are open. Moving a reward never shuts it for who had it, but would give or hide others.
- The game refuses to start, and says why, when a file names something that does not exist (`Content.Check`).
- After changing a model: `dotnet run --project tools/ModelGen`, then `dotnet run --project tools/IconGen`. Commit what they write in `assets/`.
- Finish with `tools/test.sh`, pictures upright and sideways, and one entry in `docs/DECISIONS.md` if something was decided.

## Where each thing lives

| Thing | Data | Body | Icon |
|---|---|---|---|
| Hero | `monsters.json`, `starts.json`, `ults.json`, `builds.json` | `ModelGen/Creatures.cs` or its own file | `body_<id>_<form>`, by itself |
| Weapon | `powers.json` | only if its shot is a thing (`Item` in ModelGen) | `power_<id>`, by hand in `IconGen/Icons.cs` |
| Improvement | `protocols.json` | none | `protocol_<id>`, by hand |
| Item | `modules.json` | none | `module_<id>`, by hand |
| Colour | `cosmetics.json` | `Colours` in `Companions.cs` | `color_<id>`, by itself |
| Hat | `cosmetics.json` | `Hats` and `HatShapes` in `Companions.cs` | `hat_<id>`, by itself |
| Weapon effect | `cosmetics.json` | optional, `fx_<id>` or `<id>_<form>` | `effect_<id>`, by itself |
| Whole look | `cosmetics.json` | `Looks` in `Looks.cs` | `look_<id>`, by itself |
| Pet | `cosmetics.json`, `pets.json` | `Pets` in `Companions.cs` | `pet_<id>`, by itself |
| Where it is opened | `comics.json` | | |

## An improvement (the easiest one)

1. Copy an entry of `content/protocols.json`. Set `id`, `name`, `stat`, `value` (what the Common card adds) and `text` (`{0}` becomes the value).
2. `stat` has to be an attribute the simulation already has (`st_*` in `strings.json` are their names). A new attribute needs code: where it is read (`Simulation.RecomputeStats` and the system that uses it), its name `st_<stat>`, its score in `builds.json`.
3. Draw `protocol_<id>` in `tools/IconGen/Icons.cs`.
4. Put `"upgrade:<id>"` in a panel of `comics.json`.

## An item

1. Copy an entry of `content/modules.json`. `kind`, `trigger`, `effect`, `stack` and `condition` are explained at the top of the file.
   - `stat` + `value` with `stack: linear` is a plain bonus. `hyperbolic` is for chances (never reaches 100%). `unique` counts once.
   - The behaviour comes from the **attribute** and from `effect`. `trigger` only describes it: another trigger alone changes nothing.
2. `rarity` is fixed per item, from 0 to 3. The text carries the number: update it with the value.
3. Draw `module_<id>` and put `"item:<id>"` in a panel.

## A weapon

1. Copy an entry of `content/powers.json` with the nearest `behavior`. Everything is data as long as the behaviour exists: `arc`, `chain`, `orbit`, `homing`, `zone`, `beam`, `boomerang`, `saw`, `nova`, `trail`, `rain`, `vortex`, `mines`, `virus`, `drone`, `compress`, `cleave`.
2. `upgrades` and `upgradeRank` are the two attributes of its own that its cards improve.
3. Draw `power_<id>`. Check the damage against the others with the lab (`docs/BALANCE.md`).
4. Put `"weapon:<id>"` in a panel. The own weapon of a hero goes on its cover.

**A new behaviour** is code in three places: a `case` in `WeaponSystem.cs` (only `DetMath`, only the run's generator), its name in the list of behaviours of `Content.cs`, and its drawing in `WorldView.cs`. Add its sound in `RunSounds.cs`.

## A hero

1. `content/monsters.json`, **at the end of the list**: weapon, health, starting attributes, innate passive and 4 evolutions (2 for each step).
2. Its body in `tools/ModelGen` in 5 forms (`<form>` 0 to 4), with the clips `idle`, `walk`, `attack`, `roll`, `ult`, `win`, `lose` and `stance`. See `docs/MODELING_3D.md`.
   Same height as the others; only Marombyte is 5% taller. Add it to `Heroes` in `Companions.cs`.
3. `content/ults.json` (one ult), `content/starts.json` (the first screen), `Auras` in `WorldView.cs` (its colour) and its suggested build in `content/builds.json`. Follow `docs/START_SCREEN.md`.
4. Its comic in `content/comics.json`: 6 panels in the pattern of `docs/PROGRESSION.md`, section 2. The cover is `["hero:<id>", "weapon:<its weapon>"]`. A hero without a comic stops the game at start.
5. Its set of looks: one colour, one hat, one effect, one whole look, one pet (the recipes below).
6. Six heroes fill the shelf and the first choice. A seventh needs another look at `DrawBegin` and `DrawComics` upright (two columns), and at the faces at the top of a comic and of the collection.

## A colour

1. In `tools/ModelGen/Companions.cs`, add to `Colours`: the id, the number of the hero and which ramp takes the place of which (`["plum"] = "cobalt"`). Ramps are in `Paint.cs`. Every form is painted by itself.
2. In `content/cosmetics.json`: `type: "color"`, `hero`, name, text and `color` (`#rrggbb`, the colour that stands for it in panels).
3. Put `"color:<id>"` in a panel. Look at it in every form, from behind and from above, on the three maps.

## A hat

1. Draw it in `HatShapes` (one head of a middle size; `Wearing` sizes it for each form) and add the id to `Hats`.
   `Hats` holds **one hat per hero, in the order of the heroes**. For a second one, turn the list into pairs of id and hero first.
2. What would come through it (a crest, flames) goes in `rig.Hides` in `Wearing`, by the name of the bone. So the part that is hidden needs a bone of its own.
3. `cosmetics.json` with `type: "hat"`, then `"hat:<id>"` in a panel.
4. A whole look has its own head: no hat is drawn over it.

## A weapon effect

It changes how the hero's **own** weapon is drawn, never what it does. There are three ways, from the cheapest:

1. **Only another colour**: nothing to model. `color` in `cosmetics.json` is used wherever `WorldView.cs` asks `Dyed(sim, owner, "<weapon>", ...)`. Arc, chain and axe already ask.
2. **Another thing flying**: a model `fx_<id>` in `Companions.cs`, used where `WorldView.cs` asks `Armed(sim, owner, "<weapon>", usual)`. Boomerang, drone and ice orbs already ask. Keep the size of the original, so that what is seen is what hits.
3. **Another weapon in the hand**: models `<id>_<form>` and `<id>_look` with only the bones of the weapon (`Only(...)`), as the golden axe. The game draws them over the hero by itself.

Then `cosmetics.json` with `type: "effect"` and `"effect:<id>"` in a panel. Enemy shots have their own colours: an effect must not look like one.

## A whole look

1. A function in `tools/ModelGen/Looks.cs` that builds the body, its place in `Looks` and in the `switch` of `Look`, and a stance in `HeroClips`.
   It is an **archetype told by its outline** (outlaw, rocker, viking, sumo, ace, gladiator): large flat shapes, eyes made of shapes, a small head, nothing cute.
2. Keep the bone names of the heroes. The weapon goes in the bone `axe` or in the hand, so that the attack moves it.
3. One body serves the 5 forms: the game scales it so that the **neck** is as high as that of the form. Hats and horns may pass it; shoulders may not.
4. If the hero has an effect of the third way, make its `<effect id>_look` too.
5. `cosmetics.json` with `type: "look"` and `"look:<id>"` in the last panel.

## A pet

1. Its body in `Pet` (`Companions.cs`): about a third of a hero, few shapes, recognised by its outline. Add the id to `Pets` (same note as for hats: one per hero, in order).
   Clips: `idle` (`pet_rest`), `walk`, `win` (`pet_cheer`) and its habits (`pet_nap`, `pet_sniff`); see `PetClips`.
2. `content/cosmetics.json` with `type: "pet"` and the `hero` whose comic gives it.
3. `content/pets.json`, in `kinds`: speeds, chances of napping, searching and dashing, and whether it flies. This is where its character is: a frog hops slowly, a lizard dashes.
4. `"pet:<id>"` in the last panel. Look at it over time with `--film` (frames in a folder), standing, running away from it and in a crowd.
5. Never let it read or change the run.

## A new panel, or a second issue of a comic

- **More panels**: add lines at the end of `panels`. Whoever had the comic complete has the new ones to open, and `SpareXp` pours into them as soon as the comic is chosen again.
- The screens are made for 6 panels. Up to 6 more should be shown as "nº 2": add the pages in `DrawComic`, and change the test that asks for 6 panels (`AccountTests`).
- The **last panel of an issue** should be the best one.

## Balance of the progression

- Every price is in `content/account.json`. Time to open everything = (panels − 1) × `panelXp` / XP of an average run.
- A new panel costs every player `panelXp`, about one good run. Do not add panels with only Ouro or only one improvement.
- What is open from the start (`starter*`) has to keep a first run fair: at least 1 weapon besides the hero's, 2 improvements and 3 common items, or the cards repeat.
- In Ajustes (QA or debug) all of these files can be changed inside the game. To see the end of a run on the desktop: `--run 0 --ahead 330 --open Result`.

## Looking at it fast

```bash
# A save with everything open, in an empty folder
cd "$(mktemp -d)"; echo '{"version":2,"accountVersion":3,"comic":"","panels":{"brasito":6,"voltik":6,"nevi":6,"glub":6,"zunzo":6,"marombyte":6},"worn":{"brasito":"brasito_blue,brasito_leather,brasito_bluefire,,lizard"}}' > save.json
G=<repo>/src/Game.Desktop/bin/Debug/net10.0/Game.Desktop
$G --size 720x1560 --open Comic:voltik --frames 30 --screenshot comic.png      # also Comics, Begin, Collection:looks, Collection:pet, Result
$G --size 1688x780 --run 0 --ahead 60 --frames 60 --bare --screenshot run.png  # in a run, without the panel
$G --show look_id,pet_lizard --action walk --yaw 0.5 --screenshot models.png   # bodies side by side
```

`worn` is `colour,hat,effect,look,pet`, by id.
