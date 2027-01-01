# Project Survivor: Data Leak

The name players see since 2026-12-23. The repository, the address, the save keys and other internal ids keep the old one, `monstro-de-dados-2`: changing them would lose saves and break links.

The 3D version of the digital-monster survivors game: same rules and content as the first game, which lives in its own
repository and must never be changed from here.

C# on .NET 10, raylib-cs for window/GPU/input/audio, Arch for ECS, our own engine. Desktop for
development, mobile browser (WebAssembly) for release. Full plan: `docs/PLAN.md`, extended by the approved design in decision 7 of `docs/DECISIONS.md`. Decisions: `docs/DECISIONS.md`.

Documents, skills, config comments and code are in English, written by AI for AI (asked for by Igor, decision 163). Only what the players read (`name`, `text`, `strings.json`) and the replies to Igor are in Portuguese.

## Commands

```bash
dotnet workload install wasm-tools                 # once, needed only for the web build
dotnet run --project src/Game.Desktop              # play on desktop
tools/test.sh                                      # every test, in Release, in 5 groups at the same time, about 9 minutes
tools/test.sh rules                                # one group: rules (Game.Core.Tests), or menus, run, graphics, rest (every screen on 6 window sizes, both ways up)
dotnet run --project tools/ModelGen                # regenerate 3D models, textures and animations
dotnet run --project tools/IconGen                 # regenerate the icons, after ModelGen (portraits come from its bodies)
dotnet run --project tools/SpriteGen               # regenerate the panel sprites and the name of the game
dotnet run -c Release --project tools/SoundGen     # regenerate sounds and music, 2 minutes; name some to make only those (needs fluidsynth, ffmpeg, musescore-general-soundfont)
dotnet publish src/Game.Web -c Release             # web build, about a minute
npx http-server src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle   # serve it
make web                                           # web build + zip in artifacts/web
make web-qa                                        # web in QA mode (every map open, Debug and Ajustes) for test tunnels
make windows                                       # Windows x64 build + zip in artifacts/windows
make windows-qa                                    # QA Windows x64 (every map open) in artifacts/windows/qa
make linux                                         # Linux x64 build + zip in artifacts/linux
make linux-qa                                      # QA Linux x64 (every map open) in artifacts/linux/qa
make switch                                        # Switch .nro in artifacts/switch/monstro-de-dados-2.nro
make switch-qa                                     # Switch QA .nro (every map open, Debug and Ajustes) in artifacts/switch/monstro-de-dados-2-qa.nro
make all                                           # the four builds
make test                                          # every test
make preset-list                                   # catalogue of custom starts in presets/*.mk
make preset-web PRESET=padrao-7-15                 # web test build of the preset in artifacts/preview-web (use with the skill inicio-personalizado)
```

Screenshot from desktop: `dotnet run --project src/Game.Desktop -- --size 360x800 --frames 120 --screenshot out.png`
More options for checks: `--run 0 --map 1 --difficulty 2 --ahead 300` (a run played by the autopilot, 300 s in), `--open Shop` (a menu), `--at Npc` (next to a structure), `--event storm` (an event of the map), `--wave cabos_order --wave-at 12` (an event of `waves.json`, 12 s in), `--bosses 2` (the bosses and 2 minibosses), `--entrance 3` (the bosses on their way in, 3 s after the call), `--win 90` (the map beaten and what follows, 90 s in: survival, or the next map with `--difficulty 1`), `--die 2.5` (the scene of the defeat, 2.5 s in), `--film 20 --screenshot folder/` (every frame, for a preview),
`--deal boss --deal-at 1.2` (the draw before the cards, held 1.2 s in; also `level`, `tower`, `module` and `chest`),
`--show e_tank,boss_zero --action attack --yaw 0.5` (models side by side; `e_skeleton:Arms+Head:Vest+Boots:3` is a skeleton without arms and head, in a vest and boots of level 3).

## Publishing

Asked for by Igor: nothing goes straight to `main`. Two branches, two addresses (`.github/workflows/pages.yml`):

- `qa` is published at the qa address on each push. Every change goes here first.
- `main` is what everybody plays. It changes only after Igor says that qa is ok and can be released.

`qa` is a stack (asked for by Igor): any thread adds its work on top of what the others put there, Igor tests the whole, and everything in qa goes to `main` together.

To add a change to qa:

1. Work and test in a branch of your own, started from the newest `origin/qa`.
2. `git merge --no-ff` it into `qa`, one merge for each request, with a message that says in one line what Igor will see. Run `tools/test.sh` on the result: it holds the others' work too.
3. Push. If it is refused, someone else pushed first: fetch, merge theirs, test, push again. Never force. A push stops the run of the one before, which is fine: the newer one contains it.
   The run tests the 5 groups and builds at the same time, and publishes only if all of them pass. To try the run without publishing, start it on your own branch: `gh api -X POST repos/{owner}/{repo}/actions/workflows/pages.yml/dispatches -f ref=<branch>`.
4. Check that the run finished well and that the qa page shows a new version (`vX.Y.Z-qa-<5 of commit>`) at its bottom edge, then tell Igor what to try.

Versions are semantic, `vX.Y.Z-<5 of commit>` and `vX.Y.Z-qa-<5 of commit>` (asked for by Igor). `VERSION` holds `X.Y`; the publisher counts `Z` by itself. Raise `Y` there when qa gets something new to play
(a map, a character, a mode), and `X` only when Igor says so. Fixes and tuning change nothing by hand.

What is waiting in qa: `git log --first-parent --oneline origin/main..origin/qa`. To take one request out of the stack: `git revert -m 1 <its merge>` in `qa`; to bring it back later, revert that revert. Never use `[skip ci]` in a commit of qa: a release of it would not run.

To release everything, once Igor has approved: `git push origin <commit of the version they tested>:main` (`versions.txt` in the qa folder of `gh-pages` has "source version commit"; main shows the same number without `-qa`). It must be a fast-forward. If something was added to qa after
they tested, that part waits for the next release. The run finds the build of that source in qa and copies the same files to main, without testing or building again;
qa keeps its last 4 builds, and an older one is tested and built from the start.

To undo a release, `git revert` in `qa`, and release that. Never push `gh-pages` by hand.

The two pages share the browser's storage, so the qa page has its own keys (`main.js`). It starts from a copy of the real progress and never writes to it.
Only the qa page has every map and difficulty open and offers Debug and Ajustes (`Platform.AllMapsOpen`, `Platform.DevTools`); the same build in main follows the progress and ignores changes kept from Ajustes.

Always check web changes in a published Release build; Debug is neither trimmed nor AOT compiled.
The site is `index.html`, `main.js`, `clock.js`, `sound.js`, `net.js`, `relay.js`, `content/` and `framework/` from the AppBundle folder.

## Tuning

- Every gameplay number lives in `content/*.json`, never in code, with a comment on its own line saying what it does
  (a test enforces it).
- What happens each minute of a map (hordes, minibosses) is in `content/waves.json` (decision 73).
- The in-game Ajustes screen lists whatever the files contain; a new value needs no screen code.
- Ajustes is hidden in Opções > Outros (decision 54), with a search, named sets of changes and JSON in and out. Debug (the Teste button) and the FPS counter start off.
- Desktop writes to and watches `content/`; the web build fetches `content/` next to the page and keeps in-game changes in `localStorage`.

## Visual rules

Cel shading (decision 51): low-poly 3D bodies in flat colours, one lit tone and one shaded tone with a hard edge, and ink around them.

- 1 world unit = 1 virtual pixel. The simulation is flat: its (x, y) is the world's (x, z), and y points up.
- The scene is drawn at a low resolution (`content/quality.json`, `SceneScale`) of the window, upscaled with filtering and its edges softened on the way to the screen (`smooth`).
  The panel is laid out on top at 180 or more virtual pixels of width, or 320x200 or more when `_view.Wide` (a PC, a phone on its side). Every screen must work in both; its text is drawn by `GameFont` with the font chosen in Opções > Outros, one quad for each letter from the one texture of `GlyphSheet` (decision 112: outline and shading are painted into it, never drawn apart, as each call is slow on the web). Check a new screen with every font (`EveryFontFits`). Scale is computed in **physical** pixels.
- Textures are flat colour with a few bold marks, painted small (1.5 texels per unit) and rounded by `Sheet.Smooth`. No noise, no gradients: the light bands do the rest. Hue-shifted ramps of 5 tones per material.
- Menus are made of the pieces in `Design.cs`, taken from the pause: read `docs/DESIGN_SYSTEM.md` before making or changing a screen, an icon or a panel sprite, and `docs/MODELING_3D.md` before a body or a texture (asked for by Igor).
- Shade is another hue (`shade` in `content/themes.json`), never the same colour darker. Edges in shaders are cut with `edge` or `cut`, one soft pixel wide; no `fwidth`, which WebGL lacks here. Only opacity uses the 4x4 dither pattern. No system fonts.
- **Three separate rates.** Logic runs at 60 Hz. Drawing runs at the chosen frame rate (30, 40, 60, 120, the most the screen shows, or unlimited, with no hidden cap: decisions 63 and 84).
  Poses change every `animationStep` (66 ms, asked for by Igor): each one is sampled from smooth curves with clips blended, then held.
  Places, turns, camera and particles are interpolated at every drawn frame and never held.
- Scenery that only decorates (birds, petals, dust, rain, small animals) is drawn as `Surface.Air`, so it never covers the hero or an enemy (asked for by Igor, decision 66).
- Every enemy must be recognizable by its shape. Enemy shots, player shots and pickups use separate color families.
- Two cameras: behind the hero (the default, except on a phone held upright) and from above (`Chase.cs`, decisions 35, 39 and 53). Everything must look right from both, so check scenery and effects in each (`--chase 90` and `--above` on desktop). First person (`--eyes 0`) is an extra for fun (decision 138).
- Each map is a world of its own (decision 37): its light, sky and panel colours are in `content/themes.json`, its place in `Landscape.cs`. Keep the scenes light and clear, never dark.
- Everything to choose has a 24x24 icon in a 16-bit style (`Icons.cs`, decision 40): named by group and content id, such as `power_saw`. Draw it at 24 virtual
  pixels. New content without one shows a question mark, and a test names it.
- The first screen shows one monster, another each time it opens (asked for by Igor), close and in focus, under the name of the game (`StartScreen.cs`). Each monster has its power, light and metal in `content/starts.json`; blur and darkness are in `graphics.json` (`start*`).
- Cards that come by chance are preceded by a draw in the colour of the best rarity (`Reveal.cs`, decision 59). It never changes the run.
- In third person the far scenery uses simpler models and pictures, by the levels of `content/view.json` (`ModelPictures.cs`, `Landscape.DrawFar`, decision 135). A new wall gets both by itself; look at it with each level.
- Draw through `Stage` (one instanced batch per bone mesh). Separate raylib draw calls are slow on the web.
- Models are looked up by name at load, so a missing model fails at start, not in the middle of a run.

## Controls

- A joystick, or one thumb without a stick (`Hands.cs`, `Thumb.cs`, `OneHand.cs`, decision 56). What each device starts with is in `content/controls.json`; each way of holding
  the phone has its own choices in Opções > Jogabilidade. Check a change to the run with both (`--touch` on desktop plays as a phone).
- Keyboard, mouse and controllers (decision 83): what each input does is an `InputMap` in the save (`Act`, defaults in `InputMap.cs`), read by a `MapReader` for each person. Never ask raylib
  for a key in the middle of a screen. `InputReader.Device` is what was used last; what is on the screen, the mouse pointer and the vibration follow it (`Devices.cs`).
- Every button and place to touch goes through `Ui.Hit` or `Ui.Button`: that alone makes it reachable with a controller. A button that goes back uses a word of `Ui.BackWords`; pages use `<<` and `>>`.
  Ask for a text with `AskText`, never straight from the platform, or a controller cannot answer. `--pad xbox` (or playstation, nintendo, other) on desktop draws as if a controller were in use.
- Vibrations are in `content/vibration.json` (decision 89): most are tied to sounds in `RunSounds.Play`, those that go on are in `FeelRun` (`Devices.cs`). The beats of a tune (`content/beats_*.json`) come from `tools/SoundGen`: run it with `-- beats` after changing a bass drum. SDL3 is only in `Game.Desktop`, only for controllers (`Pads.cs`).

## Sound

- Modern and full, never 8-bit (asked for by Igor, decision 41): recorded instruments plus synthesizers, stereo, 44.1 kHz, Ogg Vorbis. Each map has its own tune.
- `tools/SoundGen` writes `assets/audio`; levels, pitch variation and minimum gaps are in `content/sounds.json` and `content/audio.json`.
- Touching the panel must feel good, in the manner of the Nintendo Switch (asked for by Igor): round, short, bouncy sounds in one scale, never clicks or noise. Every button answers;
  `AnswerTap` gives the common sound to one without its own. Use `back`, `select`, `on`/`off`, `start`, `buy` and `deny` where they fit.
- In the browser the sounds play through `sound.js` (`ISpeaker`, decision 68), never on the page's own thread: slow frames would break them. raylib plays them on desktop.
- `RunSounds.cs` turns what changed in the run into sounds. A new sound needs an entry in `sounds.json` and in `SoundDef.Used`.

## Architecture

```
src/
  Game.Core/       Pure C#: components, systems, procgen, balance. No raylib reference.
  Game.Engine/     Our engine: loop, 3D stage and shaders, models and animation, particles, input, audio, UI.
  Game.Desktop/    Desktop entry point.
  Game.Web/        WebAssembly entry point, HTML shell, touch handling.
tests/
  Game.Core.Tests/
  Game.Screen.Tests/   Plays the real game in a hidden window: layout, touch, rotation, graphics.
                       A slow new test gets a [Trait("Group", ...)] of the lightest group; without one it runs in rest
content/           JSON: monsters, enemies, weapons, upgrades, waves, strings
assets/            Generated models, textures, panel sprites and audio
tools/             ModelGen (models, textures, clips), IconGen (icons), SpriteGen (panel) and SoundGen (sounds, music)
docs/DECISIONS.md  One short entry per architectural decision
```

Rules:

- Fixed simulation step of 60 Hz with a cap on catch-up steps. Rendering is separate and interpolates.
- Components hold data only. Logic lives in systems. System order is declared in one file.
- `Game.Core` never calls raylib. It receives an input snapshot and exposes state to draw. This keeps it testable and portable.
- Systems communicate through event buffers (damage, death, pickup, level-up), not by calling each other.
- Never create or destroy entities while iterating a query. Use a command buffer.
- One seeded random generator, passed in explicitly. The same seed and inputs must reproduce the same run on the same build.
- Use a uniform spatial grid for collision and target search. No all-pairs loops.
- Avoid allocations in the per-frame path. Pool projectiles, particles and damage numbers.
- The floor is a chunked tile array, not entities.
- Adding, changing or removing a **monster or a map** also changes the first screen: follow `docs/START_SCREEN.md` in the same commit (asked for by Igor).
- Adding anything to play with (hero, weapon, improvement, item, colour, hat, weapon effect, whole look, pet, panel of a comic): follow `docs/CONTENT_GUIDE.md`. How the player opens it all: `docs/PROGRESSION.md` (decision 162). Looks and pets never touch the run.
- Adding an enemy, weapon or upgrade that reuses existing behaviors must require only JSON, a model in `tools/ModelGen` and an icon in `tools/IconGen`.

Co-op (up to 8 seats, decisions 24-26 and 113-120):

- Every device runs the whole simulation; only inputs and commands travel. Anything that changes the run must come from `InputSnapshot` or a `Command`,
  and must not depend on time, drawing, or which device/player is local (`sim.Local` is for the screen only; rules start each step with player 0 in use).
- Systems act on "the player in use" (`sim.Player`, switched by `sim.Use(i)`). A loop over players must leave it at `Local` for the screen.
- New state that affects the run belongs in `Checksum`. New rule files must be listed in `Settings.ExportRules`, so guests get the host's values.
- A room has 8 seats; a device may own several (local co-op uses `LocalTransport` and `Simulation.Screens` to tell which seats share a screen). One device's packets carry all its seats, and the host approves typed-code joins; secret links and QR enter directly.
- Rule maths in `Game.Core` uses `DetMath`, never `MathF`/`Vector2` transcendental or length helpers, so the same run gives the same checksum on every runtime and thread count.
- Choices are per player; the world stops only when every standing player is choosing. Network send rates are in `content/network.json`; changing them never changes the 60 Hz simulation.
- Test connection changes against the real services too: `tools/net-check/check.mjs`, run by the workflow "Check the co-op services".

**System order:** Input or Autopilot -> Movement -> Spatial grid -> Enemy steering -> Weapons -> Projectiles -> Marked areas -> Collision -> Damage -> Death and drops -> Pickup -> XP and level-up -> Spawner -> Animation -> Cleanup.

## How to work

- Every new task starts from the updated `main`: update `main`, create a new branch and open its git worktree in the same directory as the project (`~/code/<project>-<task>`), leaving the main checkout untouched (asked for by Igor).
- At the start of each phase, give me a short task list. At the end, tell me how to run it, what to look for, and what is unfinished.
- Keep changes small and the project compiling. Run build and tests before every commit. Commit at each working step.
- Do not start the next phase until I say so.
- Do not add dependencies or features outside this plan without asking.
- You cannot feel the controls. Ask me about movement speed, impact and difficulty instead of assuming.
