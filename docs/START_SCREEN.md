# The first screen depends on the monsters and the maps

Asked for by Igor (2026-12-23): whoever adds, changes or removes a monster or a map must also update the first screen.
Follow the list for your case, in the same commit.

## What comes from where

| On the first screen | Comes from | Depends on |
|---|---|---|
| Who stands there | `NextStar` in the save | the monsters take turns, in the order of `monsters.json`: another each time the screen opens, locked ones too |
| Power behind, light on the body, metal of the name, buttons | `content/starts.json`, one entry per monster | the monster |
| Pose | the clip `stance` of the model (`tools/ModelGen`) | the monster |
| World that shows through the power (`world` in `starts.json`) | `content/themes.json` and `Landscape.cs` | the newest map open |
| Music | `music_menu` on the first map, then `music_<map id>` in `content/sounds.json` | the newest map open |

The other menus still take their colours from the newest map open (`content/themes.json`).

The pictures of the first opening (`assets/loading`, `tall_N` and `wide_N`, decision 73) show monsters and maps too. When one of those changes, take them again with
`--bare`, which leaves out words and buttons: `--size 1280x720 --open Title --frames 50 --bare --screenshot a.png` (720x1280 for `tall`), then reduce them to 128 colours. They must be ready pictures, not scenes drawn on the spot.
Now: 1 Brasito, 2 Nevi, 3 the boss of map 2, 4 Marombyte, 5 the boss of map 3. Their words are `loading1` to `loading5` in `strings.json`.

The Switch icon and loading splash (`assets/switch/icon.jpg` and `assets/switch/splash.png`) are taken from the first screen too; replace them when the screen changes.

## A monster

**New**
1. Add it at the **end** of `content/monsters.json`: saves keep the monster last played, and the next one to show, by their place in the list.
2. Add its entry to `content/starts.json`, with the same `id`. `power` is one of `fire`, `water`, `earth`, `air`, `worlds`, `portal` or `none` (only the world of the map).
3. Give its model the clip `stance` in `tools/ModelGen`. A body that is not like the others needs its own (Zunzo uses `idle`, Marombyte `mb_flex`).
4. Add its colour to `Auras` in `WorldView.cs`, used in the run and in the choice of monster.
5. Look at the screen, as below. Horns, wings and weapons must not hide behind the name or the buttons.

**Changed**: a new body, size, colours or element may ask for another `power`, other colours in `starts.json` or another `stance`. Look at it again.

**Removed**: take its entry out of `starts.json` too. Those after it change places, so old saves would show another monster: convert `LastMonster` when reading the save.

**A new power**: its name goes at the end of `StartDef.Powers` (`Tuning.cs`) and its drawing in `SpotlightFragment` (`Shaders.cs`), which counts in that order.

## A map

**New**
1. Its light and colours in `content/themes.json`, with the same `id`, and its place in `Landscape.cs` and `tools/ModelGen/Worlds.cs`: the menu shows its horizon as soon as the map opens.
2. Its tune, `music_<id>`, in `content/sounds.json` and `tools/SoundGen/Songs.cs`.
3. Look at the first screen with it as the newest map open, for a dark and for a light monster.

**Changed**: look at the first screen and at the other menus again.

**Removed or in another order**: take it out of the same files. The newest map open is the last open one in the order of `content/maps.json`.

## What warns you

- The game does not start without an entry in `starts.json` for a monster, or in `themes.json` for a map, and says which one is missing.
- `StartScreenTests` (Game.Core.Tests) fails when an entry is left over from something removed.
- `TheFirstScreenShowsEveryMonsterInEveryWorld` (Game.Screen.Tests) opens the screen with each monster over each map, both ways up, and fails without a `stance`.

## How to look

```bash
cd "$(mktemp -d)"   # so that your own save is left alone
echo '{"version":1,"nextStar":2,"cleared":["cabos:1","cabos:2"]}' > save.json
<repo>/src/Game.Desktop/bin/Release/net10.0/Game.Desktop --size 1280x720 --open Title --frames 60 --screenshot wide.png
```

`nextStar` counts from 0 in the order of `monsters.json`; `cleared` opens the maps. Do it again with `--size 360x800`.
