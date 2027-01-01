# 3D modelling and textures

Every body, texture and animation comes from the code of `tools/ModelGen`, which writes `assets/models/models.json` and `models.png`. There are no Blender files nor imported models.
The style is that of decisions 37 (three worlds), 51 (cel shading) and 135 (distance) in `docs/DECISIONS.md`. The interface is in `docs/DESIGN_SYSTEM.md`. To add a hero, hat, look or pet step by step, see `docs/CONTENT_GUIDE.md`.

## 1. Style

- **Simple shapes and flat colour.** One tone in the light, one in the shade, with a hard cut between them, and an ink outline. The shader does that: do not paint shade or shine on the texture.
- **Silhouette first.** Each enemy is recognised by its outline alone, seen from behind and from above. If two are mistaken for each other in black, change the shape, not the colour.
- **Proportions of a character.** Hands and weapon larger than life. Heads of heroes stay small (asked for by Igor: less cute). A detail that is lost at arm's length on a phone is not worth its cost.
- **Each map has its material.** Campos da Aurora: light stone with moss, wood and leaves. Acrópole Neon: marble and neon light. Órbita Partida: metal, rust and cables.

## 2. Measures

- 1 unit of the world = 1 virtual pixel. The body faces +Z, the floor is y = 0 and y points up.
- Marombyte is only 5% taller than the other heroes, in every look (Igor's rule).
- The hitbox does not come from the model: it is in the content. If the visible size changed, check the file of the enemy.

## 3. How a body is put together

A `Rig` is a tree of bones (`Bone`), and each bone carries boxes (`Box`) or balls (`Ball`):

```csharp
var rig = new Rig(sheet, scale: 1, light: false, fine: false);
Part body = rig.Bone("body", "root", 0, 8, 0);
body.Box("skin:teal", 9, 8, 7, y: 3, round: 0.6f, taper: 0.85f)   // material, width, height, depth
    .Ball("glow:cyan", 2, 0, 5, 4);
rig.Clip("idle", "idle").Clip("walk", "walk");
```

- The **rounded box** is the only shape. `round` goes from 0 (crate) to 1 (ball), `taper` narrows the top and `seg` says how many divisions, if the automatic one will not do.
- `front`, `back` and `top` put a drawing on one face, such as the face.
- `light: true` for what shows up by the hundreds; `fine: true` only for heroes and bosses, which are seen up close.
- Use the bone names that already exist (`root`, `body`, `head`, `armL`, `armR`, `legL`, `legR`, `tail`, `wingL`, `wingR`): then the ready animations work without writing any.

### What is worn over a hero

- **Hats**: `<id>_<form>` has the bones of the hero and only the shapes of the hat, drawn over the hero with the same pose; `hat_<id>` is the hat alone, for its icon. What would come through it is left out of the hero by the name of its bone (`Rig.Hides`).
- **Colours**: `<id>_<form>`, the same body painted again with other ramps (`Colours`).
- **Whole looks**: `<id>`, one complete body for the 5 forms, scaled by the game so that the neck is as high as that of the form. Same bone names, all the actions of a hero.
- **Weapon effects**, only when they need a body: `fx_<id>` (what flies) or `<id>_<form>` and `<id>_look` (what is in the hand).
- **Pets**: `pet_<id>`, about a third of a hero, with `idle`, `walk`, `win` and their habits.

## 4. What it may cost

Triangles per body, measured on the models of 2026-12-31. A new body stays within the range of its group.

| Group | Triangles | Shapes |
|---|---|---|
| Heroes | 6k to 18.5k | 24 to 78 |
| Bosses | 6k to 18.5k | 31 to 71 |
| Minibosses | 1.7k to 3.3k | 21 to 34 |
| Common enemies | 170 to 4k | 11 to 45 |
| People | 1k to 1.4k | 15 to 22 |
| Towers | 600 to 900 | 21 to 26 |
| Walls and decoration | 24 to 600 | 2 to 14 |
| Tufts | 24 to 100 | 2 to 8 |
| Floor | 2 | 1 |

- A box costs 12 × `seg`² triangles. Dividing less is the first saving.
- Each bone is one draw call per group of equal bodies. Join in the same bone what never moves apart.
- An enemy that comes in crowds uses `light` and few bones.

## 5. Textures

- A single sheet, of 1024x1024, for the whole game. Materials repeat in squares of 48x48; `Smooth` doubles the sheet and rounds the steps.
- A material has two names, **pattern:ramp**, such as `stone:granite`. It is painted the first time somebody asks for it.

| Use | Patterns |
|---|---|
| Creatures | `skin`, `fur`, `scale`, `goo` |
| Cloth and rope | `cloth`, `stripe`, `rope` |
| Metal and machine | `plate`, `vent`, `cable` |
| Stone | `stone`, `rock`, `marble`, `flute` |
| Plant | `leaf`, `grass` |
| Light | `glow`, `crystal`, `lava` |

- Ramps have 5 tones, from dark to light, and the **hue changes** with them: the shade is never the same colour darker. They are in `Ramps.All` (`Paint.cs`); prefer a ready one.
- Flat colour with a few large marks. No fine noise, no gradients, no photos.
- `glow` is lit from inside (half the alpha is the sign for the shader). Keep it for eyes, cores and shots.
- Enemy shots, player shots and items on the floor have separate colour families. Do not mix them.
- The same body in other colours uses `Ramps.Dye`, without modelling again.

## 6. Animations

- A `Clip` moves bones by name, so it serves every body that has them. Ready ones are in `Clips.cs`; the actions of a hero are `idle`, `walk`, `attack`, `roll`, `ult`, `win` and `lose`.
- `Swing` swings, `Bob` goes up and down, `Breathe` breathes; `Turn`, `Move` and `Size` are keyframes from 0 to 1 of the time of the clip.
- Poses change every 66 ms (`animationStep`, asked for by Igor). Place, turn and camera are continuous. Do not correct that in the clip.
- A hit: short wind-up backwards, fast action, slower return.

## 7. Step by step of a new body

1. Write the function in `Creatures.cs`, `Captains.cs`, `Worlds.cs`, `Looks.cs` (hats and whole looks), `Companions.cs` (pets) or a file of its own, and put the name in `Program.cs`.
2. `dotnet run --project tools/ModelGen`, then `dotnet run --project tools/IconGen` for the portrait.
3. Look at the body: `dotnet run --project src/Game.Desktop -- --show e_new,e_tank --action walk --yaw 0.5`.
4. Look at it in a run, from behind and from above (`--chase 90` and `--above`), and in a crowd.
5. Check each level of distance: walls, trees and stones get the simple version and the far picture by themselves.
6. A hero or a map: also follow `docs/START_SCREEN.md`.
7. `tools/test.sh`, and pictures for Igor before publishing.

## 8. What can still grow

Ideas, none approved: fingers and hands that hold the weapon, facial expressions per action, materials with wear of their own on each map, and simple versions of the enemies for far away.
