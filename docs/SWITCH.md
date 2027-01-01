# Nintendo Switch (homebrew) build

This branch adds a homebrew `.nro` build of Project Survivor: Data Leak for a
modded Nintendo Switch 1 (Atmosphère / Homebrew Menu). PC and web keep using
.NET 10 and behave exactly as before; only the Switch build uses .NET 9.

Everything here comes from open-source projects. No Nintendo SDK, no devkit,
no keys or firmware are downloaded, built into the NRO or distributed.

License summary for what ends up in the `.nro`: libnx (ISC, devkitPro image),
raylib / raylib-nx (zlib), NroForge runtime glue (MIT), Mono / mono-nx runtime
(MIT), .NET runtime libraries (MIT), ICU (Unicode License v3), and Mesa
EGL/GLES plus libdrm_nouveau from the devkitPro portlibs (open-source; see the
`devkitpro/devkita64` image packages). The game's own code and `assets/` and
`content/` come from this repository. The build tools (devkitA64/GCC, .NET SDK,
NroForge scripts, raylib-nx sources) are not distributed in the `.nro`.

## Tools and pinned versions

| Tool | Version / commit | License | What it does |
|---|---|---|---|
| `dotnet/sdk` | 9.0.102 (image `mcr.microsoft.com/dotnet/sdk:9.0.102-noble`) | MIT | Compiles the C# into net9.0 DLLs. Only `/usr/share/dotnet` is copied into the build image. |
| `devkitpro/devkita64` | 20260219 image | GPL and component licenses | Cross-compiler and libnx/EGL/GLES libraries for the Switch. Build-time only. |
| `raylib-nx` | `9978e718cc92c4cf2548c3c20cb5ebb62a7e9b5e` | zlib | raylib adapted to the Switch; builds `libraylib.a` with OpenGL ES 2. |
| `NroForge` | `e41f2e68b212737da81ddc97fe5c7b881bb125e8` | MIT | Builds the LLVM Full AOT closure, links it with a Mono runtime adapted to the Switch and produces the `.nro`. |
| `mono-nx` | `285b277de16711344126cd90c2a21cfbd0d5d714` | MIT | The .NET/Mono port to the Switch. NroForge already ships a prepared runtime SDK derived from it; it is not downloaded or built separately. |

Small local patches live in `tools/switch/patches/nroforge.patch`: they remove
the SDL3/Vulkan/Mesa runner pieces that this game does not use, link
`libraylib.a` with devkitPro's EGL/GLES, resolve the raylib imports in the
NroForge `dl_shim`, skip ICU (the game uses invariant globalization), and copy
`assets/` and `content/` into the NRO ROMFS. Nothing in those patches comes
from Nintendo.

## Build

```bash
make switch          # builds and copies the .nro to artifacts/switch/monstro-de-dados-2.nro
tools/switch/build.sh
make switch-qa       # .nro de QA (mapas abertos, Debug e Ajustes) -> artifacts/switch/monstro-de-dados-2-qa.nro
```

`make switch` is a shortcut for `tools/switch/build.sh` plus the copy to
`artifacts/switch/monstro-de-dados-2.nro`.

The QA NRO uses its own SD folder `/switch/monstro-de-dados-2-qa/` (assets, save and
logs) and appears as a separate homebrew entry.

Environment variables: `SWITCH_BUILD_DIR` (default `$HOME/switch-build`) and
`JOBS` (AOT jobs, default 3). Requirements: Docker, git, python3, tar and
network access for the two images and the two pinned repositories.

The script:
1. builds a local Docker image `switch-nro-builder` from
   `tools/switch/Dockerfile` (`devkita64` + `/usr/share/dotnet` from the SDK 9
   image);
2. clones and builds `raylib-nx` at the pinned commit (`TARGET_PLATFORM=PLATFORM_NX`);
3. clones `NroForge` at the pinned commit and applies `tools/switch/patches/nroforge.patch`;
4. publishes `src/Game.Switch` for `net9.0` with `-p:SwitchBuild=true` (the
   default build still targets `net10.0`; `global.json` is left untouched and
   omitted only in the temporary build copy);
5. generates the raylib symbol table (`tools/switch/generate_raylib_shim.py`)
   from `Raylib-cs.dll` and `libraylib.a`;
6. runs NroForge with `--link` to produce
   `$SWITCH_BUILD_DIR/out/nro/monstro-de-dados-2.nro`.

The build takes several minutes; the AOT step logs to
`$SWITCH_BUILD_DIR/logs/nroforge.log`.

The NACP icon comes from `assets/switch/icon.jpg` through the `icon` field of the
profile; `Game.Switch` embeds `assets/switch/splash.png` and shows it right after
the window opens while files are copied and the game loads (stress launches skip it).

### Diagnostic NRO

`tools/switch/Diagnostic` is a tiny separate entry (`Diagnostic.dll`,
`tools/switch/diagnostic.nroforge.json`, app id `monstro-de-dados-2-diag`) for
the same NroForge runtime. It checks, one by one: .NET file I/O with absolute
`/switch/...` paths, console screen mode, raylib window + OpenGL ES 2, one
GLES2 shader, a render texture, audio device, touch points and FPS. It logs
each step to `/switch/monstro-de-dados-2-diag/UserData/diag.log` (and native
output to `mono-aot.log`) and shows a colour-bar screen for 30 seconds.

Build both the game and the diagnostic with:

```bash
BUILD_DIAGNOSTIC=1 tools/switch/build.sh
```

The outputs are `$SWITCH_BUILD_DIR/out/nro/monstro-de-dados-2.nro` and
`$SWITCH_BUILD_DIR/out/diag/monstro-de-dados-2-diag.nro`.

.NET on the Switch cannot turn a relative path into a valid full path:
`getcwd` returns a device path (`sdmc:/...`) and the Debug build of the BCL
asserts that full paths start with `/`. That is why the Switch platform uses
absolute `/switch/monstro-de-dados-2/...` paths for every `System.IO` call
(`Platform.FilesDirectory`, `Platform.DataFile`, `SwitchLog`); raylib's C
file loading still uses the runner's working directory (`sdmc:/switch/...`).

The mono-nx runtime's `uname` fills every `struct utsname` field with
`"libnx"`, so .NET's `SystemNative_GetOSArchitecture` matches no known machine
and triggers `assert(result != -1)` in `pal_runtimeinformation.c`. The NroForge
patch wraps that symbol (`--wrap=SystemNative_GetOSArchitecture`) and returns
`3` (`Architecture.Arm64`) in `runner/native/kg_content.c`.

raylib-nx builds as OpenGL ES 2 (`GRAPHICS_API_OPENGL_ES2`), so its `rlgl.h`
looks for instancing only under the ES 2 extension names (`...ANGLE`, `...EXT`,
`...NV`). The Switch runs Mesa in an OpenGL ES 3 context where those functions
are core (`glVertexAttribDivisor`, `glDrawArraysInstanced`,
`glDrawElementsInstanced`) and the extension name may not be listed, leaving
the pointers null and crashing the first 3D frame. `tools/switch/patches/raylib-nx.patch`
loads the core entry points as a fallback and is applied by `build.sh` before
compiling raylib-nx.

## What the game does on the Switch

- Opens at 1280×720 in handheld mode or 1920×1080 in TV mode, chosen when the
  game starts (`appletGetOperationMode`). Changing modes during play only takes
  effect after closing and reopening the game (raylib-nx does not resize).
- Renders with OpenGL ES 2 shaders (`#version 100`, the same set the web build
  uses). FPS is always shown at the bottom right.
- Reads Joy-Con and Pro Controllers through raylib's gamepads, using the same
  controller code as the PC/web build, and forwards the touch screen's touch
  points as pointer events (multi-touch works). No keyboard/mouse emulation.
- Has no clipboard: the copy/paste buttons of the Save and Ajustes screens are
  hidden on this platform.
- `assets/` and `content/` are embedded in the NRO ROMFS. On the first launch
  the game copies them (about 9 MB) to `sdmc:/switch/monstro-de-dados-2/`;
  later launches skip the copy when the names, sizes and contents match. The save is
  `sdmc:/switch/monstro-de-dados-2/save.json`. Deleting that folder resets the
  SD data; deleting the `.nro` uninstalls the game.
- Logs: `sdmc:/switch/monstro-de-dados-2/UserData/switch.log` (managed startup
  steps, controllers, FPS and exceptions),
  `sdmc:/switch/monstro-de-dados-2/UserData/mono-aot.log` (native Mono and
  raylib output) and `UserData/aot-boot.log` (the native boot stages before
  Mono starts). On a fatal error the game tries to show a short message for
  10 seconds pointing to those logs.
- Rumble is not implemented yet: raylib-nx's `SetGamepadVibration` is a stub.

## Install on the Switch

1. Copy only `monstro-de-dados-2.nro` to `/switch/` on the SD card (or any
   folder under `/switch/`).
2. On the home menu, hold **R** and press **A** on any game icon, keeping R
   held until the Homebrew Menu opens. This is title takeover (full
   application mode). Album/applet mode is refused by NroForge because it has
   too little memory.
3. Choose **Project Survivor: Data Leak** in the Homebrew Menu.
4. The first launch creates `/switch/monstro-de-dados-2/` and copies the assets
   (a few seconds). No `sd/` folder needs to be copied.

## Test in an emulator

Use your own emulator and firmware/keys dumped from your own Switch. Put the
same `.nro` in the emulated SD card's `/switch/` folder and open it in
application mode (or via the emulator's Homebrew Menu in full mode). The game
cannot tell the emulator apart from a console except by performance and
graphics differences, so passing in the emulator does not prove it works on
real hardware. The first thing to read if it fails is `switch.log` and
`mono-aot.log` in the emulated SD folder.

## Stress measurement on the console

Create `sdmc:/switch/monstro-de-dados-2/UserData/stress.txt` with three numbers:
`enemies steps threads`. Three more are optional: warm-up steps (120), rule steps in each
frame (1; a game at 15 to 20 FPS plays 3 or 4) and the rules beside the drawing (1 on, 0 off;
off unless asked). `1000 900 3 120 3` is the case closest to a
full fight. Launch the game normally; instead of the menu it runs the stress scene (33% scale, Low quality,
1,000x enemy health), writes `UserData/stress-report.txt` with the stage times,
time and memory allocated by each part of the drawing on the main thread, the cost of single
matrix and vector operations beside the same ones in plain numbers, allowed cores and each
worker's first core, and deletes `stress.txt` so the next
launch is normal. `UserData/switch.log` also records the core list and thread count.
The Gráficos > Avançado page has `Núcleos: Automático / Desligado`; on the Switch
Automatic is on, and changing it takes effect the next time the game opens.


## Local co-op on the console (2026-12-31)

- Up to 4 local players (`SwitchPlatform.MaxLocalSeats = 4`; raylib-nx exposes 4 slots). Online co-op is unavailable on Switch and its actions are hidden.
- A local room needs no room secret, so `CoopSession` does not call native crypto for `LocalTransport`.
- Controller style on a slot is refreshed when the name changes (handheld, detached Joy-Con, Pro Controller). Single sideways Joy-Con SL/SR mapping and stick rotation still need verification on real hardware; raylib-nx currently exposes no SL/SR buttons.
- Split screen is controlled by `graphics.json "splitSwitch"` (false by default until 2–4 player FPS is measured at 30 or more on the console); with false, two local seats use the shared top-down camera.
- Test script to run on the console: launch the new QA `.nro`, open Online > "Jogar no mesmo aparelho", hold Start/Menu on each controller to join (2–4 seats), choose characters/names, start a run on map 1 Normal, play a heavy wave and report FPS, camera, and any controller issue. Read `/switch/monstro-de-dados-2-qa/UserData/switch.log` for controller connect/change lines and FPS.
- In the menus A confirms and B goes back (decision 136). The console starts with Média at 67% in the hands and 100% on the dock, 60 FPS, without the automatic test (`SwitchPlatform.Preset`); both can be changed in Vídeo.
