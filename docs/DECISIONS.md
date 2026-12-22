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

**5. Portrait view.** Windows narrower than 4:5 are filled completely, which adds a few columns as well as rows; wider ones
get a 9:16 view with bars.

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
