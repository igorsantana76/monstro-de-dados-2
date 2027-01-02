# Decisions

**1. Versions (Phase 0).** .NET SDK 10.0.1xx with workload `wasm-tools` 10.0.16 (Emscripten 3.1.56), Raylib-cs 8.1.0 (raylib 6.0),
Arch 3.2.0. NuGet versions are pinned exactly in `Directory.Packages.props`. xunit is the test framework.

**2. No RaylibWasm template.** Its author archived it because Raylib-cs 8.1.0 ships its own `browser-wasm` library.

**3. Web Release build is trimmed and AOT compiled.** Arch works under both, including command buffers and constant
spawning and destroying. Workarounds, all in `Game.Web.csproj`; retry without them when upgrading Raylib-cs or .NET:
- `raylib.a` lists compiler features that the workload's optimizer does not know, so we link a copy without that list.
- The AOT compiler crashes on `Raylib-cs.dll`, so only those bindings are interpreted. If draw calls become the bottleneck,
  declare the few hot raylib calls ourselves in `Game.Engine`, which is AOT compiled.
- The trimming warning for `Collections.Pooled` (used by Arch) concerns JSON converters that we never call.

**4. The page owns the frame loop and the canvas size.** `main.js` calls C# from `requestAnimationFrame`. It re-applies the
physical canvas size every frame because Emscripten's GLFW resets it to CSS pixels.

**5. The view fills the window.** See 28, which replaced the portrait-only view with bars.

**6. `framework/`, not `_framework/`.** Some hosts reserve names that start with an underscore.

**7. Design follows the Megabonk plan (approved 2026-12-22).** Towers, Zips, modules, protocols and the Formatação.
The approved document is https://claude.ai/artifact/FoSqhkh3Bonc2mB1LBa3DY and it overrides `docs/PLAN.md` where they differ.
Not built (post-launch): the Recycle Bin, the Balance tower, hidden files.

**8. The page delivers pointer events.** raylib's web touch count does not drop when a finger lifts, so taps and the
joystick stuck. `main.js` sends pointer events to `Host.Pointer`; desktop polls the mouse.

**9. Save.** One versioned JSON profile (`Profile`), in `localStorage` on the web and `save.json` on desktop. A run is one
10-minute clock and is not saved halfway.

**10. Balance** was tuned with seeded Idle runs without shop bonuses: from about 70% wins (first map, Normal) down to about
40% (third map, Hardcore).

**11. Tuning.** Values are commented JSON in `content/`. The in-game editor rewrites single values by their position in
the text, so comments survive; a change is kept only if the whole content still loads. On the web the changes are stored
apart from the files and can be exported as text to be folded back into them.

**12. Maps and difficulties (2026-12-22).** Three maps, each with Normal, Desafio and Hardcore, replace the sectors and access
levels. Beating a map on Desafio or Hardcore opens the next one; everything else starts unlocked (`unlockContent`,
`unlockMaps`). Desafio adds an objective and calls the map's second boss; Hardcore keeps the objective, calls both bosses,
turns off revival and raises the multipliers. Extra toughness ramps in over `toughnessRampSeconds`.

**13. Controls.** Fixed stick plus Rolar and Ult buttons. The roll gives brief safety and crosses walls no thicker than
`rollWallPixels`. Each monster has one ult (`content/ults.json`), unlocked and ranked by run level (`ultLevels`).

Decisions 1 to 13 came with the first game. From here on they belong to Monstro de Dados 2.

**14. Same rules, new renderer (2026-12-22).** The code started as a copy of the first game (its commit 3d6a0c8). The
simulation stays flat, so rules, balance and runs match; only values used for drawing were added to it (facing, age of the state
and of the attack, stride). `docs/PLAN.md` describes the original 2D look; the visual rules in `CLAUDE.md` replace it.

**15. Models are made in code.** `tools/ModelGen` writes one texture sheet and `models.json`: bodies of rounded boxes
joined by bones, and clips as keyframes. `ModelLibrary` builds the meshes at load. Texture alpha 0x80 marks parts that glow by themselves.

**16. Animation.** Curves are cubic (Hermite) between keys and are sampled at the drawn frame, so motion is as smooth as the screen.
States blend over `blendSeconds`. Deaths are drawn from an event, after the entity is gone.

**17. Rendering.** Shadow map, scene, glow and finish (outline, colour steps, vignette), then a whole-number upscale. One
instanced batch per bone mesh keeps the calls few, since the raylib bindings are interpreted on the web (decision 3). The
shaders are GLSL ES 1.00 and need instancing and depth textures. Samplers are declared `highp`: the default is low, which
breaks shadows and outlines on phones though desktops hide it.

**18. Look and light are content.** `content/graphics.json` (camera, outline, shadows, glow, resolution) and `content/themes.json` (light per map) are
edited in Ajustes like everything else. For a slow phone, lower `sceneDensity` and `lights` or turn `shadows` off.

**19. Animation frames of 66 ms (2026-12-22).** Replaces the first part of 16. `AnimationClock` holds each pose for `animationStep`
milliseconds; 0 brings the continuous animation back. Each enemy changes pose at its own moment.

**20. Frame rate.** (Clocks and limits replaced by 63.) The browser calls once per screen refresh; `FramePacer` skips the refreshes the chosen rate does not need. A browser
cannot draw faster than the screen refreshes, so "ilimitado" means the rate of the screen, capped at 240.

**21. Text.** Share Tech Mono (SIL Open Font License, `assets/fonts/OFL.txt`) replaces our 5x7 bitmap font. Glyphs are rasterized
at the exact screen size when the scale changes. The panel layer therefore has the full resolution and premultiplied colours.

**22. Full screen and a screen that stays on.** The game never enters full screen by itself: a button on the title and during the run turns it on and off (changed 2026-12-22, asked for by Igor). `main.js` asks for a screen
wake lock; where a frame is refused it, a tiny playing video stream keeps the screen on instead (Chromium's video wake lock).

**23. Every creature is a different fantasy animal (2026-12-22).** Asked for by Igor, for this game only. Playable: dragon, many-tailed fox,
unicorn, kappa and a winged humanoid. Enemies: hellhound, bat, phoenix, amphisbaena, manticore, horned hare, armoured boar, stag, tanuki,
hedgehog, undead crocodile and a minotaur as the miniboss. Bosses: kraken, hydra, sphinx, sand wyrm, mammoth and roc. The folklore is old, the
designs are ours. The bodies live in `tools/ModelGen/Creatures.cs`; ids, behaviours and radii did not change. A new creature must not repeat an animal.
Common enemies are built with fewer facets (`Rig(light: true)`), because hundreds of them are on screen.

**24. Online co-op by lockstep (2026-12-22).** Up to 4 people, asked for by Igor without a game server. Every phone runs the full simulation and only
inputs travel, because hundreds of enemies would not fit a mobile upload. The phone that creates the room packs everybody's inputs into one frame
per step and never waits; the others follow it with a small buffer and predict only their own body, for drawing. A checksum every 120 frames
catches a difference, and the guest then replays the run from its log. A silent player is played by the autopilot and can come back, even after
reloading the page. If the host is gone for `lostSeconds`, each guest goes on alone. The run does not survive a change of host.

**25. Connection.** WebRTC data channels (`net.js`): direct between phones, with STUN to find the way and TURN as a reserve. A public PeerServer only
introduces the phones by room code. Addresses are in `content/network.json`. Pages inside claude.ai block WebRTC, so the online mode needs
the GitHub Pages copy; there the screen explains it.

**26. Co-op rules.** Experience, bits and timed power-ups are shared; everybody chooses their own cards while the run pauses, with a time limit. A
fallen hero gets up when a friend stands close; the run is lost when all are down. The numbers are in `content/coop.json`.

**27. GitHub Pages follows main (2026-12-22).** Asked for by Igor. `.github/workflows/pages.yml` tests, builds and publishes every push to main to
the same address. The stick floats by default; the option was renamed to `fixedStick`, so saves from before also get the new default.

**28. Portrait and landscape (2026-12-22).** Asked for by Igor, for PC and phones held sideways. `PixelViewport.Wide` is true from 1.3:1 on: the base
becomes 320x200 virtual pixels, so buttons and text keep their size, and every screen has a second layout (columns, cards side by side).
In between, the tall layout stretches. The camera sees `cameraWideHeight` up and down and at most `cameraWideMax` across, about the same area as in
portrait, so neither side sees more enemies. The simulation does not know the shape of the window, so co-op mixes both.

**29. One folder per published build (2026-12-22).** GitHub Pages lets browsers keep files for 10 minutes. A returning player got the old
`dotnet.boot.js` with the new `.wasm` files and the game refused to start. `tools/publish-pages.sh` now puts each build in `build-<hash>/`, `index.html`
is the only file that changes in place, and the last 10 builds stay for pages opened before the update. Asked for by Igor: nothing old is ever
used. `index.html` has the no-cache tags and also asks the server for the current build each time it opens, reloading itself while it loads if it is behind.

**30. Graphics quality (2026-12-22).** Asked for by Igor: the game was heavy on a PC. A maximised browser on a 1080p screen drew the scene at full
resolution, 3.5 times the pixels of the full screen, because the scene scale was rounded to a whole number. Now `content/quality.json` has five levels
(Baixa to Máxima) and Opções > Gráficos changes each part alone. The automatic quality of the first version is gone, see 33.

**31. Screen tests (2026-12-22).** `tests/Game.Screen.Tests` plays the real game in a hidden window at 12 sizes, both ways up, through `GameApp.PretendSize`
and `ScreenProbe`. It found boxes that vanished after a resize: raylib's render textures keep their depth in a renderbuffer, and freeing it as a texture
erased another texture with the same number.

**32. Harder on every level (2026-12-22).** Asked for by Igor. Enemies hit harder and last longer, more each minute, with more elites and tougher bosses;
the number of enemies did not change. Runs won by the autopilot (75 per level, all maps and monsters): Normal 76% -> 59%, Desafio 69% -> 36%,
Hardcore 64% -> 20%. Early deaths (first minute) come mostly from the autopilot. How it feels to a person is for Igor to say.

**33. The person's graphics are never overruled (2026-12-22).** Asked for by Igor: the automatic parts of 30 lowered the picture during the run, so an option
seemed to work in the menus only, and the pause screen had no way to the options. Now the game starts at Alta, 100% of the window, unlimited frame rate and no
dynamic resolution, and Gráficos opens from the pause with the run in sight behind it.
- The scene is 25, 50, 75, 100 or 200% of the window. 75% and 200% are filtered when put on the screen, because their pixels would come out uneven.
- "Meta de FPS" is off by default. With 30, 40, 60 or 120, never above what the screen shows, `SceneScale` goes down to hold it, not under 25%, and back up
  to the chosen size.
- "Ver gráficos sugeridos" runs `QualityPilot`: it draws each frame several times, the work of twice the refresh rate (a browser cannot show more than the
  refresh rate, and cannot time the GPU), and offers the best level that holds the pace. Nothing changes until it is accepted.

**34. The save can leave the device (2026-12-22).** Asked for by Igor. Opções > Salvar e carregar writes one JSON text (`Backup`) with options, progress and
the changes made in Ajustes, as a file or as text to copy, because claude.ai pages may block downloads. A text is checked whole and shown before it replaces
anything, can be undone, and never brings the device's co-op number along. The last monster, map, difficulty and mode are now saved too.

**35. Third person (2026-12-22).** Asked for by Igor, in the manner of Megabonk, without touching the view from above. `Chase.cs` holds it: a low camera behind the hero.
- Only the drawing and the meaning of the stick change. `Steer` turns the stick to a world direction before the input enters the run, so both views play the same
  simulation and may meet in one co-op room (a test compares the checksums).
- A finger on the right half turns the camera. With one thumb it comes round by itself towards where the hero goes. On a PC the mouse is held (pointer lock) while
  the run is played and let go for cards and menus; its buttons roll and cast. Where a page refuses that, dragging and the arrow keys turn it.
- Fog hides everything at `chaseFogEnd`, a little past where enemies appear, so they do not pop up. Walls between the camera and the hero are seen through, and
  what the camera is inside of is not drawn. Enemies near and out of sight get a mark on the edge.
- The outline pass allows for the floor getting deeper from pixel to pixel at a low angle, and ends with the fog.
- New scenery must look right from both: whatever is drawn needs all its sides, and a tile must cover its floor.

**36. Every way to connect at once (2026-12-22).** Igor's first real test, on mobile data, failed. The public PeerServer closes the line of anybody whose
messages lack the fields of the PeerJS library, which a local server did not show; and the PeerJS relays no longer exist. Replaces the relay part of 25.
- The browser tries the local network and the internet together and keeps the shortest way. A TURN relay can be added to `iceServers`; the free ones
  without an account were all down (PeerJS, Open Relay).
- Asked for by Igor: a list of further relays, all tried at once. `relay.js` speaks MQTT over secure WebSocket to the brokers in `relays`. They also
  introduce the phones if the PeerServer is down. If nothing direct opens in `relayAfterSeconds`, the line moves to the first broker of the list that answered, for
  the rest of the connection. The brokers are free test services with no promises, and anybody can listen there, so all is encrypted with a key made
  from the room code. The code is short: this stops the curious, not a determined attacker. Only names, inputs and network addresses travel.
- `KeepRoom` keeps the room answering, and the host's run going, while the page is out of sight, as when sending the code in another app.
- `.github/workflows/net-check.yml` checks all the services from a real network, with the game's own `relay.js`.

**37. Three worlds (2026-12-22).** Asked for by Igor: the look was too dark and generic. Map 1 and the menu now recall open, windy fields with old lit stone
markers (the mood of Breath of the Wild, with nothing copied from it); map 2 is a medieval Greek and cyberpunk acropolis above the clouds; map 3 is a broken
space station. The ids of the maps did not change, so saves still work. Replaces the dark palettes of before.
- `themes.json` holds light, sky, patches, trails, cloud shadows, wind, plants and the colours of the panel for each map. `Landscape.cs` draws the place:
  ground, walls, plants that lean with the wind and away from the hero, air, animals, people, weather, horizon and the view behind the menus.
- The sky is painted by the finishing shader wherever nothing was drawn. So every tile must cover its floor, and around the temple and the station there is nothing.
- `Look.Surface` tells the body shader what it lights: a body, the ground (patches and trails), a thin plant or a landmark on the horizon.
- The menus take the theme and the tune of the newest map the player has opened; choosing a map shows that map.
- Text over the view stands on a plate (`Heading`, `Plate`), because the view is now light.

**38. People and events (2026-12-22).** Two people per map (`npcs.json`) with offers, once per run each, and two kinds of event per map (`events.json`): one that
strikes everybody under it, enemies too, and one that helps. They are rules, so they live in `Game.Core`, follow the seed and are in the `Checksum`.
People are placed last on the map, so that a known seed keeps its layout. The autopilot's win rates stayed about the same.
Animals, birds, petals and rain are only drawing. `--at Npc` and `--event storm` on the desktop show them for checks.

**39. Behind the hero by default, no idle mode (2026-12-22).** Both asked for by Igor. The view from behind is what everybody gets, older saves too: the save
has a new field, `topView`, and the old `thirdPerson` is ignored. The camera went from 96 to 112 away (`chaseDistance`). The view from above stays as an option.
The idle mode is gone from the screens, the save and the room's commands. `Autopilot` stays, because it plays for whoever lost the connection in co-op, runs the
balance checks and starts the automated runs (`--run`).

**40. Icons (2026-12-22).** Asked for by Igor: a 16-bit icon for every upgrade, weapon, offer, item, character and challenge.
- `tools/IconGen` draws them from shapes: few tones per material, light from the top left, a dark line around each part. Monsters, people and bosses are
  portraits taken from their 3D bodies and brought down to 24x24 and 15-bit colour, so they always match the game; run it again after changing a body.
- "Challenge" was read as missions, difficulties and objectives; maps got icons too.
- The pause shows what the hero carries as a grid of icons, and a touch on one tells what it is. Messages wait while cards are open.

**41. Modern sound (2026-12-22).** Asked for by Igor: less 8/16-bit, and a soundtrack for each map that fits its place. The square waves and the 11 kHz tunes are gone.
- `tools/SoundGen` writes everything from code, as the models are: recorded instruments (the free MuseScore_General sound font, played by fluidsynth) mixed with our own
  synthesizers, drums, room, echo and limiter. It needs three free programs on the machine that makes the sounds; the game itself has no new dependency.
- Tunes, all original, 67 to 104 s, loop without a seam: menu (piano, strings), Campos da Aurora (flute, strings, plucked strings, soft drums), Acrópole Neon (santur, lyre and
  choir over a synthwave engine), Órbita Partida (cello, glass, voices, growling bass, broken beat).
- Attacks, deaths, pickups, the roll, the ults and the strikes of the sky were silent and now sound. `RunSounds.cs` compares the run before and after each
  frame, so the rules do not know about it and co-op is not affected.
- Volumes, pitch variation and minimum gaps are in `sounds.json` and `audio.json`, which belong to the person, not to the run.
- Tunes are streamed (little memory) and sounds load over the first frames after the first touch. Ogg Vorbis: about 5 MB in all.

**42. Five hits at level 1, and the camera further in portrait (2026-12-23).** Both asked for by Igor. A common enemy's hit is 21 or more, so a level 1 monster of
85 to 100 of life falls to five hits of any single enemy (Nevi, with 120, to six). So that the end of a run did not get four times harder too, the growth per
minute went from 12% to 6% and the difficulties multiply damage by 1, 1.3 and 1.5; bosses hit as before and storms start about the same.
Runs won by the autopilot (75 per level): Normal 59% -> 39%, Desafio 36% -> 24%, Hardcore 20% -> 13%, and most of its deaths are now in the first minute.
`chaseDistanceTall` is the third-person distance in portrait: 165, against 112 in landscape.

**43. A panel that is nice to touch (2026-12-23).** Asked for by Igor: menu sounds as pleasant as those of the Nintendo Switch and its games. Nothing is copied from them.
- One family: soft bubbles that slide into their note, doubled by marimba and thumb piano, all in the scale of D. Going forward rises, going back falls.
- Every button answers now; many were mute. Choices side by side climb the scale, and what cannot be used says so (`deny`).
- These sounds skip the drive that the others get, and are loaded with the first touch so that it is heard too.

**44. Smaller crowds, the size of the FPS counter and a speed test (2026-12-23).** Asked for by Igor.
- Common enemies are drawn and collide at 0.65 of their size (`commonSize`), elites at 1 (`eliteSize`, was 1.35) and bosses stay as large as they were. Damage is
  untouched. Runs won by the autopilot (75 per level): 45%, 20% and 17%, about the same as before.
- The FPS counter has three sizes and four opacities, besides its corner. It has a font of its own, so it is as sharp at every size.
- Igor's phone draws a third of the frames in portrait. It could not be reproduced here: draw calls, overdraw, canvas size and time per frame are alike both ways up.
  Opções > Gráficos > "Testar lentidão" measures the same picture with one part changed at a time, both ways up, and ends in a text the person can copy
  (`SpeedTest.cs`). Nothing is sent by itself. It is hidden in co-op, where a busy phone would hold the others back.

**45. A page that the phone shrinks (2026-12-23).** Igor's speed test showed the cause of the slow portrait: with Chrome's "desktop site" on, the page is laid out 980 wide
and shrunk to fit, but `devicePixelRatio` does not say so. The canvas had 3675x7028 pixels on a screen of about 1440 across: 26 million in portrait, 5 million in landscape.
`shrink()` in `main.js` finds how much the page was shrunk, so the canvas has the pixels of the screen and no more, and the text box grows back to a readable size.

**46. Fighters, not toys (2026-12-23).** Asked for by Igor: smaller heads on the playable monsters, and less cute. `Grow` in `tools/ModelGen/Models.cs` reshapes every form after it
is modelled: the head is a third smaller (a fifth for Zunzo, who is a person), legs, arms and chest are longer, and the pear-shaped body became a chest over a waist.
`HeroFace` draws narrow eyes under a heavy brow in place of round ones with blush. Enemies, bosses and people keep their proportions. Portraits were made again.

**47. A camera that glides behind the mouse (2026-12-23).** Asked for by Igor. In third person the mouse (and the arrow keys, on a PC) no longer moves the camera itself: it moves
the place the camera should reach, and `Glide` takes it there with a critically damped spring, about 0.1 s behind (`chaseMouseDelay`; 0 turns it off). It starts and stops
softly, never overshoots and feels the same at any frame rate. A finger on a phone still moves the view at once.

**48. The horizon stands still (2026-12-23).** Igor saw the mountains and the marker turn and walk along with the camera: they stood 230 units from the hero.
Now they stand at fixed places a thousand units from the middle of the map, so turning or walking hardly moves them against the sky. The camera behind the hero
sees that far; the floor still ends in the fog, and the sky shader paints the rest of the map's floor in the fog's colour, so that no edge follows the hero.
`--place 512,440` and `--pitch 8` on the desktop show it.

**49. Marombyte (2026-12-23).** Planned with Igor and approved by them: a sixth monster, a shirtless brute who is half man and half machine. He is modelled apart
(`tools/ModelGen/Marombyte.cs`), so `Grow` does not touch him, and stands at the end of the lists, so saves keep their last monster and missions.
- Machado Binário, the behaviour `cleave`: a turn of the axe whose rim cuts and whose handle only hits. Up to five cuts bleed; they are apart from the infection of the Vírus, so
  both act on one enemy. The swing waits for someone in reach. Like any weapon it is in everybody's cards.
- Pose and coin belong to the monster (`poseSeconds` and `coinSeconds` in `monsters.json`, 0 for the others). The pose blocks one hit, so he falls to six hits at level 1 and not five;
  the first toss comes after 12 s, so that the armour of the human side does not change that.
- Sentença Final, the kind `guillotine`: the leap is part of `PlayerSystem.Walk`, like the roll, so a guest in co-op sees it at once. It lands beside the prey, never in a wall.
- With the numbers of the plan the autopilot won 87, 57 and 60%. He was weakened (reach 46 -> 42, damage 16 -> 10 and 4 -> 3 per level, 1.5 -> 1.7 s, special 200 -> 150, pose 15 -> 20 s
  and stun 1.5 -> 1 s, human side 2 -> 1 of life and 0.25 -> 0.15 of armour) to 52, 35 and 19% (75 runs per level, all maps); Nevi, the strongest until then, has 49, 16 and 9%.
- Igor found him too big on the screen, so each form now stands 5% above the average height of the other five in the same form (he was 19 to 41% above). Only the body changed:
  what hits him, his reach and his speed are the same.

**50. Bars that stand still, and towers that take their time (2026-12-23).** All asked for by Igor.
- The life of the bosses, and now of minibosses and guardians too, is at the top of the screen under the clock (`DrawBosses`): bosses first, up to four, two side by side on
  a wide window. Nothing floats over their heads any more.
- The bar under the hero no longer trembles. Whole panel pixels made it jump back and forth on rounding alone, and it shook with the camera. It now takes the shake out,
  ignores moves of less than a pixel, and lies on the screen's own pixels.
- Every tower charges in 5 to 10 seconds, more the fewer there are on a map: upload 5, mining 6, sync 7, download 8, quarantine 9, pirate 10 (`world.json`). Towers had no
  rarity of their own, so how many there are is taken as it. All of them now show the area of the upload tower, because nobody can stand still for that long beside one.
  Runs won by the autopilot (75 per level): 56%, 24% and 20%, against 45%, 20% and 17%.
  Changed the same day: Igor found them too hard to start, so they take 3 to 5 seconds, in the same order: 3, 3.4, 3.8, 4.2, 4.6 and 5.
  Every hero also walks 10% slower, asked for by Igor (`playerSpeed` 62 -> 55.8; the roll did not change). Won by the autopilot (144 per level): 54%, 24% and 21%, against 52%, 29%
  and 21% before both changes, which is within chance.

**51. Cel shading (2026-12-23).** Asked for by Igor from a plan with previews; it replaces the pixel-art look of the 3D scene. The panel and the icons stay in pixel art.
- One lit tone and one shaded tone with a hard edge; the shade leans to a colour of each map. Shadows of the map are blended from four texels and cut again.
- Ink comes from the depth: thick where a body ends, thin where it folds. Plants are inked in their own green and see-through things not at all, told apart by the alpha
  of the scene. Baixa and Média look for lines in two directions (`outline` 1), the others in four (2).
- Flat textures painted by the same patterns and ramps; the sheet is doubled with Scale2x. Only the playable monsters and the bosses have more facets, so the triangles stay about the same.
- Edges are softened (FXAA) in the copy to the screen, which costs no extra pass.
- Cost per frame with a software renderer, against the look before: 5 to 18% more. The first prototype cost 100% more.

**52. The defeat as a scene, defaults by section, and the side of the stick (2026-12-23).** All asked for by Igor.
- A run lost ends in five seconds of film (`Fall.cs`): everything stops, the camera comes round to the hero's face from either view, and grey spreads from the hero over the floor,
  the horizon and the sky, while only the hero and the pieces of data that leave it keep colour (`Stage.Drain`, `Surface.Hero`). A touch skips it after the first second.
  The simulation is already over by then, so nothing in it can differ between phones; in co-op it plays when the whole group has fallen, and a hero that friends can still raise
  lies down as before. The chips are saved before it begins. Its times and distance are the `fall*` values in `graphics.json`.
- Ajustes has one button at the top: everything back to the defaults on the list of files, and only the open file or entry inside it. It asks once more.
- The stick can be on the right, fixed or floating; the buttons, the coin and the half that turns the view change with it. `StickSide` is 0 until the person chooses;
  until then the side is in `controls.json`.

**53. One hero on the first screen (2026-12-23).** Asked for by Igor: the monsters stood about like toys. Now only the one last played is there, close, seen from low, in a fighting stance
(`stance`, a clip of ModelGen), lit from one side, with a lamp of its own colour on the other. The world behind it is out of focus and darker, with rays of light opening behind the body.
- `Stage.Spot` says how deep the one in focus stands. The background is smeared at a quarter of the size, weighed by depth so that the body's colours do not leak out, and the last pass puts both together.
  It costs only on that screen; without glow in the graphics options there is no blur.
- The name is a shape and not a coloured picture: `tools/SpriteGen/Logo.cs` cuts and bevels letters of our own (`logo.png` holds which way each point leans), and a shader lights it as metal in the
  colours of the monster. It falls into place once and gleams every few seconds. The horns are the monster; the bits that run out of the I are the leak.
- One screen per monster, chosen by Igor among six: fire, water, earth, air, the four at once, and a portal. They are flat colours painted by the last shader, in the place of the floor of the map; the
  horizon of the newest map shows through. All of it is in `content/starts.json`; `docs/START_SCREEN.md` says what to do when monsters or maps change.
- The game is called "Project Survivor: Data Leak" for now (Igor, same day). Only what players see changed: the address, the repository, the keys of the saves and the ids in files stay, so nothing is lost.
- Later the same day, Igor: it always showed the same monster, the last one played. Now they take turns, another each time the screen opens (`NextStar` in the save), locked ones too.
  What is chosen for the run is still the monster last played.

**54. Ajustes out of the players' way, with a search and sets (2026-12-23).** All asked for by Igor.
- Opções > Outros holds Debug and "Ajustes de jogabilidade para desenvolvedores"; the button in the main menu is gone. In a run, Ajustes is still behind Teste, which only Debug shows.
- Debug starts off, on desktop too, and opening Ajustes no longer turns it on. Because it did, saves have "on" that nobody chose: the option has a new name in the save (`testTools`) and
  starts off once for everyone. The FPS counter was already off by default, and a corner chosen by the player stays.
- The search looks through every file at once: place, name, description and texts, without accents. Its results are edited right there.
- A set is only the changes, under a name, kept in the profile, so it goes along with Salvar e carregar. Loading one can be undone.
- The JSON has the changes and every value (`ContentStore.ExportJson`). Read back, only what differs from the files of the current version becomes a change.

**55. One film of the defeat for every view (2026-12-23).** Asked for by Igor.
- The camera of the scene has a course of its own; the camera in use glides into it in the first third, so from there on both views show the same pictures. What stands in the way fades, towers too.
- The large words are one of 10 English phrases of up to 4 words, and in the corner is one of 18 jokes in the language of the game, both drawn at random and never twice in a row.
  They are the numbered texts `fallPhrase1`.. and `fallJoke1`.. in `strings.json`; the next number is all a new one needs.
- `--film 20 --frames 146 --skip 12 --die-at 32 --screenshot folder/` saves the pictures of a film, for previews.

**56. One hand (2026-12-23).** Asked for by Igor: a way to play with one thumb and no joystick, that rolls by itself after a second against a wall and casts the special when it
is needed. A phone held upright starts with it and with the camera above; on its side it keeps the joystick and the camera behind. A computer does not change.
- The hero walks only while the thumb is on the glass, and stops when it lifts (Igor, same day, after playing the first version, where he kept running and a tap stopped him).
  A slide starts him at once; a thumb that stays still, after `holdSeconds`, in the last direction, so a short tap does not move him.
- Camera above: he goes where the thumb last slid. Camera behind: sliding to the side turns him, a quick slide down turns him around.
- Two taps roll, when the second one comes down, so that it may stay and go on: with the roll only at walls, the autopilot held to these controls won 8% instead of 25%.
- "Against a wall" means that the wall takes more than half of the way, so sliding along one does not count. The roll goes straight through a thin wall, or to the nearest side that is
  open and has no live floor, and the hero goes on that way.
- The special goes off with low life and somebody near, five enemies close, twelve around, or a boss or miniboss in reach.
- It is all input (`OneHand` in the core presses buttons), so a room can mix it with sticks. In co-op the wall is judged by the predicted hero.
- Each way of holding the phone has its own choices (`Profile.Upright` and `Profile.Sideways`; a computer uses the second), empty until the person chooses. The old single `topView` and
  `stickSide` go to both. The old `topView` off counts as no choice.
- With one hand the icons of the roll and the special stay by the right thumb, whatever the side of the stick.
- The stick and the camera moved from Opções to Opções > Controles, called Opções > Jogabilidade since later that day (asked for by Igor).

**57. The first questions (2026-12-23).** Asked for by Igor: the first time a phone opens this version, it asks how to play, with pictures. "Usar o recomendado" answers everything
with one touch; otherwise there are four pages, two for each way of holding the phone, where a touch on a picture answers and goes on (`Setup.cs`).
- What is recommended is what `controls.json` gives to who never chose, so the two cannot differ. The side of the stick is asked only for a phone held upright.
- `Profile.SetupSeen` keeps the version answered: who has progress is asked too and loses nothing. Raise `SetupVersion` to ask everybody again. A computer is not asked.
- The pictures are taken from the game by `tools/setup-pictures.sh` (run it again when the look changes); the phone and the fingers over them are drawn by code.
- The same pages open from Opções > Jogabilidade > "Escolher com imagens".

**58. Wandering skeletons (2026-12-23).** Asked for by Igor: the weak enemies of the beginning were too fast. The hellhound (`chaser`, whose id stays, for saves and maps) became a skeleton 40% slower, 32 -> 19.2;
the bat of the first minute, which was faster still, is 40% slower too, 53 -> 31.8, and stays a bat.
- The behaviour `skeleton` gives each one a body of its own when it is made (`Skeletons.Roll`, `Frame`): two legs, one (0.6 of the speed) or none (0.35), arms, head, up to four pieces of armour, the level of
  the armour and one of three sizes. One leg or none is 20% of them. Life grows with every piece worn, with the level and with the size; damage never changes, so the rule of five hits holds.
- Nobody wears armour in the first 45 s; bronze, iron and gold arrive one after the other. All of it is in `content/skeletons.json`.
- One model for all (`e_skeleton`), drawn without the bones that are missing (`Model3D.Mask`), and three of armour (`armor_1` to `3`) with the same bones, drawn over it (`Bones.cs`).
- Being slower, more of them are alive at once, about 85 around the hero instead of 45. A skeleton has fewer triangles than the hound had, and a frame costs 1 to 8% more with a software renderer.
  Runs won by the autopilot on Normal (90 per monster): 37% on average before and 40% after, which is within the margin of 4.

**59. Chests, and a draw before the cards (2026-12-23).** Asked for by Igor: loot chests from minibosses and bosses, and one or two seconds of suspense, in the colour of the best rarity coming,
on a new level, on a chest and on a tower.
- A miniboss used to hand its module over at once. Now it leaves a chest (`PickupKind.Chest`), opened by walking up to it, never pulled, never inside a wall, with a column of light and a mark at the
  edge of the screen. A boss leaves a bigger one: more modules, the first never common, and Bits. Everything inside is taken together (`Decision.Chest`), and in co-op each player gets a chest of their own.
- The question at the end of a run waits for the boss's chest, for at most `bossChestWait` seconds, so that nobody is asked to leave before opening it.
- The draw (`Reveal.cs`) is only for the eyes: the cards were already dealt, so no run changes. Reels stop on the very icons of the cards; a chest trembles and opens. The colour climbs from Comum to the
  best rarity and stays there. 1 s for Comum to 2 s for Lendária, half for Recarregar; a touch does not skip it, what is left runs `revealSpeed` times faster (Igor's choice). Shops and yes-or-no questions have no draw, because nothing is drawn there.
- Modules have four rarities and cards five, so Rara was shown as Incomum and Lendária as Épica. `Offers.RarityOf` puts that right.
- Numbers: `drops.json` (chest*), `graphics.json` (reveal*), `cards.json` (newPowerRarity, evolutionRarity). The Teste panel has a button that drops a chest; on desktop, `--deal boss --deal-at 1.2`.

**60. The pause tells kinds apart, and the fourth slot is bought (2026-12-23).** Asked for by Igor: it was not clear what each thing picked up was.
- The pause has a group for each kind: powers, protocols, modules and status. Status is the plain attributes from towers, people of the map and mines, summed (`PlayerState.Gained`, which only the screen reads).
- Powers and protocols show how many slots are taken, as in 1/3, and the empty ones. The numbers come from the rules of the run (`Simulation.PowerSlots`), the same that the cards obey.
- What does not fit goes to further pages of its own group. In portrait, Gráficos and Sair share a row to make room.
- Everybody has three slots of each kind. The fourth is sold in the shop, powers and protocols apart, after the first map is beaten on Desafio (`needs` in `shop.json`). `unlockContent` no longer opens slots.
- The shop used to sell the third slot as well: who had bought both gets the 120 Chips of it back, and who had bought one keeps it as the fourth, even without the victory.

**61. "Aplicar gráficos sugeridos" plays a busy scene and applies what holds 60 (2026-12-23).** Asked for by Igor; replaces "Ver gráficos sugeridos", which drew the still menu several times over, trusted the pace
of the screen and only offered a level.
- `LoadScene` (core) is a run nobody plays: 200 enemies, the bosses, five powers and the special, on map 3, always full. Runs of the autopilot have fewer than 200 enemies near the hero 95% of the time.
  A run paused behind the options is set aside untouched.
- What is timed is the work of each frame, logic and drawing, until the graphics chip is done with it: reading one pixel back waits for that. So neither a frame limit nor the Hz of the screen changes the result.
- The choices are levels and sizes together, from the lightest to the heaviest (`trialFrom`/`trialTo` in `quality.json`; each at least as heavy as the one before, which a test enforces), and are searched by halves.
  One passes when at most 5% of its frames take more than 75% of the time of a frame at 60. The winner must pass again for longer, or gives way to the next lighter one.
- One touch does it all, about 10 seconds, with a way to cancel. It replaces the parts changed by hand and raises a frame limit below 60. If not even the lightest holds 60, that one is applied and the screen says how many it reaches.
- The numbers are the `trial*` values in `graphics.json`.

**62. Life and shield that come back (2026-12-23).** Asked for by Igor.
- Every hero recovers 1 more life per second (`baseRegen` 0.6 -> 1.6), on top of what upgrades give.
- The shield comes back after 15 s without damage, the whole of it in one second (`shieldDelay` 4 -> 15, `shieldRefill` 0.25 -> 1). It used to start after 4 s and take 4 s
  to fill, so it now waits longer: my reading of "full regeneration after 15 s", told to Igor. Both values are in Ajustes.

**63. No hidden cap on the frame rate (2026-12-23).** Asked for by Igor, whose 120 Hz phone never passed 60. Replaces the clock and the limits of 20, and "Meta de FPS" of 33, which is gone.
- Chrome on Android, since version 145, holds a page's `requestAnimationFrame` and what is drawn in it to 60 a second on a 120 Hz screen, unless a finger moves
  (`ThrottleMainFrameTo60Hz` in Chromium's `cc/base/features.cc`). The clock of a worker is not held, and a canvas given over with `transferControlToOffscreen` reaches the screen without the page.
- `clock.js` has three clocks, and `FramePacer.Clock` picks the lightest that reaches the choice: the page's up to 60, the screen's (the worker) for auto and for limits the screen can show, and
  none at all for unlimited and for limits above the screen, where each frame starts when the one before it is ready. That one reads a pixel after each frame: otherwise frames pile up in the
  graphics chip and touches answer late.
- The choices are 30, 60, 120, 144, auto and unlimited; the old ceiling of 240 is gone. A page can draw more frames than the screen refreshes, and the counter counts them, but the screen only
  shows the newest at each refresh. They cost heat and battery, so whoever never saved a choice now starts at auto. Older saves keep theirs.
- To see Android's limit on a computer: Chrome with `--enable-features=ThrottleMainFrameTo60Hz` on a 120 Hz screen.

**64. The page waits for the graphics chip before it starts (2026-12-23).** The game sometimes did not open on Igor's phone: "cannot load assets/sprites/icons.png", until the page was loaded again a few times.
- The picture was fine. Chrome gave the page no WebGL context (`getContext` returned null), which it does for a while after its graphics process fails; raylib goes on without one, and icons.png is the first picture
  the game asks for. Refusing the context in a test browser gives the same message, word for word. What made Chrome refuse it on that phone is not known.
- `graphicsReady` in `main.js` tries every half second, says so on the page after one second, and loads the page again after 8 seconds, at most 3 times. After that it keeps trying and shows Chrome's own reason.
- To see it: in a test browser, make `HTMLCanvasElement.prototype.getContext` and the one of `OffscreenCanvas` return null for a while.

**65. The game opens without its sounds (2026-12-23).** On a company's computer (Chrome, Windows) the page stopped at the first sound, "download ... 0_back.ogg failed 0 Failed to fetch", and opened on another machine.
- Something there refused the file after three tries: a network filter, an extension or an antivirus, not known which. A sound that does not arrive is now an empty file, and `Audio` skips it.
- `fetchFile` in `main.js` tries every file again after 0.5 and 1.5 s. When one the game cannot do without fails, the page says so in Portuguese above the technical text.

**66. The air never covers who is fighting (2026-12-23).** Asked for by Igor: birds and other scenery in the air were hiding the enemies and the hero.
- Birds, petals, dust, wind, rain and the small animals are drawn as `Surface.Air`: each keeps its place in the picture but takes the depth of the floor behind it, or of the far sky. So whatever stands
  on the floor is drawn over it, exactly, from both cameras and at no cost per enemy. They have no halo, and what the wind carries casts no shadow.
- There are half as many, at half the opacity, and what the wind carries is 30% smaller: `airAmount`, `airOpacity` and `airSize` in `graphics.json`. Behind the hero, they fade out close to the camera.
- Birds (`Surface.Flyer`) keep their number, size and whole shadow, which Igor liked. From above only the shadow is drawn; from behind the hero, the bird is also there, see-through.
- What tells something about the run (strikes, zones, hits, drops) is not air and stays as it was.

**67. Bosses that can be dodged (2026-12-23).** Asked for by Igor: the hitbox of the final boss gave no chance, and it should use more cones and areas, announced and dodgeable. Read as the six bosses of the maps, not the minibosses.
- Touching a boss hurts within `hitbox` (`bosses.json`, 15) and no longer within its `radius` (22), which stays as the body that powers hit. So the hero gets closer without losing reach.
- Four attacks mark the floor first: `cone`, `slam` (a circle around it), `halo` (a ring, safe close to the boss) and `petals` (cones all around, then again where the floor was free). Every boss has at least two kinds
  and fewer bullets than before. What is drawn is exactly what hurts (`Area.Covers`); the colour fills the shape as the blow comes.
- The boss stands still during the warning, and anger never shortens it: only the walk between attacks gets shorter. A test checks that every warning can be walked out of 0.4 s late, on sand and without a roll, so it
  works with one hand.
- The charge used to follow the player until the last instant, under a warning 12 pixels wide for a body that hurt over 54. Now it runs where the warning pointed, and the lane is as wide as what hurts.
- One warning at a time (`AreaSystem.Busy`), so the two bosses of Hardcore never close every way out.
- All values are in `combat.json` (`boss*`) and the order of the attacks in `bosses.json`, both in Ajustes.
- The autopilot wins about 89, 76 and 71% of the boss fights it reaches on Normal, Desafio and Hardcore, and won 85, 62 and 61% (270 runs, so give or take 10). It was also taught to leave marked ground.

**68. Graphics fitted at the first opening, sound off the page's thread, and a fuller speed test (2026-12-23).** Asked for by Igor, after a friend's phone (Mali-G57) had broken sound and 40 FPS on "Baixa".
- The first time the game opens, `FirstFit.cs` runs the test of 61 by itself, before the first questions, and shows what it chose. It can be skipped. An older save is fitted too, once, unless its graphics were changed by hand.
  It is tried twice at most, in case the test itself brings the page down.
- The goal is no longer 60 for everybody, which made weak phones ugly. Each level of `quality.json` says what it must hold in the full fight (`trialFps`): 30 for Baixa and Média, 45 for Alta, 60 for Ultra and
  Máxima. So a weak phone gets the best picture above 30, and a stronger one becomes fluid before it becomes heavier. A limit of FPS chosen by the person stays, and more than it is not asked for. Work may take 80% of a frame (`trialRoom`).
- At 30 frames per second a run takes two steps per picture, and so does the scene of the test.
- The cause of the broken sound: raylib's web audio mixes in a ScriptProcessorNode, on the thread that runs the game, 2048 samples (46 ms) at a time, and the tunes are decoded there too. Frames that take about that long leave holes: in a
  browser kept busy 90 ms at a time, 130 clicks in 12 s, and 2 (as many as the tune itself has) with the new way.
- `sound.js` gives the files to the browser, which decodes and mixes them on its own audio thread (`ISpeaker`). Same volumes: raylib leaves 0.6875 of a centred sound. raylib still plays on desktop and where a browser cannot decode Ogg Vorbis.
  Sound stops while the page is hidden. A decoded tune takes about 40 MB, so only one is kept.
- "Testar lentidão" now also has the full fight, the panel, the time of the graphics chip, the spread of the frame times, the sound lost during each part, the device's cores, memory and battery, the last fitting, and how the last run went. It can
  end without turning the window.

**69. A kinder fitting and fewer pixels on an upright phone (2026-12-23).** Asked for by Igor: the first fitting (68) gave the lightest graphics to a strong phone (Adreno 740, 1440x2760).
- That phone drew the full fight at 44 to 63 frames per second on "Baixa" and still failed the goal of 30: a frame counted as late from 27 ms on, and 5% of them were enough. Now a frame has its whole time (`trialRoom` 1) and 10% may be
  late (`trialLate`). The goals of `quality.json` stay: 30, 30, 45, 60, 60.
- The scene has 110 enemies instead of 200, still more than the 85 that a run usually has near the hero, and each choice is tried for longer.
- Upright, the same phone needed 7.5 ms for a frame without any 3D and 4.5 ms on its side: 4 million pixels for the panel and the canvas. On touch screens the canvas now has at most 1080 pixels on its short side (`touchPixels`), and the page
  enlarges it smoothly. On that phone this is 44% fewer pixels; phones up to 1240 wide are untouched.
- Graphics that the severe test chose are fitted again at the next opening; what a person chose by hand stays.

**70. The bosses come in (2026-12-23).** Asked for by Igor: the boss appeared at once on the portal, on top of whoever had called it. Igor chose one entrance for each map from three filmed proposals.
- In 72 measured runs (maps 1 and 3) where the player walks away as soon as the boss is there, 14 were dead within 4 s. With 5 s of wait, none.
- Map 1: it falls from the sky (5 s). Map 2: it breaks through the ground (6 s). Map 3: the lights go out and its eyes come nearer (7 s). `entrance` and `entranceSeconds` in `maps.json`; 0 seconds brings the boss at once, as before.
- The player keeps the controls. A red circle shows where not to stand; whoever is still in it is thrown out, unhurt. The boss then roars for 1.2 s without moving, hurting or attacking (`bossEntrance*` in `combat.json`).
- The two bosses of Hardcore land 1.6 s apart.
- Meanwhile the common enemies run away, nobody new appears and the clock of the run stands still, so the wait costs nothing of the timeline (`WaitedForBoss`).
- The rules are in `EntranceSystem`, with everything in the checksum; `Entrance.cs` of the engine only draws and plays. The heart beats faster as the time runs out, and the music steps back.
- The dark of map 3 is the one exception to "never dark": it lasts 7 s, always leaves a light around the hero, and Opções > "Escuro/clarões" turns off the dark, the flashes and the red edges.

**71. A qa address before main (2026-12-23).** Asked for by Igor, so that the page everybody plays never breaks. Replaces "every push to main" of 27: the branch `qa` has its own GitHub Pages address and gets each
change first; `main` follows only when Igor approves. How to do both is under "Publishing" in `CLAUDE.md`.
- qa is a stack: several threads add to it, one merge for each request, and Igor approves the whole at once.
- A release copies the files that were tested in qa instead of building again: `release-<source>.html` in each qa build tells which source it came from. Only what the build uses counts, so a change to the documents does not ask for a new one.
- The build does not know where it is. The page tells it (`data-channel`), and shows the commit at the bottom edge of qa only.
- GitHub Pages is one site, so both addresses share `localStorage`: qa has keys of its own and starts from a copy of the real progress. Changes made in Ajustes are not copied, so qa is tested with the values of the files.

**72. One way to hold each way up (2026-12-23).** Asked for by Igor. Replaces the choice of side of 30 and parts of 56 and 57.
- The stick is always on the left and the buttons on the right. The choice of side is gone; a saved right side is ignored.
- A computer, whatever the shape of its window, follows the rule of a phone on its side.
- A phone on its side has only the stick, fixed (or invisible, chosen in the options; asked for by Igor), and the right half turns the camera in third person. A saved one hand or floating stick does not count there.
- Upright: one hand, or the stick, fixed or invisible (it appears where the thumb lands).
- One hand is seen from above only, so neither the setup nor the options offer a camera with it, and the third person with one thumb is gone.
- With one hand no button is on the glass: only the roll and the special, small and faint, in the corner (`oneHandOpacity`). A touch on the clock pauses; the full screen is in the pause.

**73. After the boss: survival, or the next map (2026-12-24).** Asked for by Igor. Replaces the question "leave or stay in the Formatação" after a boss.
- Normal, and the last map of the other difficulties: the clock goes back to zero and counts up. Only the strongest kinds of the map come (`kinds`), with more life, damage, speed, elites and minibosses each minute (`content/survival.json`). It has no end of its own.
  The portal opens again and is the way out: a card asks whether to win and end the run. In co-op everybody still standing must be at it, and one refusal counts for all until they come back.
- Desafio and Hardcore: with the bosses down, the objective met and the chest opened, the group leaves for the next map after `travelSeconds`, in which nobody is hurt. `nextMap` in `difficulties.json`.
  The heroes take everything: level, powers, modules, Bits, life. `TotalTime` goes on, so the enemies of the next map start as strong as the run is long; the clock, the objective, the portal and the Formatação start over. The fallen get up.
- A beaten map counts at once (`Simulation.Beaten`, `Profile.Secure`): closing the game or falling later does not take it back. The Chips are paid at the end of the run, for each map. A map beaten on the way, on a difficulty not open yet, opens it.
- Day turns into night in `nightSeconds`; the colours are the `night*` of `themes.json`, light enough to read the marks on the ground. Map 3, always at night, thunders instead (`thunderEvery`): far from the hero, behind everything, without damage. "Escuro/clarões" off leaves only the bolt and its sound.
- The night only changes colours, so it costs no frame rate; the bolt is a dozen sticks for less than half a second. The Formatação stays as it was before the boss.
- Rules in `Game.Core/Journey.cs` and `SurvivalSystem.cs`, drawing in `Game.Engine/Journey.cs`. "Vencer mapa" in the Teste panel and `--win` bring it at once.

**75. Quantity works on every power (2026-12-24).** Asked for by Igor: +1 turns one shot into two, and one straight attack into two, one each way. It is the `count` attribute that already existed, so there is still only one.
- Multitarefa now gives a whole +1 for each level instead of 0.34; epic and legendary cards give +2. New: +1 in the upload tower and the epic module Copiar e Colar. It always comes whole, and the card says how much.
- Cards, modules and towers stop at 5 (`quantityMax`) and are no longer offered there; what an evolution gives comes on top.
- Straight and thrown attacks share the circle evenly (2 are front and back). The firewall sends echoes, and only the last pushes. Zones and cache holes open on different enemies. The axe spins more, faster when there are many spins, so that more of
  them never means fewer attacks. The special gains one meteor, bolt, shot or leap for each point (`quantityUlt`); Nevasca and Singularidade have no number to raise.
- Measured with the autopilot on Normal, average of the six monsters: 50% of wins before (900 runs), 55% after (540 runs). Always picking quantity won 62%, always picking damage 56% (240 runs each, so the gap is within the margin). `quantityDamage` lowers what
  each extra attack hits for, if it proves too strong. With 300 enemies and 4 powers at level 20, +5 costs less than 0.1 ms for each step on a PC.

**QA only tools (2026-12-24).** Asked for by Igor. The page tells the build whether it is qa. There, every map and difficulty is open and Debug and Ajustes are offered.
In main neither is: the progress opens the maps, Opções > Outros is gone and changes kept from Ajustes are not applied (they stay stored). Saves are not marked by either.

**Version numbers (2026-12-24).** Asked for by Igor: semantic `vX.Y.Z`. `X.Y` is in `VERSION`; each new source in qa gets the next `Z`, shown there as `vX.Y.Z-qa`.
A release shows the same number without `-qa` in main, so main may skip numbers.

**74. Six events in 7:30, on top of the normal hordes (2026-12-24).** Asked for by Igor: a run lasts 7:30, and at 1:30, 2:30, 3:30, 4:30, 5:30 and 6:30 something new happens: a pack stuck together, a giant with spears, five in robes, a horde with two
two-headed brothers, a super horde with weak copies of all of them, and a young version of the boss. Each map has its own order, colours and powers.
- `content/waves.json` holds the events, `WaveSystem` runs them. The boss comes by itself at the end of the clock.
- They add to the normal hordes (2:00, 3:00, 5:00). The old scheduled minibosses are gone: a smaller, weaker one, the nano boss, comes with each normal horde.
- Every horde leaves a chest: normal ones on their nano boss, events on an elite the panel points to and on a miniboss. To make up for it the first levels ask for more XP (`xpEarly`).
- The minibosses are `captain`s in `enemies.json` with attacks in `bosses.json`, the same code as the bosses. They mark the floor one at a time, whoever waited the longest first, and a
  test checks that every blow can be walked out of 0.4 s late, on sand, without a roll. They attack only within reach and stop when the boss of the map arrives.
- All designs are our own; nothing is copied from the series that inspired them.
- Autopilot, 60 runs each, margin about 12, before and after, Normal: Brasito 32/55%, Nevi 73/83%, Zunzo 23/32%. Hardcore for Zunzo fell from 7 to about 4%: the XP of the first levels.

**76. Weight in the turns (2026-12-24).** Asked for by Igor: a small but noticeable delay, as in Dota, when the hero turns or changes direction.
- The body turns at `playerTurnSpeed` (half a turn in 0.24 s) and holds the walk back until it comes round: full speed up to `turnFreeAngle` off, `turnPace` of it from `turnStopAngle` on.
  A sharp turn costs about 0.16 s of walking and a gentle curve nothing. It is the same in every way of controlling and in both cameras. `turnPace` 1 takes it away.
- A roll never waits: it leaves at once to where the thumb points. Powers aim as before.
- It is part of the run, not of the drawing (`PlayerSystem.Walk`), so it is in the checksum and co-op guests foresee it.
- In the same request every hero walks 10% slower (`playerSpeed` 55.8 -> 50.2). The marked blows of the bosses warn 0.3 s longer (`boss*Warning`), so that each can still be walked out of, turn included, without a roll.

**77. Gear, simple video options, a covered first test and the objective in words (2026-12-24).** Asked for by Igor.
- A gear in the run pauses and opens the options, which stay over the run (`MenuOverRun`). With one hand it is the only other thing on the glass, as faint as the powers. Progress, saves and the developers' page are not offered there.
- The first rows there are the camera and, upright, the controls. One hand is still seen from above only, so choosing the third person brings the stick.
- On its side and on a computer, the stick that nobody chose follows the camera: invisible from above, fixed from behind (`wideFree*` in `controls.json`, `WideStick` in the save).
- Vídeo has only quality, most FPS, show FPS, full screen at the start and "Usar o vídeo ideal". Everything else is under "Avançado".
- Full screen at the start is off by default and comes with the first touch, because browsers refuse it before one.
- The test of the first opening is unchanged, but pictures of the game hide it. They are drawn after the frame was timed, and the chip finishes them before the next one starts, so they weigh nothing in what is measured. No page with the result comes after it.
- The objective is written when choosing the map, at the start of the run, when it changes, and in the pause. Whoever changes how a run ends changes `GoalBefore` and `Goal` in `Goal.cs`.

**78. Seed only while testing, a fainter gear, the stick away from the corner (2026-12-24).** Asked for by Igor.
- The game everybody plays no longer offers a seed to choose (`Platform.DevTools`, so qa and desktop keep it) and draws a new one for each run, or every run would be the same map until the page reloads.
- The options of a run show its seed, very faint (`seedOpacity` in `graphics.json`).
- The gear is `gearOpacity` (0.8) solid with any controls, box included.
- The fixed stick sits `stickMargin` (`controls.json`) further from the corner; the buttons stay.

**79. Less ground in the way, stronger weapons (2026-12-24).** Asked for by Igor: ivy, live floor and walls are all in the files, and then halved.
- `maps.json` has, for each map, how many and how large: `cableRuns`, `wallMin`, `wallMax`, `shockPatches`, `shockSize`, `sandPatches`, `sandSize`. Ivy 90 of 4x4 -> 45 of 2x2, puddles 40 of 2x2 -> 20 of 1x1,
  walls 130/70/90 -> 65/35/45. Walls keep their length: only their number was to change. The copies of two of these in `world.json`, which nothing read, are gone.
- What the floor does comes in ticks (`world.json`). Ivy takes hold every `sandTick` (1 s) and each hold lasts `sandSlowSeconds` (1 s), even outside: the same for heroes and enemies (`Mire`). It takes 20% of the speed, half of before.
  Live floor shocks every `shockTick` (1 s) for 2, half of before; a shock that would fall in the safety after another blow waits for it to end.
- Every power hits 10% harder at level 1 (`damage`); what each level adds is the same.
- Until half of the clock of each map (`newPowerBoostUntil`), each card of a level is a new power 20% more often (`newPowerBoost`), not merely heavier in the draw.
- With fewer walls the scene that tries the graphics shows fewer blows, so its hero has 6 powers instead of 5 (`trialPowers`).
- Autopilot on Normal, 240 runs for each map, margin about 6, before and after: map 1 71/77% of wins, map 2 62/69%.

**80. Faster tests (2026-12-24).** Approved by Igor. Before, publishing to qa took 24 to 27 minutes, 21 to 23 of them in the screen tests.
- Tests run in Release, like the game that is published. It cuts the rules to about a third; the screens gain little, since most of their time is drawing without a graphics card.
- The common list of window sizes went from 12 to 6: 720x1280, 1080x2340, 1536x2048, 1334x750, 2340x1080, 3440x1440. A cut that only shows at another size would be missed.
- The screen tests are split into 4 groups by `[Trait("Group", ...)]`, balanced by measured time. `rest` is whatever has no group, so a new test always runs.
- `pages.yml` gives each group a machine; a failure does not stop the other groups, but nothing is published. `tools/test.sh` runs them all at once on one machine (about 3 GB of memory at the peak).
  One drawing thread for each group (`LP_NUM_THREADS=1`) was tried and was slower.

**81. Two currencies: Ouro and Fichas (2026-12-27).** Asked for by Igor, to bring people back to play again.
- Ouro ($) is kept between runs and spent in the shop: little, at most 20 for a run (`economy.json`), plus what achievements pay, at the moment they are completed. Fichas (¢) live and die with the run.
- A defeat pays up to 3, a win on Normal about 8 to 12; Desafio and Hardcore multiply it (`difficulties.json`, `chips`), still under the cap.
- Prices and mission rewards went down ten times, and so did a saved balance (rounded up). Recarregar, Pular and Excluir left the shop, and who had paid got it back.
- Inside the code and the files the old names stay (`Bits`, `chips`): renaming them would lose kept changes of Ajustes.
- Characters, weapons, tomes, skins and hats to buy with Ouro are left for 1.0.0.

**82. Version 0.2.0: bosses that last, the end of the clock, survival that runs away (2026-12-27).** Asked for by Igor. It replaces what 73 says about the boss coming by itself, Formatação while a boss lives, and survival growing by the minute.
- Life of a boss = base × moment × difficulty × trip × players × Torre Pirata (`finale.json`). The moment goes from 60 (called at 0:00) to 100 (at 7:30), a step every 30 s, and is fixed when the boss is called.
  Difficulty is `bossHp` in `difficulties.json` (1 / 1.25 / 1.5). The +24% a minute, the map's `enemyHp` and the old `bossHp` no longer count for bosses. Compressão takes a fifth of what it took from bosses and minibosses.
- At 7:30 with no boss called: the inner walls fall, the boss comes with 25% more life and every miniboss of the map (10), and survival starts. With a boss called or here: survival only. With a boss already beaten: nothing changes,
  so Formatação only remains for whoever beat the boss and owes the objective.
- Survival: every 30 s (n of them) life, damage and speed are start × (1 + n / curve)³ (`survival.json`); speed stops at 2.5.
- The next map is always played with the numbers of the easiest difficulty for the enemies (life, damage, speed, how many, which boss); the objective and the Ouro stay those of the difficulty chosen.
  The clock of strength starts over, and the trip multiplies life and damage over 4 minutes (first trip 60 → 6 and 14 → 2, second 200 → 20 and 25 → 4); bosses have 30× life after one trip and 400× after two.
  Autopilot, 192 runs: the boss falls in 20 to 60 s on maps 2 and 3 (about a minute or two on map 1), and 70% or more of who arrives reaches 7:00.
- A blow that hurts throws the hero 16 px back (never through walls) and leaves whoever gave it 95% slower for 0.25 s, picking up over 0.25 s more; minibosses and bosses get half the slow (`combat.json`).
- Luck piles up, unseen and per player (`cards.json`): epic and legendary cards, weapons on offer and epic modules in chests cannot stay away forever.
- From 2:00 the common enemies come in styles drawn by the seed (mix, from the sides, bursts, plain), 30 to 50 s each, never the same twice; as many a minute as before (`balance.json`).
- Camera 25% further out, enemies appear further away; thinner outlines and the map inked in its own colours; each map's skeleton has its colour; new names for bosses, minibosses and the nano bosses of the hordes.
- Progress saved before 0.2.0 (money, shop, achievements, what was opened) starts over; options stay. The device keeps a copy of the old save (`…-antes-020` in the browser). The qa page resets only its own copy.

**83. Controllers, keys and vibration (2026-12-27).** Asked for by Igor.
- Roll: Q, right click, a tap of Space / the two buttons below and on the right. Ult: R, left click, Space held for `holdForUlt` / the two on the left and above. C or the right stick pressed changes the camera, Esc, P or Start pauses.
  Before, the left click rolled, E and Q cast, and the arrows turned the camera. The map is by place, and the names shown are those of the controller (Xbox, PlayStation, Nintendo; unknown ones use Xbox's).
- The device used last rules. By touch nothing changed. With keys, the stick and the buttons show their keys until each is used in the run; with a controller the stick never shows. Then two small icons stay in the corner.
  The pointer disappears with a controller and comes back with the mouse or a touch. A controller lost in the run pauses it, except in co-op.
- Loose, a left click casts only in the view from above and outside the panel; from behind it is what starts holding the mouse.
- The highlight of the menus lives in `Ui`: it walks through whatever the last frame offered to touch, so no screen has code of its own. B does not skip a level up, since it also rolls.
- Five vibrations, four levels, phone and controller apart. Browsers choose only the time on a phone, so there a weaker pulse is a shorter one. iPhones do not vibrate.
- SDL3 (`ppy.SDL3-CS`, approved by Igor) reads the controllers of the desktop build: raylib's own window library has no vibration and stops at 4. The page gets no new library: it uses the browser's Gamepad API, up to 8.
- The adaptive triggers of the DualSense were left out for now.

**84. Simpler limits of FPS and automatic graphics (2026-12-28).** Asked for by Igor. It replaces the list of limits in 63.
- The choices are unlimited, dynamic (the most the screen shows), 120, 60, 40 and 30. The automatic setup gives 120 to a computer and 60 to a phone.
- The automatic graphics never go above 67% of the size on a phone; a computer may go above it. They still guarantee 30 FPS or more.

**85. The end of a run and a beaten map (2026-12-28).** Asked for by Igor. The scenes of defeat and of a beaten map wait for "Continuar", and effects and music have volumes of their own.

**86. The portal and the trail to it (2026-12-28).** Asked for by Igor. The portal is red, cracked and 50% bigger. One red ribbon of light at 50% leads to it, and to the boss; near it there are three, entwined. It is drawn under the enemies.

**87. Clear upgrades, Dificuldade, and trades instead of gifts (2026-12-28).** Asked for by Igor.
- A card names from one to three attributes, each with what it is now and what it becomes. The rarities are Comum, Semi-raro, Raro, Épico and Lendário.
- Corrupção became Dificuldade: it raises everything about the enemies (speed a fifth as much) and the XP equally, and never how many come.
- Quantity never hits the same enemy twice in one attack. Glub starts with the Bumerangue de Bits.
- Every tower and person that gives something also takes something, in red on the card; what a trade takes stays on the hero. A Greek statue, one for each map, stands where the Upload towers were.
  The shady seller shows three things and sells one, for Fichas (`deals.json`).
- Ouro is drawn as a gold coin and Fichas as a purple crystal, never as a letter (the signs stay in `strings.json`, and the panel draws them).
- Every event but the boss of the map says "Um desafio está surgindo!".
- Autopilot, 36 to 48 runs for each map and difficulty, before and after (Normal, Desafio, Hardcore): map 1 64/47/31% and 60/50/35%, map 2 39/33/25% and 46/27/42%, map 3 47/33/22% and 40/29/19%.
  The fight with the boss lasts about a third longer, since quantity no longer piles up on it. A fifth less life for the bosses was tried and did not shorten it, so their life stays.

**88. Enemies without a queue, the light way (2026-12-28).** Approved by Igor as "Plano 4". Each enemy keeps a lane of its own, up to `enemyLane` px to the side, and is pushed by its neighbours (`enemySeparation`, `enemySpace`).
Where it goes is looked at again only every `enemyLookSteps` steps, taking turns, and it walks straight when it sees the hero. Packs that must stay together (`Tight`) walk as before.

**89. A clean screen, the middle one lit, and vibrations that go on (2026-12-28).** Asked for by Igor. It replaces, in 83, the help that left as it was used and the count of vibrations.
- With a controller or keys there are only small icons of the powers in the corner (`cornerIcon*` in `controls.json`), from the first second. The names of the keys are in Opções > Teclas e botões. Touch did not change.
- Choices open with the middle one lit, or the first of the two in the middle. The 0.35 s in which nothing is taken stay.
- `Vibrator` plays one vibration in front, the stronger never cut by a weaker (`VibrationDef.Used` is the order), and may keep one behind that grows: a tower being charged, a boss being called. The one behind is set again at every frame of play,
  so a pause, a card or a hidden tab ends it. Nothing cuts the fall of a boss.
- The beat of the boss fight follows the bass drum of the tune: `beats_*.json`, written by `tools/SoundGen` from the same score (`-- beats` writes only them), against the position that the sound itself tells (`ISpeaker.PositionOf`). With no music there is no beat.
- A phone in a browser only chooses the time, so there what grows is made of pulses, longer and closer together.

**90. A wave in the ground, a pit, bosses made of boxes, and a pause in lines (2026-12-28).** Asked for by Igor as "Plano 5". It replaces the look of the portal and the trail in 86, and the touching circle in 67.
- The way to the portal or the boss is a wave of light that now and then runs in the floor. Without height and without dither: almost nothing far away, wider and stronger near (`trail*` in `graphics.json`).
- The portal is a pit in the floor, another one in each map.
- A boss, its young one and the three giants are three to five boxes (`boxes` in `bosses.json`, 90% of the model), which turn with the body but do not follow its animation, so that every phone in a co-op run agrees.
  Powers, ultimates and touching use the same boxes (`Body`), and a blow over two of them counts once. Everybody else stays one circle. Left out: the ring of ice of Behemoth and the javelins of the giants, which are not body.
  A charge warns for longer the wider the boss is (`bossChargeNotice`, `bossChargeWalk`), and the marked blows of Esfinge reach 5% farther, so that none is smaller than the body. "Ver hitbox", in the test panel, outlines it all.
- Autopilot, 864 runs before and 864 after, every hero, map and difficulty: 39% and 38% of wins, 193 s and 198 s of fight. The margin is about 5 points, so life and damage stay.
- The pause shows each power, protocol and module on lines of its own; equal modules pile up, and what does not fit goes to another page.

**91. Balloons, waves at one pace, and one thread (2026-12-28).** Asked for by Igor.
- What a person or the seller says is a small white balloon, as in a comic, with a tail at the head and no name (`balloonWidth` in `graphics.json`). The box with a border took too much of a phone.
- The waves of 90 jumped, because they were counted from the end of a way that is found again five times a second. Now a mark on the ground carries them on, so they keep their pace however the hero walks.
  They are a strip of 62 triangles (`WaveStrip`) and no longer part of the shader of the ground: drawn by a CPU, on the weakest graphics, a frame takes 23.1 ms with and without them (0.3% apart).
- The rules and the drawing stay in one thread, on every platform. Measured on 4 cores with 523 bodies: 0.1 ms for a step of the rules and 0.9 ms for a whole frame before the graphics chip, out of 16.7. More threads would save less than 1 ms and could break co-op, which needs every phone to
  count the same. On desktop the sound already has a thread of its own (raylib), and in the browser too (68). If a real PC ever shows a large CPU in the test figures, the first step is posing the bodies in parallel, then the rules one frame ahead of the drawing.
**92. Nintendo Switch homebrew build (2026-12-27).** Asked for by Igor; reviewed and in `qa` since 2026-12-28.
- `src/Game.Switch` is a separate entry for a modded Switch 1. Only a build with `-p:SwitchBuild=true` targets `net9.0`; PC and web stay on `net10.0`.
  It uses the open-source `raylib-nx`, `NroForge` and the Mono runtime from `mono-nx` already bundled by NroForge; no Nintendo SDK, keys or firmware.
- The `.nro` is single-file: `assets/` and `content/` are embedded in its ROMFS and copied to `sdmc:/switch/monstro-de-dados-2/` on the first launch and whenever a file of a new build differs, even by one digit.
  `Platform` gained `HasClipboard`, `ShowsFps` and `RefreshRate`; the Switch hides copy/paste, always shows FPS and uses OpenGL ES 2 shaders (`#version 100`).
- The screen mode is read once at startup (1280×720 handheld, 1920×1080 TV); the touch screen feeds pointer events and controllers use the same `Platform.ReadPads` path as PC/web.
  Logs go to `UserData/switch.log` and `UserData/mono-aot.log`; the NroForge runner patch lives in `tools/switch/`.

**93. Vários núcleos para poses e empurrão (2026-12-29).** Asked for by Igor; it replaces the "one thread" part of 91. Only the visual poses and the enemy push leave the main thread; simulation order, dice rolls, damage, deaths, spawns, particles, sound and OpenGL stay on it.
- `Workers` in `Game.Core` is one group owned by `GameApp` and handed to `Simulation`, `LoadScene`, `CoopSession` and `Stage`; everything else gets `Workers.None` (1 thread, no OS thread). Browser always uses 1 thread. A `For` inside another throws; the first error is kept and thrown on the main thread after every slice; `Dispose` is safe twice. Slices are 64 enemies and 32 poses; below 400 enemies or 200 poses the work stays on the main thread. The main thread spins very briefly and then really sleeps (Switch workers have lower priority than the main thread).
- `Stage.Add` only lists bodies and reserves their places in each `MeshBatch` when there are workers; `Stage.Finish` computes the poses on the workers and writes the matrices into those places; `Stage.Render` calls `Finish`, and the stress test calls it in the no-OpenGL path too. With 1 thread the old direct path is kept, with no queue or extra copy. Positions and order are today's, so the picture is byte-for-byte the same.
- `EnemySystem.Run` copies every enemy's position and search radius at the start (after `UltSystem.Cast`, never inside `GridSystem`), the workers read only the finished grid and write `_push[i]`, and the loop reads `_push[i]` at the same enemy index, including skipped enemies. Full enemy state and Checksum match 1 to 8 threads, with slices in shuffled order, at 300 and 1,000 enemies in `Game.Core.Tests`; co-op stays equal because browser has 1 thread and every device computes each item independently.
- Settings precedence: `--threads N` (measurements), then the player's choice in Vídeo avançado (Automático / Desligado, kept in `Profile`), then `threads` in `graphics.json` (0 automatic, 1 off, 2 to 8 fixed). Automatic on PC: logical cores minus one, from 1 to 4 total threads; Switch: off by default until measured on the console, then up to 3 total threads (the allowed core mask limits it); browser: 1. `threadsMinPoses` and `threadsMinEnemies` are in `graphics.json`, with comments, so Ajustes shows them.
- Stress accepts `--stress-steps N` (with `--stress-warmup-steps`, default 120) so each pass plays the same steps and prints the same Checksum. On the Switch, `UserData/stress.txt` (`enemies steps threads [warmupSteps]`) runs the stress scene, writes `UserData/stress-report.txt` with allowed cores, each worker's first core and the report, and removes the request. A build exposes `svcGetInfo` and `svcGetCurrentProcessorNumber` through the NroForge shim.
- Measured on the Linux work server (16 logical cores; another session was using the machine), Release, no OpenGL, 1,000 enemies, 900 fixed steps, median of 5 alternating passes: before 1.71 ms/frame (p95 3.35); 1 thread 1.69 ms (p95 3.33); 4 threads pose only 1.54 ms (p95 2.54), push only 1.52 ms (p95 2.93), both 1.50 ms (p95 2.72). At 300 enemies: before 1.25 ms, both 1.21 ms (not slower). The proposal of 15% average per piece was just below on this server (pose 8.9%, push 10.1%, both 11.2%; p95 pose 23.7% and both 18.3%); PC stays automatic for QA test, Switch stays off until measured. The full-state and Checksum tests passed; co-op stays on 1 thread in the browser.

**94. Afinidade de CPU como experimento (2026-12-29).** Asked for by Igor: an optional flag that pins the main thread by itself on one physical core and spreads workers one per other physical core, instead of leaving placement to the OS.
- Feature flag: `threadsPinCores` in `graphics.json` (false by default, commented so Ajustes shows it) and `--pin-cores` on desktop as a measurement override. Browser and Switch keep today's scheduling (no behavior change); Linux and Windows implement it in `OsCpuAffinity`. The Linux side reads the process CPU mask (`sched_getaffinity`) and the sibling pairs in `/sys/devices/system/cpu/*/topology/thread_siblings_list`, honoring `taskset`/containers; Windows reads `GetLogicalProcessorInformationEx` and uses `SetThreadGroupAffinity`. Pin failures are ignored, and the stress report prints the topology, planned CPUs and workers' observed CPUs.
- `CpuPlacement` picks the main thread on the first logical CPU of the first physical core; workers take the first logical CPU of every other physical core, then their other logical CPUs, and only at the end the siblings of the main core; requests beyond the usable logical CPUs are capped. With the flag on, automatic total threads is `min(4, physical cores)`; with it off, the old automatic `Clamp(logical - 1, 1, 4)` and the old scheduling stay unchanged. Thus 2/2 changes from 1 to 2, 2/4 from 3 to 2, 4/4 from 3 to 4, and the 4/8, 6/6, 6/12, 8/8 and 8/16 cases stay at 4.
- Planner tests cover the requested topologies (2/2, 2/4, 4/4, 4/8, 6/6, 6/12, 8/8, 8/16), forced counts up to all logical CPUs, the Linux CPU list parser and the pin callback; worker, full-state and Checksum equality stay green.
- Measured on the same Linux server (8 physical/16 logical, no OpenGL, 1,000 enemies, 900 fixed steps, medians of 5 alternating passes; each topology simulated with `taskset` over subsets of the real sibling pairs): all Checksums matched and every planned worker CPU was observed. Comparing pin vs OS at the same thread count, the average across 16 scenarios was +1.0% (median frame) and -3.4% on p95; results were mixed and inside the noise. A 15-pass focus gave: 8/16 1,000 enemies 1.45 -> 1.41 ms (+2.8% median, +2.2% mean, p95 2.21 -> 2.33), 8/16 300 enemies neutral (1.31 -> 1.30 median; mean -1.5%), 4/8 1,000 enemies 1.47 -> 1.38 ms (+6.1% median, 11 of 15 passes better). The auto-policy change was mixed too: 2/2 (1 -> 2 threads) +10.3%, 2/4 (3 -> 2) -5.6%, 4/4 (3 -> 4) -0.7%.
- Decision: keep affinity off by default; when off, the OS scheduling and old automatic thread count are untouched. The flag is there to test on a particular device, and the 8/16 PC case did not show a consistent gain worth enabling. Switch has no SMT and stays under the system scheduler; web stays on one thread.

**95. Switch icon and loading splash (2026-12-29).** Asked for by Igor; both come from the start screen (`assets/switch/icon.jpg`, a 256×256 JPEG of Brasito, and `assets/switch/splash.png`, 1920×1080 with the logo and Brasito, no buttons).
- NroForge now accepts an optional `icon` in the profile (path relative to the profile file), copies it to the runner and only passes `NO_ICON=1` when there is no icon; `game.nroforge.json` and `diagnostic.nroforge.json` point to `assets/switch/icon.jpg`, so `elf2nro` embeds the NACP icon shown by hbmenu. The change lives in `tools/switch/patches/nroforge.patch`.
- `Game.Switch` embeds `assets/switch/splash.png` as a resource (`splash.png`). Right after `Raylib.InitWindow`, and before `EmbeddedContent.Ensure()` and `GameApp`, `Program.Main` calls `Splash.Show()` when there is no stress request: it draws the picture full screen (aspect preserved) and swaps it, so it stays visible while the first launch copies files and while later launches load the game. The texture is released once the game and audio are ready. A failed load is logged and the game continues without it. Stress runs skip the splash so measurements keep their timings. There is no extra minimum display time; the splash leaves when the first game frame is drawn.

**96. Switch uses workers from the first enemy (2026-12-29).** Asked for by Igor after seeing the console stay at 99% on one core even with few enemies. On Switch automatic threading is now on by default, and the minimums are zero there (`Platform.ThreadsMinPoses`/`ThreadsMinEnemies` overrides return 0 from `SwitchPlatform`), so the poses and the enemy push go to the workers from the first work. This replaces the "off on the Switch until measured" part of 93. PC and web keep the values from `graphics.json` (`threadsMinPoses = 200`, `threadsMinEnemies = 400`) and the old defaults; the browser still uses one thread. Tests cover the push with a zero minimum at 40 and 300 enemies and allocation per step with workers actually active.

**97. Switch core mask query (2026-12-29).** `svcGetInfo(InfoType_CoreMask)` expects a process handle (`CUR_PROCESS_HANDLE = 0xFFFF8001`), not `INVALID_HANDLE` (0); the wrong handle made the query fail, `AllowedCoreCount` fell back to 1, and the game created only the main thread even after decision 96. Both the platform and the stress/core report now share `SwitchPlatform.AllowedCores()` with the right handle, and a failed query is written to `switch.log`.

**98. Switch QA build (2026-12-29).** Asked for by Igor: `make switch-qa` (or `SWITCH_QA=1 tools/switch/build.sh`) builds `monstro-de-dados-2-qa.nro` in Release with `-p:SwitchQa=true`, which defines `SWITCH_QA`. `SwitchPlatform` then sets `AllMapsOpen` and `DevTools` (Debug and Ajustes offered, like the QA web page), and `SwitchLog.AppId` is `monstro-de-dados-2-qa`, so its SD folder `/switch/monstro-de-dados-2-qa/` keeps its own assets, save and logs apart from the normal game. The release NRO is unchanged.

**99. Switch pins the main thread to core 0 and the workers to cores 1 and 2 (2026-12-29).** Asked for by Igor after seeing the threads move between the console's cores. `SwitchAffinity` implements `ICpuAffinity` with `svcSetThreadCoreMask(CUR_THREAD_HANDLE, core, 1 << core)`; its topology treats each allowed core from `SwitchPlatform.AllowedCores()` as a physical core, so the existing placement gives the main thread core 0 and the two workers cores 1 and 2 (or fewer if fewer threads are chosen). `Platform.PinCoresByDefault` is true on Switch, so this is on without `--pin-cores` or `threadsPinCores`; PC and web keep their old defaults. The NroForge shim now also resolves `svcSetThreadCoreMask`, and failures are logged in `switch.log`.

**100. One version for every build (2026-12-29).** Asked for by Igor after the Switch NACP still showed 0.3.0 while the web page showed the source version. `tools/version.sh` computes `vX.Y.Z` (and `vX.Y.Z-qa` for QA) with the same source hash and `gh-pages` `versions.txt` as `tools/publish-pages.sh`, using the next Z when the source is not published yet. The Makefile passes that version to the web, Windows and Linux publishes and stamps the local web `data-version`; `tools/switch/build.sh` writes the same version into the NroForge profiles (NACP) and into `BuildVersion.cs`, which `switch.log` prints at startup. The current source reports `v0.3.4` / `v0.3.4-qa`.

**101. Commit suffix on every version (2026-12-29).** Asked for by Igor to be sure a build was updated: `tools/version.sh` and `tools/publish-pages.sh` append the first 5 characters of the source commit at the end, giving `v0.3.4-abc12` on release and `v0.3.4-qa-abc12` on QA. The web `data-version`, Windows/Linux `InformationalVersion`, and Switch `BuildVersion.cs`/`switch.log` use the full string; the Switch NACP stores the same string without the leading `v` to stay within its 15-character limit. The numeric assembly `Version` stays `X.Y.Z`. New `versions.txt` entries record the 5-character commit; older 7-character entries use their first 5 when stamped.

**102. Version label on native screens (2026-12-29).** Asked for by Igor after seeing the Windows build without the bottom label the web page has. `Game.Engine.BuildStamp` reads the assembly's `InformationalVersion` (already stamped by the Makefile/Switch build as `vX.Y.Z-commit5` or `vX.Y.Z-qa-commit5`), and `DrawVersion` draws it at the bottom centre of every native screen (not in the browser, which keeps the HTML `data-version` label; not in `--bare` pictures or stress). `switch.log` prints the same value.

**103. Desktop QA builds (2026-12-29).** Asked for by Igor: `make windows-qa` and `make linux-qa` publish the desktop game with `-p:DesktopQa=true` to `artifacts/{windows,linux}/qa/app` and a `-qa.zip`; the `DESKTOP_QA` constant makes `DesktopPlatform.AllMapsOpen` true (every map and difficulty open), while the desktop keeps its existing Debug and Ajustes available in both builds. `make windows` and `make linux` stay as before. From source, `dotnet run -c Release -p:DesktopQa=true --project src/Game.Desktop` does the same.

**104. A signal left behind in `Workers` (2026-12-29).** Found while evaluating this branch. The last worker counts itself out and only then sets `_done`; the main thread could leave on the count alone, and when the system held the worker up between the two, its late signal ended the wait of the next round, which returned with slices still running. The main thread now always waits for the signal. It costs nothing measurable (about 0.15 ms for a frame's worth of rounds, before and after). `WorkersTests.RoundsInARowNeverReturnEarly` holds the worker up on purpose and fails on the old code.

**105. The whole walk of plain enemies in the workers (2026-12-29).** Asked for by Igor: the Switch had core 0 full, cores 1 and 2 at 20% and 15 to 20 FPS, and at that rate each frame plays 3 or 4 rule steps, almost all of it enemies. `EnemySystem.Swarm` works out push, way and collision of each enemy in slices, ahead of the loop that keeps the order; the loop accepts the result when nothing it looked at has changed (the hero, the knock, the freeze) and otherwise restores the enemy and plays it as before. Enemies with their own behaviour (shooters, chargers, thieves, bosses) only get the push. The state stays bit for bit the same with any number of threads. The push sums over the laid out cells of the grid (`SpatialGrid.Push`), which also helps with one thread.

**106. Enemies are dressed for drawing in the workers (2026-12-29).** The main thread only decides who is seen, picks the model and reserves the places; pose, colour and matrices of each enemy come from `GameApp.Horde` in the same round as the bones. Animations are found by number (`Motion`) and no longer by name. Same pictures, pixel by pixel.

**107. Rules beside the drawing, one frame later (2026-12-29).** Approved by Igor with its price, one frame of delay. While the main thread sends a frame to the graphics card, a worker plays the steps of the next one (`GameApp.Ahead`, `Workers.Start`/`Join`); whoever asks for the run on the main thread waits first, and helps with the loops meanwhile. `threadsAhead` in `graphics.json`: 0 automatic (on only on the Switch), 1 off, 2 on. A PC has time to spare and would only get the delay; the browser and co-op never do it. The run is the same, step by step, whichever way it is played.
- `--stress-rules N` plays N steps in each frame, as a slow device does, and `--beside on|off` forces the overlap; `stress.txt` on the Switch takes both as its fifth and sixth numbers.
- Measured on Mono, the Switch's runtime (JIT on a 4-core server, not the console's AOT), 3 steps in each frame, draw calls left out, mean of the frame, median of 3 passes: 1,000 enemies 30.5 ms with one thread, 18.9 with this branch before 104 to 107, 13.5 after; 300 enemies 10.0, 9.6 and 6.3. Real graphics driver and console still to be measured.

**108. Stress without process CPU time where the platform has none (2026-12-29).** On the Switch the stress mode closed as soon as the warm-up ended, with `System.PlatformNotSupportedException: System.Diagnostics.Process is not supported on this platform` in `switch.log`. `Stress.cs` now asks for the process CPU time only where the platform supports it and writes `CPU do processo: indisponivel` in the report otherwise; every other measurement is unchanged. Found on a QA run (`v0.3.4-qa-94275`) with `stress.txt` = `100 300 3 60 1`.

**109. The rotation of the drawing made here (2026-12-29).** The Switch stress report measured `Matrix4x4.CreateFromYawPitchRoll` at 50,098 ns and 4,352 bytes allocated per call. It is the .NET one that builds a quaternion with `Vector3.SinCos`/`Vector128.SinCos`; on the console's Mono that vector routine takes the slow path and allocates. It was called about 614 times in each frame of the stress scene (bones, particles, effects, structures, shots), which explains the 2.67 MB and the GC every frame. `Game.Engine.Rotation.YawPitchRoll` does the same quaternion and matrix with scalar `MathF.SinCos` and plain `float`s, and every drawing place uses it on every platform, so the picture is the same on all. On the PC, same stress: the own call took 10.8 ns, `DrawWorld` 0.69 to 0.33 ms, `Stage.Finish` 0.15 to 0.07 ms, screenshots identical pixel by pixel and the same Checksum; `EngineMathTests.Our_turn_matches_the_library_one` keeps the two matrices within 1e-5. On the Switch, same stress: 22.9 to 102.5 FPS, frame 41.57 to 9.73 ms, `DrawWorld` 26.27 to 2.76 ms, `Stage.Finish` 12.46 to 0.42 ms, allocation 2,671,870 to 4,759 B per frame, GC 299 to 0 in 300 frames, own call 180 ns and 0 bytes.

**110. Rules beside the drawing off by default, and no setting (2026-12-29).** After 109 the rules cost about 0.6 ms per frame on the Switch, and with the drawing fixed the overlap hides nothing: the same Switch stress with the overlap off gave 104.9 FPS against 102.5, p95 16.67 against 16.66 ms, without the one frame of input delay. On the PC the overlap also did not help: with rendering the frame stayed at 15.44 against 15.48 ms, and with `--stress-no-gl` it was slower with the overlap (0.87 against 0.78 ms), from waking the worker. The browser is single-threaded and co-op never used it. `threadsAhead` is gone from `content/graphics.json`, `Graphics.ThreadsAhead` and `Platform.PlaysAheadByDefault` are gone, and `GameApp.PlaysAhead` is off unless a measurement forces it (`--beside on`, or the sixth number of `stress.txt`); the code stays for tests and future measurements.

**111. Pixel letters from one picture (2026-12-29).** Igor saw qa slower than main in the browser. Each letter was drawn as 10 to 20 rectangles, twice, and in the browser every raylib call is interpreted (the AOT compiler cannot take `Raylib-cs.dll`), so texts, damage numbers and life numbers cost more than the old TTF. `PixelSheet` paints all letters once into a small texture and each is one quad again; the marks of a life bar are one piece, and boxes and bars take their white from the same texture, so raylib sends them together with the letters. Same pictures, pixel by pixel. Published build in Chrome, phone upright, 200 s into a run with the bosses, time of the page per frame (on a server, without the graphics chip): main 3.3 ms, qa 4.1, now 3.3. Never draw letters or drawings of the panel pixel by pixel.

**112. Six fonts to choose from, Audiowide by default (2026-12-29).** Igor found the blocky 16-bit font ugly and asked for the 32-bit, PlayStation feel; replaces the letters of 111 and keeps its rule, that a font never costs performance. Opções > Outros has a button that goes through Audiowide (default), Audiowide pixel (the same file, painted 13 pixels high with hard edges when the game loads), Oxanium, Russo One, Tektur and Lilita One; the choice is kept in the profile. Outros is only offered in qa and on the desktop, so main plays with the default.
- `GlyphSheet` paints outline, shadow and shading of each letter into one texture, once for each screen scale, and a letter is one quad. Marks, boxes and bars take their white from it too.
- Digits share one width, so numbers do not dance. Numbers in the cards, and labels of buttons, are written smaller where a font is too wide for the place.
- All five are under the SIL Open Font License (`assets/fonts/OFL-*.txt`). Oxanium and Tektur are one weight cut out of the variable fonts.

**113. One player choosing no longer stops the others (2026-12-30).** Co-op choices live on each player (`Decision`, `DecisionAge`, `DecisionSafety`, `DecisionVoted/Vote`); the world only stops when every player still standing is choosing, and the choice timers keep running in 60 Hz steps. A choosing player is frozen, cannot be targeted or hurt, and gets `decisionSafetySeconds` of protection after closing the card. A timeout picks leave/stay when offered, else the first affordable card. The portal is a group decision: every standing player gets the same cards and all must be at the portal to open it; unanimity applies the option, otherwise no-change wins. Solo keeps the old pause without a timer. `RulesVersion` identifies rule changes in the handshake. `Simulation.StepAll` always starts with player 0 in use, so rules never depend on which device/player is local.

**114. Eight seats, several people per connection, local room without network (2026-12-30).** `CoopSession.MaxPlayers = 8`; a device owns contiguous seats (local seats first on the host, then one block per remote device). Messages carry every local seat's inputs in one packet, commands include their player slot and are accepted only from the owner, and reconnect restores all seats of a device. A new `LocalTransport` opens a room without a network; local co-op uses the same session path. The guest accepts out-of-order frame packets into an early buffer.

**115. Invitations, approval and version parity (2026-12-30).** Links are `?sala=CODE#secret` (the secret is sent only inside the encrypted data channel) and old `#sala-CODE` links still work. Typed codes and old links enter a host approval queue; the host accepts/rejects requests and can kick a device (its seat goes to the autopilot and the device is blocked from the room). QR codes come from a small own encoder (`Game.Core.Net.Qr`, byte mode, ECC M, versions 1-10). Handshake compatibility is protocol + channel (qa/main) + rules fingerprint (`ContentStore.RulesFingerprint`, content files + `Simulation.RulesVersion`), so different builds of the same rules interoperate; newer/older versions are reported, with an Update action that remembers the room through reload. `version.json` is written by the publisher, and QA and production use different channels so they cannot meet.

**116. Local co-op rules on a shared screen (2026-12-30).** `Simulation.Screens` groups seats by device. `TeamSystem` keeps active players within `teamMaxDistance` of their previous group centre; choosing/downed players are carried by the edge without damage. `TeamSpawnBlocked` keeps spawns outside `teamSpawnClear` of a shared group. Eight player colours plus a number 1-8 are shown on characters, HUD bars/names and cards. Controllers claim local seats in the room, a lost controller switches its seat to the autopilot and pressing a button takes it back; host local seats work in mixed online rooms too. The shared camera frames the local screen's group and stays top-down.

**117. Configurable send rate and data readout (2026-12-30).** `network.json` has `hostRateDirect`, `hostRateRelay`, `guestRateDirect` and `guestRateRelay` (packets per second; defaults keep the old 30/60 send rates). The simulation still runs at 60 Hz in lockstep; pending inputs are batched and overflow keeps button presses through `Wire.Merge`. Debug (`netUsage` in HUD) shows bytes sent/received per player.

**118. Deterministic maths in Game.Core (2026-12-30).** `DetMath` replaces `MathF`/`Vector2` transcendental, rounding and vector length helpers in the rules with own IEEE basic-operation polynomials and Newton methods; a test compares them with the library on sample values. Cross-runtime checksum comparison on real browser/Mono/Switch builds remains to be run.

**119. TURN credential endpoint (2026-12-30).** `functions/turn.js` issues short-lived Cloudflare Realtime TURN credentials from `TURN_KEY_ID`/`TURN_KEY_SECRET`; details in `docs/TURN.md`. Client wiring waits for the hosting migration and the endpoint URL in `network.json`.

**120. What is still open in the co-op branch (2026-12-30).** Split screen for exactly two local players, local card panels for seats after the first, guest-side multi-seat joining (4+4), native WebRTC/update paths, Switch controller investigation/local/online, real-device performance and all work packages 5, 7, 9 native builds, 10, 11 remain to finish or measure. Open decisions from the brief are implemented with the recommended choices until Igor answers otherwise.

**121. Local seats on any device of the room (2026-12-30).** Asked for by Igor: the split is not fixed at the host; any combination of 1 to 7 local seats on a device plus the other seats online totals 8, including 2 local + 6 online, ..., 7 local + 1 online, and 8 online devices. `CoopSession.AddLocal` now also works for a guest: the extra seats travel in its `Note.Update`, the host allocates a contiguous block on the guest's screen if the room has room (a full room leaves the count unchanged on the next Lobby), and `ReadLobby` reconciles the guest's local list. `SetLocalAway`/`IsLocalAway` work on both ends: a guest packs `AwayBit` for its missing local controllers and the host autopilot plays them; `Online` maps pads to local seats for both host and guest. The room hint `localMore` tells online guests that a controller button adds a local seat. Tests cover all extreme splits (1+7, 2+6, 4+4, 7+1), per-seat inputs, missing-controller autopilot and reconnect with all local seats.

**122. One card panel at a time per local seat (2026-12-30).** Accepted by Igor. On a shared device each local seat has its own cards; `ActiveCardSeat` shows the panel of the lowest local seat still waiting, keeps the current one until answered, and remembers the answered serial per seat so a panel does not come back while the host frame is in flight. The active seat's controller walks and confirms its own panel (`Ui` gets a screen key per seat and that pad's `Menu` press); touch and keyboard/mouse stay with the first local seat. `Do` sends the command for the seat's actual slot. `DrawCards` runs with `sim.Use(seat)` and restores `sim.Local` afterwards. Test `EachLocalSeatAnswersItsOwnCardsWithItsOwnController` covers two local seats, each choosing its own card with its own controller.

**123. Native online transport on desktop (2026-12-30).** Authorized by Igor: add libdatachannel (MPL-2.0) with its TLS stack (OpenSSL; bundled on Windows, system libssl3 on Linux) through the MIT `DataChannelDotnet` NuGet wrapper. `NativeTransport` mirrors `net.js`: PeerJS signaling over `wss://` with the same message JSON and channel prefixes, two negotiated WebRTC data channels (`sure` reliable/ordered id 0, `fast` unordered with zero retransmits id 1), trickle candidates, host approval of offers, `EXPIRE` retries, and short-lived TURN credentials from `turnEndpoint` when configured. The desktop platform now exposes the transport, so Windows and Linux can host/join rooms and play with the web build (same signaling and SDP). The public MQTT relay fallback is not ported yet; desktop uses direct WebRTC or configured TURN. The native update path was explicitly left for later by Igor. Verified with a real PeerServer/WebRTC test between two native transports: 601 frames with equal checksums; `make windows`/`linux` builds must still be checked on real machines.

**124. Version notice fixed (2026-12-31).** `tools/publish-pages.sh` writes `version.json` without doubling the `v` (`data-version` of the page, `version.json` and the released copy now match exactly). In the browser the running version comes from the page's `data-version` (`Platform.Version`), so the tested QA files stay byte-identical when copied to main. `CoopSession.CompareVersion` compares numeric `X.Y.Z` only; equal numbers with different commits are compatible and never claim one side is newer. Page update check treats a different published version as an update; PC shows an outside-update message without an in-place button, browser keeps the update and return-to-room flow. Version mismatch notes say which side must update.

**125. Removed devices stay removed and the link rotates (2026-12-31).** Host `CoopSession` keeps a per-room blocked device list through lobby and runs, drops pending requests from that device, refuses it in `Meet` before secret/approval (`net_removed`) and closes the connection only after a short reliable-delivery wait. `Kick` rotates the room secret so the old link/QR is no longer trusted; the host's invite, QR and remembered room read the live `Secret` (no copied rejoin secret). Current members stay connected (reconnect in a run matches device, lobby stale seat restoration matches device; a new device with the old link waits for host approval). A kicked client forgets its remembered room. Because `DeviceId` is client-supplied, rotation plus host approval are the protection, not the id.

**126. Absent players no longer block the group portal vote (2026-12-31).** `OpenGroupDecision` gives the portal cards only to present standing players (`!Downed && !Away && !Idle`); absent players keep a pending personal decision and join only after it closes. A player holding a group card who goes away, is idle or falls stops aging/voting it while absent; on return/revival they vote if the decision is still open. A group vote resolves when every present standing voter has voted, or automatically with the safe option when there is no present voter (preserving autopilot-only runs). Present timeouts still vote the safe option; resolution applies once, clears all group cards and keeps protection. `RulesVersion` is 3; the group-open bit is in `Checksum`.

**127. Explicit local seat owners, explicit join and reconnect (2026-12-31).** Each local seat has an input owner: one controller, or keyboard/mouse/touch (only one seat, normally seat 1). A controller answers only its own seat's cards, movement, roll, ult and menus; unowned controllers answer nobody. `InputReader.KeyMenu` gives the keyboard arrows/WASD, Enter/Space and Esc/Backspace so a keyboard-only seat can navigate and confirm a card panel. General menus and pause stay shared and may be opened by any local player (the last used device drives the shared focus).

- Clicking menus no longer claims a seat or creates a phantom player. A controller in the lobby takes over seat 1 with a normal button press (still one player); an extra local player joins only by holding Start/Menu/Options for `joinHoldSeconds` (`content/coop.json`), a press no menu navigation uses and which is swallowed on that frame.
- `CoopSession.RemoveLocal(localIndex)` removes an extra local seat in the lobby (never seat 1), for host and guest; `Note.Update` carries the removed index, `Protocol` is 3. Middle removal shifts the remaining seats and keeps their owners, names, characters and controllers. A visible `x` button on each extra local seat (lobby) removes it by pointer or controller.
- A pad that disappears marks its seat lost (`LocalAway`, autopilot in a run); the room/HUD show `sem controle`. A pad with no seat takes the first lost seat back on any button press, preferring a matching `PadState.Stable` identity, otherwise the lowest lost seat. Reclaim/takeover swallows that press so it does not also roll, cast, pick a card or navigate a menu. Works in lobby and run, host and guest, browser/PC/Switch pad sources.

**128. Name, character and ready per local seat (2026-12-31).** Every local seat has an editor opened from its `...` row button: character picker limited to monsters open in the owner's profile, name through the existing keyboard (`DrawTyping` for a controller and forced as the owner's input; other pads/touches cannot type into it), and its own ready toggle. The editor is driven only by that seat's input owner. Repeated characters are allowed, all extra local seats of a device use that owner's `RunRules`, and host `CoopSession` sanitises names (`CleanName`, 10 chars), monster ids, readiness and rules on `AddLocal`/`UpdateLocal`/`Update`/`Admit`. `UpdateLocal` no longer copies seat 0 readiness and `AddLocal` preserves the given readiness; host local seats start ready like before. `Profile.ExtraSeats` remembers the name/character of each extra local position, tolerating older saves and junk entries. Room/HUD/editor fit in both orientations.

**129. Simultaneous compact card panels per local seat (2026-12-31).** Replaces decision 122's one-at-a-time queue. With one local seat the existing full card panel stays. With 2+ local seats every open seat panel is drawn at the same time in its own stable compact region: side columns on the left/right edges in landscape (leaving the middle for the heroes), bottom rows in portrait. Each panel shows seat colour/number/name, its own countdown, every option's icon, title, rarity and price (full clipped title), and the full description (text + cost) of the highlighted option with adaptive small text fitting; reroll/skip/ban stay as buttons for level-ups. `Ui` now holds independent focus contexts per screen (`Push`/`Pop`, per-context lit place, press and focus list); each seat panel is driven only by its owner's input and has its own 20 Hz-independent reveal/guard state (`RevealState` per local seat, including chest/draw timing and `_banningLocal`). A seat already answered (`_answeredSeat`) hides only its own panel while the host frame is in flight. Timers, simulation and checksum are untouched (visibility is local). Blocks solved for 2..8 local seats in landscape; portrait 2..4 keep comfortable panels while 5..8 use very compact panels (legibility limitation reported with picture). `CompactRegion` accepts a screen rectangle for split view later. Screen/HUD are hidden while compact panels are open so panels do not overlap HUD text.

**130. Split screen for two local players in third person (2026-12-31).** Only when a device has exactly two local seats and the local third-person view is chosen (lobby/camera preference); three or more local seats stay on the shared top-down camera. The initial mode travels in room/lobby messages per screen (`Member.Split`, `Protocol` 4); both screens come from the same `Simulation` state. Rules: `Simulation.SplitScreens` per screen, only `ScreenSize == 2` can change it; `CommandKind.Split` applied at the same frame everywhere, validated to a seat of that screen, included in `Checksum`, `RulesVersion` 4. Split pairs skip `TeamSystem` distance clamping and `TeamSpawnBlocked`; turning split off while apart enters `GatherScreens`, keeping the exemptions until the pair is naturally within the team limit again (no teleport, no damage), then normal shared limits apply. Rendering: `Stage`/`StageViewModel`-independent two-view pass (`SplitView.cs`) renders two chase cameras into left/right views in landscape or top/bottom in portrait, the second view in a second `Stage` sharing the model library; each view has its own HUD, card compact panel, viewport/fonts and per-seat chase yaw/pitch (right stick/keys/mouse of its owner only); shared scenes (fall, feast, defeat/victory) use full screen. Camera look updates once per frame; movement input is rotated by its own view yaw; split quality caps the 3D scene resolution with `graphics.json splitDistance/splitFov/splitDivider/splitScale` without changing saved solo settings. Guest prediction now predicts each local seat (`GhostAt`, `GhostOffsetAt`). Two local HUDs are drawn one per view; shared clock/boss bars may appear in both halves (acceptable limitation). Touch controls are not yet isolated per half.

**131. Local co-op on the Switch (2026-12-31).** `CoopPlatform.MaxLocalSeats` is 4 on Switch (8 elsewhere), pinned by raylib-nx's four slots; local play uses `LocalTransport` and creates no crypto secret (`NewSecret` is not called for a local room). Online actions stay hidden/disabled because Switch has no online transport. `SwitchPlatform` refreshes the cached controller kind when the controller style/name changes on a slot. `graphics.json splitSwitch` defaults false on the console until 2–4 player split mode is measured at 30 FPS there; otherwise the shared top-down camera is used. Still needs real-console verification: handheld↔detached transition, 2–4 controllers, single sideways Joy-Con (raylib-nx currently exposes no SL/SR mapping and stick rotation needs libnx verification), performance, and a rebuilt QA `.nro`.

**132. Review of the local seats and the split screen (2026-12-31).** Asked for by Igor after a review of `coop-8`.
- With one person on the device (alone or online) the keyboard, the touch and the controller all answer: seats have owners only from two local seats on (`LocalSeatSource`). A controller that took player 1 with its first press may still hold Start to join as another player, and the keyboard takes player 1 back in the lobby.
- Leaving the split screen never pulls anybody: `SplitPairApart` counts who is choosing or fallen, and who is carried along keeps the distance they had. `RulesVersion` 5.
- With the screen split, the input is read in the half of the first local player, and each half answers only what is touched in it (`Halves`, `ReadInput`, `Ui.BeginView`). The touch player has the stick and the buttons in their half, and each half has the notices of the co-op.
- While one local player chooses, the others keep their controls; the panel of the run gives way to the clock and the health of who is playing.
- One rule says when the screen may be split (`WantsSplit`), for the picture and for the rules, so the Switch with `splitSwitch` off keeps the shared camera and its limit. Any change of the camera in the run sends it, also from the options.
- A request, or the QR code, over the room takes the taps first (`Ui.Covered`). Anybody may go back from the editor of another player, and it closes when its controller goes away. The names of players 3 to 8 are kept when they are not there.
- A build of another protocol is refused before the fields that changed are read. A newer build that can play with this one no longer asks the host to update.
- There is no online play on the PC for now: `DesktopPlatform` does not offer `NativeTransport`, which stays in the code. Playing on the same device stays.

**133. Life of the bosses in one place (2026-12-31).** Asked for by Igor: "principal + mini barras".
- `Hud.DrawBosses` shows up to 4 of the bosses, minibosses and guardians: the strongest with its name and the life in percent, the others as a portrait and a mini bar. Sizes are the `boss*` values of `graphics.json`; widths follow the screen.
- At the top by default. The bottom is an option in Jogabilidade, apart for upright and sideways (`Hold.BossBarsLow`); there the bars stay over the thumbs. The marks at the edge go around them.

**134. Automatic graphics, new limits (2026-12-31).** Asked for by Igor; replaces the limits of decisions 68 and 84.
- Never under 50% with Baixa. Phones and tablets go up to 80% with Ultra and always limit to 60 FPS; a computer goes up to 200% with the best level and always follows the screen. 33% stays as a choice by hand. The goal is still 30 FPS in a heavy fight.
- When it ends at the least, it is tried again, up to 3 times (`trialTimes`), and the best is kept.
- It is needed again on every new version (`Profile.FitVersion`, vX.Y.Z without the commit), and then replaces what was chosen by hand.
- In third person it then tries the distances Alto, Médio and Baixo on the map where they weigh most. That never takes anything from the size or the level.
- The Switch has no test: 67% in the hands and 100% on the dock, Média, 60 FPS (`Platform.Preset`), until the person chooses a size.

**135. Distance of the view (2026-12-31).** Asked for by Igor; only drawing, only in third person.
- Five levels in `content/view.json`: Baixo is what the game always did (the default), Médio is twice that with fog, Alto and Ultra go to the edge with simpler models far away, Máximo goes to the edge with full models.
- Walls, trees and rocks have three models: full, simple (their boxes only), and a picture facing the camera, as on the Nintendo 64. The pictures are drawn once at load into the empty part of the texture (`ModelPictures.cs`). One gives way to the other by dither over `swap`.
- Triangles in third person, close to the ground, Aurora: 40k, 57k, 65k, 87k and 192k. Alto and Máximo look almost the same.
- Above Baixo an enemy comes up out of the ground in `riseSeconds`, as one far away would otherwise pop up in sight.

**136. A confirms and B goes back on a Nintendo controller (2026-12-31).** Asked for by Igor: raylib names buttons by place, so they were swapped in the menus. `PadState.Accept/Return` go by the kind of controller, and so do the drawn keys. The actions of the run stay by place.

**137. Field of view and zoom (2026-12-31).** Asked for by Igor, in Avançado > Câmera (`Lens.cs`).
- Each shape of the screen has its own: upright, 16:9 and 21:9 (from `fovUltraFrom`; a phone on its side counts as 21:9). The field of view goes from 60 to 120 degrees: across the screen sideways, as other games show it, and along its height upright. The game starts with 82 and 97 sideways, the same picture as before, and 78 upright, which was 70 and too narrow.
- The zoom of the view from above goes from 75% to 150%. Further than that, enemies would be seen being born; under 100% they come up from the ground.
- A split screen and a shared one keep their own.

**138. First person, for fun (2026-12-31).** Asked for by Igor as an experiment that may be released. `Hold.FirstPerson` turns the camera behind the hero into its eyes (`Stage.Eyes`), so everything that asks for the third person holds for it too. It is chosen in Jogabilidade or in the options of the run, never in the first questions. It still needs work, so only the test build has it (`Platform.DevTools`) and only sideways, with a fixed field of view of 110 degrees across the screen (`firstFov`). The scenes, the tests of the graphics and a split or shared screen are seen from outside.

**139. The dynamic stick (2026-12-31).** Asked for by Igor.
- "Invisível" is now "Dinâmico": it works as before, and its picture stays under the finger, also past the edge. A phone on its side starts with it in both cameras (`wideFreeBehind`), replacing the fixed one of decision 53.
- One hand also plays in third person when upright, chosen in Jogabilidade; before, the third person brought the stick. The thumb steers as from above, turned by the camera, which comes round by itself, and the same stick is drawn under it. From above nothing is drawn. The first questions still give one hand the view from above.

**140. Fog at the edge of the map (2026-12-31).** Asked for by Igor, who liked how Baixo ends: some of the land beyond the edge and then fog.
- Every distance now has it. The fog belongs to the place, not to the camera: it begins before the edge and hides all a little beyond it (`rim*` in `view.json`, `shore` in the shaders), and what is near the hero stays clear, as in Baixo. The ink goes with it.
- The forest is drawn for more rows, but not where that fog already hides it. In the maps with only sky around, the fog closes at the edge itself.
- A far edge is seen almost flat, so its fog begins earlier the further it is (`rimGrow`).

**141. Luck and Dificuldade are two attributes (2026-12-31).** Asked for by Igor. The list "Status" of the pause has a line for each, with the whole amount whatever it came from: a tome, an item, a trade, Mineração or the shop. Before, only what came outside the items was there, and both under one name.
What raises Dificuldade still raises luck by as much; the card of Malware and Mineração now say both numbers.

**142. The echo of a controller (2026-12-31).** Told by Igor: in the menus the lit place blinked and went away. Some systems send what a controller does again as arrows, Enter, Esc or a mouse, and the last one to speak took its place. For `padEcho` seconds after the controller is used, those keys and the mouse do not take it over; any other key, a click or a touch does at once. With several people on one device the keyboard may be of another person, so nothing is held back.

**143. A button on the second controller joins (2026-12-31).** Igor plugged two controllers in and the game stayed with one player: in "Jogar no mesmo aparelho" only holding Start added a person, and nothing answered the other buttons. Changes the join rule of 127.
- Who opens the room with a controller is player 1 with it. Once player 1 has a controller, any button (not a stick, nor Start, which is held) of a controller with no seat joins as one more player; that press does nothing else.
- With player 1 on the keyboard, the mouse or the touch, the first button of a controller still takes player 1, and holding Start still joins as another player.
- A controller whose button is also down on another one does not join: some systems show the same controller twice. The `x` of the row takes out who joined by mistake.
- The room says it: "Dois controles: aperte um botão em cada", upright and sideways.

**144. The letters of two sizes of pixel stay painted (2026-12-31).** Told by Igor: third person with two people on a strong PC ran at 5 FPS with the graphics at the lowest. In many windows (1920x1080 among them) the pixels of a half are smaller than those of the whole, and `GlyphSheet` painted all the letters again twice in every frame, on the processor. It keeps the pictures of the last two sizes now (`Kept`). A test counts the paintings.

**145. The Switch closed when the second controller joined, and did not save (2026-12-31).** From the logs of the console.
- `Ran out of trampolines of type 2 ... (limit 512)`: the ahead-of-time compiler reserves a fixed number of bridges for calls through interfaces. `tools/switch/patches/nroforge.patch` asks for 8192 of them, and 16384 of type 1, in the core library. Only a new `.nro` on a console proves it.
- `rename ... errno=17`: there a file cannot be renamed over another, so every save after the first failed. `FileSaveStore` with `renameReplaces: false` takes the old one away first and, when the console is turned off in between, reads the new one that waits beside it.

**146. Builds that put themselves together (2026-12-31).** Asked for by Igor: the cards took too much of a shared screen. A build takes levels, evolutions and what comes out of chests in the same step, with no panel, no stop and no `decisionSafetySeconds`. Towers, shops, people of the map and the portal still ask.
- `content/builds.json` has Dano, Tanque, Agilidade and Aleatório, what each one gives to every attribute, and the one suggested for each character. "Personalizado" is choosing every card, as before.
- With friends, local or online, it starts with the suggested one, which follows the character until another is chosen. Alone it starts by hand and opens on each map after `soloDifficulties` (2) of its 3 difficulties are beaten.
- Who wants chooses up to 3 weapons, which come first (`Builds.Allows`); the build decides the rest. With "Personalizado" there is nothing to choose there.
- What was taken goes up over the hero with its icon, name and level (`DrawBuildNotices`), for `noticeSeconds`.
- `RulesVersion` 6, `Protocol` 5.

**147. The room of the same device shows its places (2026-12-31).** Asked for by Igor. Up to 8 places lying down and 4 standing up (`LocalPlaces`): who is in, each controller already seen with the button to press, and what is free. "Jogador 1, 2, 3", without names.
- The picture is of the model that the controller says it is (`PadState.LookOf`): Xbox, DualShock, DualSense, Pro, pair of Joy-Con, one Joy-Con lying down, console in the hands, any other, keyboard and touch. They are drawn in `tools/SpriteGen/Pads.cs`, all in the same 42x30 cell and mirrored pixel by pixel.
- On the Switch one Joy-Con alone has its stick and buttons turned to the hand (`PadState.LyingDown`), because raylib-nx tells them as if it stood up. Only a console proves it.
- Each controller chooses on its own card, all at once, with the buttons shown there: the shoulders (the stick on a Joy-Con alone) change the character, the button that accepts confirms, then the same for the build, and the player is ready. The button above opens the weapons. Going back undoes one step, and before the first one it leaves the place. Only who is ready walks through the buttons of the room.
- A controller joins before the menu sees its button: the one that goes back also closed the room.

**148. The pause of one stops everybody (2026-12-31).** Asked for by Igor, for co-op on the same device and online; it replaces "the game goes on" of 26 and 127. `CommandKind.Hold` travels in the frames, so every device stops at the same step, the time to choose a card included. The pause opens for all, says who stopped, and anybody lets the run go on. Who quits from it lets it go on for the others.

**149. The host says how many weapons and improvements (2026-12-31).** Asked for by Igor. `slotChoices` of `coop.json` (3 or 4) is chosen in the room for everybody, in the place of what each one bought in the shop. It starts with the last one, so nobody loses the fourth that was bought.

**150. No marks for accepting and going back (2026-12-31).** Asked for by Igor: with a controller everybody knows them. The shoulder buttons are shown over the row on top of a screen and walk through it from anywhere (`Ui.Tabs`): characters, difficulties, builds and the two lists of controls.

**151. One design system for the menus, from the pause (2026-12-31).** Asked for by Igor: the other menus did not look like the pause. `Design.cs` holds the pieces (one sheet with its title, named groups, thin lines, explanations in small letters, a foot with the way back on the left and the action on the right) and every menu is made of them; `docs/DESIGN_SYSTEM.md` says how. The first screen keeps its own scene and only frames its buttons. Cards, the panel of the run and Ajustes are not part of it.
- A body of the scene is seen through a window left open in the sheet, as it is drawn below the panel.
- `Name: value` on a button is written as a row, the name on the left and the value in gold on the right.
- The size of the interface depends on the device (asked for by Igor): `Platform.Compact` for a PC, the web without touch and the Switch, with `interfaceRoom` in `graphics.json`; phones stay as they were.
- 3D modelling and textures are written down in `docs/MODELING_3D.md`.

**152. Alignment by what is seen, lights, and the builds of a person (2026-12-31).** Asked for by Igor, after testing the room of one device.
- *Pixel perfect:* a text is centred by the ink of its letters, not by the room they take (`GlyphSheet.Middle`, `GameFont.CenterIn`, `StartAt`), and parts side by side end at the exact edge (`Part`, `PartsFor`). `AlignmentTests` measures the pixels.
- *Lights:* a Switch turns on lights in each controller by its place on the console, and the game numbers players by who came in first. The room now asks the console to exchange places (`Platform.SwapPads`) until the light and the number say the same, and draws the four lights on the card. Not for the controller that is a part of the console, which has none. A browser and a PC do not let a game touch the lights.
- *Builds alone:* normal (each card by hand) or automatic: the four ready ones, or a custom one with weapons, improvements and attributes to look for. Up to `savedMost` are kept in the save, with a name suggested from what was chosen until the person writes one. What was asked for weighs by `custom` in `builds.json`; it is a preference and not a promise, as the cards are still drawn.
- *Builds with friends:* only automatic. In the custom one each player picks the weapons on their own card, one after the other, by their pictures; the character's own is the first of the 3 or 4. A `?` leaves the place to the build. Nobody's choice covers the card of another. The page of a place (`...`) is left only for a room on the internet and for a card too low for its own buttons.
- By hand with friends is no longer offered. In older saves `custom` meant by hand; now it is the automatic one with the weapons that were chosen, and alone, with no build kept, it is the normal one.


**153. Megabonk-style draft and luck (2026-12-31).** Asked for by Igor; specification in `docs/MEGABONK_REFACTOR.md`.
- Weapons and improvements have equal weight 1 in the active pool; no boost, no pity of any kind (`Dry*`, `pity*`, `newPowerBoost`, `powerUpWeight` and chest floors removed).
- Rarity is rolled after the card is chosen by `Offers.RollRarity` from `cards.json` `luckTable` (Megabonk table interpolated linearly, clamped at 1000%). Card rarities keep five labels; the shared Rare/Uncommon band is split 2/3 Semi-raro and 1/3 Raro. Weapons roll 1-2 lines on Common and always 2 on Uncommon+; line gain is `upgradeMin * rarityScale[rarity]`.
- `malware` and `algorithm` are removed; `tigrinho` ("Tenho a senha do Tigrinho") gives +8% Luck base times rarity. Difficulty no longer adds Luck; Difficulty and Luck are independent. Drain = 10%, Repair = 40 HP/min; quantity gains stay fractional in `Bonus["count"]` and are rounded into `Player.Quantity`.

**154. Items as data-driven passives (2026-12-31).** Asked for by Igor.
- Items remain fixed-rarity and independent of weapon/tome slots, with no copy cap (`maxModuleCopies` removed) and the same sources.
- `content/modules.json` entries have `kind` (`stat`, `chance`, `proc`, `conditional`, `aura`, `passive`), `trigger`, `effect`, `stack` (`linear`, `hyperbolic`, `unique`) and `condition`. `Simulation.ApplyItem` reads `effect`/`kind`/`stack`; `DamageSystem` reads `condition` through `Simulation.ConditionalBonus` (elite used by Placa de Captura). Hyperbolic chance is `1 - (1-p)^copies`; unique adds once.
- First wave keeps `stat`/chance/proc/conditional effects; Anvil/Credit Card/Key-style economy/draft hooks and map-interaction effects are deferred.

**155. Heroes' one innate passive (2026-12-31).** Asked for by Igor.
- Each hero in `monsters.json` has one `passive` object with `name`, `text`, `effect`, `trigger` and up to two per-level stats with caps. `Passive.Effect` selects special mechanics (`speed_to_damage` for Voltik, `pose_coin` for Marombyte; others use their stat hooks); the Select screen shows the passive name/text.
- Marombyte's Sentença Final: cooldown 60 s, `secondsPerKill` 0.05, `leapInvulnerable` 0.15 s; survival `damageCurve` 6 (faster post-boss scaling). Existing saves keep their content.

**156. Account progression by Ouro and slots 2 to 4 (2026-12-31).** Asked for by Igor; spec `docs/MEGABONK_REFACTOR.md`.
- `content/account.json`: level rises with lifetime Ouro (`GoldEarned`, also `Gold + spent in shop`); old saves without `accountVersion` get `LegacyUnlocked` (all content, 3 base slots) and convert Gold; slots start at 2+2 and max 4+4. The cycle unlocks 3rd weapon slot, 3rd improvement slot, then hero, weapon, improvement repeating; 4th slots are shop-only (80 Ouro) after the 3rd. Co-op is fixed 4+4 (`coop.json` `slotChoices: [4]`). Initial account: 2 heroes, 8/17 weapons, 11/22 improvements. Level stops when everything is unlocked.
- `CoopSession` protocol is 6 (guest `LockedIds` serialized). Build screens and local-room weapon choice filter locked entries; old saves with bought slots keep 4 via `LegacyUnlocked`.

**157. Fixes of round 2 of the code review of the Megabonk refactor (2026-12-31).**
- An old save (v2 without `accountVersion`) only gets `LegacyUnlocked` when it really comes from before the account progression, in `Profile.Parse` and in `Backup.Read` alike; `StartOver()` clears `LegacyUnlocked`.
- `ConditionalBonuses` is computed in `RecomputeStats`, not at each hit.
- Saved builds do not count shut weapons or improvements as chosen.
- Known limit: the `trigger` of the heroes' passives is descriptive and checked; the mechanic comes from `effect` and from the attributes (see `docs/MEGABONK_REFACTOR.md`).

**158. New formulas of damage, health and armour (2027-01-01).** Asked for by Igor.
- Enemy damage lost its term of time (`damagePerMinute` removed); the damage multiplier of the modes became Normal 0.75 / Desafio 1.0 / Hardcore 1.25. The Dificuldade attribute still counts in full.
- Boss health is fixed at the value of the moment of 7:00 (`bossHpBase` 60, the old maximum), with no multiplier of time. Minibosses keep the moment of the run divided by 6, with +10% (`minibossHpBonus` 1.1). Normal enemies +10% (`normalHp` 1.1).
- Every character gains +1 maximum health (`hpPerLevel`) per level above 1. Armour is capped at `armorMax` 0.99 (never 100%).
- Items: the text tells movement speed from attack speed; offers of chest, level and tower do not repeat the same attribute; the new common item `turbo` takes 2 s off the cooldown of the ult per copy.

**159. Life steal in levels, as in Megabonk (2027-01-01).** Asked for by Igor.
- Each 100% of life steal guarantees 1 health per hit; the fraction left is the chance of 1 more on the same hit (1.4 = 1 guaranteed + 40% for a second; 2.0 = 2 guaranteed). Healing is capped by the maximum health.

**160. What the account opens, on the screen; the pause, turning the phone, and distance by quality (2027-01-01).** Asked for by Igor, from approved pictures.
- *Account:* each run ends with the bar being filled (`accountFill`), a card for each new level and a summary with what comes next. The start screen has the same bar, and a touch opens the Account screen: the whole way, in order, from `Account.Rewards` (`AccountScreens.cs`). What is still shut is shown in the dark with its level, never hidden: characters, builds, shop.
- *Play again* is back on the result (it had been taken out on 2026-12-28): same character, map and difficulty.
- *Pause:* always 4 places for each kind. One that is shut has a cross and, under it, where it is opened (a level of the account, or the shop); a touch explains it. Buttons of the foot share their edges; one row when the screen is on its side, with three columns above it.
- *Turning:* on a phone the pause has a button for upright and sideways (`Platform.Turn`). Android locks the orientation, which needs full screen; Safari on iPhone has no such lock, so the page turns its own picture and the touches with it (`gameScreen.turn` in `main.js`).
- *Distance:* it left the saved options and follows the general quality (`sight` in `quality.json`: Baixa and Média low, Alta medium, Ultra high, Máxima ultra). It can be changed by hand in Avançado, and the general quality puts it back. Replaces the separate choice of decision 135.
- *Automatic graphics on a phone:* 33%, 50% and 67%, from Baixa to Ultra (`trialLowTouch`, `trialTopTouch` in `graphics.json`); replaces the 50% to 80% of before. A PC keeps 50% to 200%. The distance is no longer tried apart: it comes with the quality.
- *New content:* `order` in `account.json` says what each level opens, replacing the cycle of decision 156 (same result today). Whatever it does not name goes to the end by itself, and the save keeps what was opened (`Opened`), so an update never shuts anything again.
- Starting over now also clears the lifetime Ouro and the "everything open" of older accounts.

**161. XP of the account, apart from Ouro (2027-01-01).** Asked for by Igor. Replaces the gold curve of decision 156.
- XP only raises the level; Ouro is only for the shop. Every run gives XP, won or lost: minutes, kills, level reached and maps beaten, times `xp` of the difficulty (`account.json`, `difficulties.json`); missions pay both (`missions.json`). Before, a defeat paid 3 of Ouro at the most and the bar stood still.
- Level n costs `xpFirstLevel + (n - 2) * xpStep`: 26,975 XP for all 27. Measured with 72 runs of the autopilot and 400 careers drawn from them: 6 levels in the first hour, everything in about 19 h for a beginner, 16 h for a regular player and 13 h for a good one. By Ouro it was over 50 h.
- An older save is turned into XP once, at the same level and the same part of the way (`Profile.XpOf`, `accountVersion` 2).

**162. Comics, collection, looks and pets (2027-01-01).** Asked for by Igor, from an approved plan: opening everything by levels took too long and told nothing. Replaces the account levels of 156, 160 and 161; XP and Ouro stay apart.
- One comic per hero with 6 panels (`comics.json`): the cover is the hero and its weapon, the last has the whole look and the pet, and every weapon, improvement and item is in one of them or in the starting kit. XP goes to one comic at a time; switching loses nothing. The first hero is chosen by the player. Model and values: `docs/PROGRESSION.md`.
- Looks (`cosmetics.json`) never change strength. A hat belongs to its hero and a whole look replaces the body, with one body for the 5 forms, scaled by the neck, to keep models small.
- Pets wander freely around the hero with habits of their own (asked for by Igor after seeing the first plan, in which they followed close). They exist only in the drawing code, so co-op and replays do not change.
- The save keeps what was opened (`Opened`), so content can move between comics without shutting anything.

**163. English for everything that is not shown to the players (2027-01-01).** Asked for by Igor: documents, skills, comments of `content/` and of the code are written by AI for AI. Texts of the game and replies to Igor stay in Portuguese. Ajustes shows the comments of the files, so its explanations are in English too.

**164. The Switch in the hands is a phone, in the dock a PC; a smaller interface on large screens (2027-01-01).** Asked for by Igor.
- `SwitchPlatform.Touch` and `Compact` follow the dock at every use: in the hands the size, the touch and the choices of a phone on its side; in the dock those of a PC. A browser with a touch screen whose short side has `largeTablet` pixels or more has the size of a PC and keeps the touch.
- `interfaceRoom` goes from 1.2 to 1.75 (3 screen pixels for each virtual one at 1080 lines, before 4), and the menus stay in the middle at most `menuWidth` x `menuHeight` large. The scale is always whole, so at 1080 lines there is nothing between 4, 3 and 2; Igor chose the middle one from pictures of the three.

**165. Every way to build in a room, a custom build of 6 and 6, and everything open with friends (2027-01-02).** Asked for by Igor. Replaces "with friends every build goes by itself" and "up to 3 weapons, the rest is of the build" of decisions 146 and 152.
- In a room, local or online, each one takes the cards by hand (`manual`, "Convencional"), or has an automatic build: Dano, Tanque, Velocidade (id still `agility`), Aleatório or Personalizada.
- Personalizada asks for exactly `roomWeapons` and `roomImprovements` (`custom` in `builds.json`), besides the hero's own weapon. `Builds.Complete` says whether that is done; without it nobody is ready, checked by the host too. The run has fewer places than that: they are filled only with what was chosen, and the first ones weigh more when two are offered together (`Builds.Allows`, `Worth`).
- `unlockAll` in `coop.json` opens every hero, map, difficulty, weapon, improvement and item inside a room (`CoopSession.Begin` clears `LockedIds`). Nothing is opened in the save. `slotChoices` is always 4, so its button only shows when there is more than one answer.
- Choosing a build goes back to the screen that opened the page, alone too. The shoulders of a controller only walk through them.
- Touch and keyboard choose on the page; each controller still chooses on its own card, one place after the other. On a narrow card (upright) the character is above and the names have the whole width (`Stacked`).
- `RulesVersion` 7, `Protocol` 7.

**166. With friends a beaten map is survival or leaving; leaving with the win; names on every part of a build (2027-01-02).** Asked for by Igor. Replaces, for co-op, the next map of decision 73.
- In a room, local or online, no difficulty leads to the next map: `HasNextMap` reads `nextMap` of `coop.json` (0). Alone, Desafio and Hardcore still travel.
- "Vencer e sair" (`quitWon`) is in the scene of a beaten map, beside "Continuar", and in the pause, where it takes the place of "Sair" once a map of the run was beaten (`sim.Beaten`). Both go through `LeaveRun`: the run is kept as won and the result is shown. In a room only the one who leaves goes. The portal of survival stays.
- Every weapon and improvement of Personalizada says its name and description: when the mouse passes over it (`Ui.Pointer`, phase 3 of `GameApp.Pointer`, sent by `main.js`), when it is lit by a controller or the keys, and when it is touched. Who picks with a controller on the own card sees the name there and the description in the lines of the room (`PickWords`).
- `RulesVersion` 8.
