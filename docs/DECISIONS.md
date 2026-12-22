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
