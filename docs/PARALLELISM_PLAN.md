# Remaining Parallelism Plan — V2 Phases 6–7

Status: planning document, written on 2026-12-29 against `multicore-performance` at `e2c0c4c`
(v0.3.4-e2c0c / QA v0.3.4-qa-e2c0c).

This document keeps the remaining work for moving CPU work off the main thread, with the Switch as
the primary target. It is intentionally more detailed than the decision entries in `DECISIONS.md`.
When a phase lands, record the result and any changed assumptions in `DECISIONS.md` as usual.

Related decisions: 91 (single thread), 93–94 (workers, poses, push, affinity), 96–99 (Switch
automatic threading, thresholds, core mask, pinning), 98 (Switch QA build), 100–103 (versioning,
native label, desktop QA builds).

---

> **Built on 2026-12-29 (decisions 104 to 107), all four at Igor's request:** the synchronisation fix in `Workers`; the enemies'
> part of 6.1 (`Horde`, `CrowdPose`); the whole walk of plain enemies, which this plan did not foresee (`EnemySystem.Swarm`); and
> phase 7 (`GameApp.Ahead`, `Workers.Start`/`Join`). Phase 7 is off by default since decision 110 (the measurements showed no
> gain after the rotation fix), and the code stays for tests and measurements. Still open: tiles, particles (6.2) and the path
> field (6.3), each a small share of the frame in what was measured. Section 1.2 and phase 7 below describe the code before them.

## 1. Where the code stands

### 1.1 Already off the main thread

- `src/Game.Core/Workers.cs` owns one persistent worker group. `Workers.For(count, slice, job)` runs
  `IJob.Run(from, to)` over fixed slices; the main thread participates in the same work. Slice
  takeover is dynamic, so completion order is not slice order; games must write indexed results.
- `Workers.None` is the serial fallback (one logical thread, no OS thread). The browser always uses
  it. `For` inside another `For` throws; the first worker exception is rethrown on the calling
  thread; disposal is idempotent.
- `src/Game.Engine/Stage.cs` (`PoseJob`, `PoseSlot`) reserves places in `MeshBatch` and computes bone
  poses on workers in `Stage.Finish()`. `MeshBatch.Reserve()` and `MeshBatch.SetMatrix()` allow a
  worker to fill a pre-reserved matrix slot. With one thread, `Stage.Add()` keeps the old direct
  path with no queue.
- `src/Game.Core/Systems/EnemySystem.cs` snapshots enemy positions/radii, runs a read-only
  `SeparationJob` against the finished `SpatialGrid`, and writes one `Vector2` per enemy index.
  The serial steering loop reads those indexed results.
- Switch has automatic threading enabled, zero pose/push minimums, and core pinning: main on core 0,
  workers on cores 1 and 2 (`SwitchAffinity`, `Platform.PinCoresByDefault`). The allowed core set
  comes from `svcGetInfo(InfoType_CoreMask, CUR_PROCESS_HANDLE)`.
- Determinism is guarded in `tests/Game.Core.Tests`: full state and `Simulation.Checksum()` match
  across 1–8 threads with shuffled slices; allocation tests run with workers active.

### 1.2 Still on the main thread

1. **Simulation rules** (`Simulation.StepAll`), except enemy separation push:
   player input/autopilot, player movement, spatial grid build, ult cast, enemy steering/attacks,
   weapons, zones, projectiles, areas, ult run, damage, death/drops, command playback, pickups,
   structures, level, events, entrance, finale, spawns, survival, effects/revive, death/outcome.
2. **World/draw-list assembly** (`DrawWorld`, `PlayFrame` indirect setup, `Landscape.cs`,
   `WorldView.cs`): selecting models, culling, animation time/clip parameters, world matrices for
   posed models, matrices for primitives (`Cube`, `Ball`, `Rod`, `Disc`, `Cone`, `Band`, `Ring`,
   `Slash`), look/tint/opacity calculation, tile and scenery selection, effect/shot/pickup layout.
3. **Particles** (`src/Game.Engine/Particles.cs`): spawning/bursts, xorshift random state,
   `Advance()` integration and swap-removal, `Draw()` size/rotation/matrix work and `Stage.Cube`
   calls.
4. **Flow field rebuilds** (`FlowField.Build`): 64×64 BFS over the map, rebuilt when the target tile
   changes. Single-player has one field per player; co-op has up to four.
5. **OpenGL/raylib work** (`Stage.Render`, `MeshBatch.Upload`, `PutOnScreen`, panel drawing, window
   input): must remain on the thread that owns the GL context. Workers never call raylib.

### 1.3 Relevant loop structure

- `GameApp.Frame` samples input, advances the fixed-step clock, runs `PlayFrame` steps, calls
  `DrawWorld` into the panel/world render target, then `Stage.Finish()` and `Stage.Render()`.
- `Stage.Render()` calls `Finish()` itself; the stress no-GL path calls `Finish()` explicitly.
- `Simulation.StepAll` has the fixed system order; profile slots are named in
  `Simulation.StepProfileNames` and recorded by `Lap()` when `ProfileSteps` is on.
- `FlowField.Build` is currently called during the per-player movement loop in `StepAll`
  (`StepCount % 10 == 0 && target tile changed`), before `GridSystem`, `UltSystem.Cast` and
  `EnemySystem`. It is also built on run/map setup (`Simulation` / `Journey`). Consumers include
  enemy steering (`EnemySystem`), spawning (`SpawnSystem`, `WaveSystem`, `Spawning`), events
  (`EventSystem`) and autopilot routing (separate private route field).
- Stress (`src/Game.Engine/Stress.cs`) currently reports stages:
  rules, `Stage.Begin`, `DrawWorld`, `Stage.Finish`, `Stage.Render`, `PutOnScreen`,
  `WaitForChip`, `EndDrawing`, plus per-system rules profile, allocation/frame, GC counts, CPU %
  and Checksum.
- Switch stress is requested by `UserData/stress.txt` with
  `enemies steps threads [warmupSteps]`, fixed at 33% scale, Low quality and 1,000× enemy health,
  and writes `UserData/stress-report.txt` plus the core report. Normal gameplay logs FPS every 5 s
  to `switch.log`.

---

## 2. Goals, invariants and stop conditions

### 2.1 Goals

1. Reduce main-thread CPU time on Switch so the main core is not the frame limiter during combat.
2. Improve frame time/p95 without changing game rules, co-op behavior, or visual output.
3. Keep the serial path as the reference and fallback for web and low-thread devices.
4. Leave a measurable, documented decision after every step; remove changes that do not pay for
   themselves.

### 2.2 Invariants for every phase

- **Browser:** always one thread (`Workers.None`, no OS worker threads). Web QA and release stay
  single-threaded.
- **Determinism:** same seed + same tick-stamped inputs ⇒ identical simulation state and Checksum
  across thread counts, slice sizes, shuffled slice orders and frame schedules. Worker completion
  order must never affect game state, RNG consumption, or draw order.
- **Co-op:** any input that changes a run must be a tick-stamped command applied on the same tick by
  every device. Nothing in rules may depend on wall clock, display rate, draw thread state, or
  which player is local.
- **Visual order:** transparent/blended draws, light selection (`Lamp`, max 6, first-wins) and batch
  insertion order stay identical. Parallel work writes into indexed/reserved places; the main
  thread commits/upload/draws in the original order.
- **Platform boundary:** only the main/GL thread calls raylib/OpenGL. Workers touch only plain data
  and preallocated arrays.
- **Allocations:** no steady-state per-frame allocations on either main or workers. Buffers grow
  only while a scene is loading/warming up.
- **Fallback:** every feature has a clean single-thread or synchronous path; disabling workers must
  reproduce today’s behavior.
- **No new external dependencies** without asking Igor first.

### 2.3 Semantic moves require approval

Moving work without changing what is computed (“exact move”) is preferred. A move that makes some
consumer read older/lazier state changes the run and requires: explicit approval, balance and
autopilot seed comparisons, a decision entry, and new golden tests. It is not enabled by default
just because it is faster.

### 2.4 Stop rule

Do not implement every phase automatically. After each subphase, measure on Switch. If the agreed
Switch target is met, stop optimizing and ship. Phase 7 is a last resort, not an entitlement.

---

## 3. Step 0 — Measurement and instrumentation

Before changing threading, produce a reliable Switch profile and choose the cheapest useful work.

### 3.1 Instrumentation to add (stress/profile builds only)

Keep normal-play overhead at zero: all timers behind `ProfileSteps`/stress or compile-time
debug-only paths.

1. **Rules:** split `Plan`/first rules slot so `FlowField.Build` time is visible separately from
   `PlayerSystem`; keep existing per-system slots.
2. **`DrawWorld` subparts:** `begin/camera`, `tiles+air+life`, `player`, `effects/zones/areas`,
   `enemies`, `shots/pickups`, `structures/entrance`, `particles`, and `other`. Timers around
   sections, not inside per-item loops.
3. **Draw preparation:** time spent extracting inputs/side effects vs pure matrix/math work vs
   committing to `MeshBatch` once Phase 6.1 exists.
4. **Workers:** main wait time in `For`, worker wake-to-first-slice latency, worker end-to-start
   wake cost, per-worker slice counts (optional counters), and time workers spend sleeping during
   `WaitForChip`.
5. **Stage/MeshBatch:** reserve/finish/upload timings, instance counts per batch, triangles, number
   of draw calls/batches.
6. **Particles:** live count, advance time, draw submission time.
7. **CPU:** process CPU % already exists; on Switch also record per-core load from the system status
   monitor or an external capture alongside stress. Stress core report already lists permitted
   cores and each worker’s first core.
8. **Switch stress options:** keep existing `enemies steps threads [warmupSteps]` compatible. If
   needed, add optional trailing tokens for `scale`, `quality`, `freeze` (rules frozen) and
   `norender` so full-resolution render cost can be isolated from 33% stress defaults. Do not break
   old request files or scripts.

### 3.2 Measurement matrix

Desktop commands use the existing flags:

```bash
dotnet run -c Release --project src/Game.Desktop -- \
  --stress 300 --stress-steps 900 --stress-warmup-steps 120 --threads 1 --stress-out /tmp/stress-300-1.txt
dotnet run -c Release --project src/Game.Desktop -- \
  --stress 300 --stress-steps 900 --stress-warmup-steps 120 --threads 4 --stress-out /tmp/stress-300-4.txt
# Also: --stress-no-gl (CPU only), --stress-freeze (rules frozen, draw only), --stress-wait (include GPU wait)
```

Switch stress request files (normal and QA folders separately):

```text
UserData/stress.txt:
300 900 1 120     # typical crowd, single-thread reference
300 900 3 120     # typical crowd, Switch auto (main + 2 workers, pinned)
1000 900 1 120    # busy crowd, reference
1000 900 3 120    # busy crowd, Switch auto
```

Run repeated alternating passes (for example 5–15 per configuration) and report median, p95 and
worst frame, stage medians/p95, Checksum, allocation/frame and CPU %. Also capture at least one
long manual run (10+ minutes) with the normal and QA Switch builds, noting FPS log lines, thermal
behavior and Status Monitor core activity.

| Axis | Values |
|---|---|
| Crowd | typical (~300 enemies) and worst-case (~1,000, stress health 1000) |
| Threads | 1 (off) and 3 (auto pinned); optional 2 to separate worker scaling |
| Render | full OpenGL / CPU-only (`--stress-no-gl`) where available; freeze rules to isolate drawing |
| Resolution / quality | stress defaults (33%, Low) plus full resolution/default quality if stress options are extended |
| Mode | handheld 1279×720 and docked 1920×1080 if testable |
| Rules | running and frozen (isolates draw vs rules) |
| Timing | alternating passes; fixed step count for fair comparisons; sustained run for thermal |

### 3.3 Analysis and gate

Write a short baseline table into `docs/DECISIONS.md` (or a linked measurement section) before
starting Phase 6. Decide from the stage breakdown:

- **GPU-bound:** `WaitForChip`/`EndDrawing` (plus `Stage.Render` GPU portion) consumes most of the
  frame buffer, while main CPU is below budget. Offloading CPU will not fix this; stop this plan and
  work on renderer/quality/GPU cost instead.
- **Main-CPU-bound by rules:** Phase 6.1/6.2 will not address the dominant part; go to Phase 6.3
  only if FlowField is large, otherwise evaluate Phase 7 after exact moves.
- **Main-CPU-bound by draw assembly/poses/particles:** prioritize Phase 6.1, then 6.2.
- **Main waiting on workers:** check slice sizes, wake cost, false sharing, thresholds before adding
  more parallel work.
- **Rules total large but evenly spread:** Phase 6 exact moves give limited gain; Phase 7 is the
  only way to overlap rules with drawing.

Set an explicit target with Igor: desired FPS/frame pacing at the chosen Switch resolution and
quality. Do not assume 60 FPS if Step 0 shows it is not realistic; record the agreed target before
Phase 7.

---

## 4. Phase 6 — Exact CPU offload (rules and pictures stay identical)

Each subphase is independently committable, testable and measurable. Update decisions after each
one; do not stack unmeasured complexity.

### 4.1 Phase 6.1 — Parallel draw-list preparation

**Goal:** cut main-thread CPU spent between the end of the last rule step and `Stage.Render`, excluding
GL calls.

**Targets:** `DrawWorld` (`WorldView.cs`, `Landscape.cs`), pure transform/matrix work, primitive
emission, culling/visibility, look/colour calculations, static prop/tile/decor selection.

**Design:**

1. **Keep the serial path untouched** as the reference and fallback. Multi-thread path activates only
   when `_workers.Threads > 1` and the job count meets a calibrated threshold. Web/Switch-off use the
   serial path.
2. **Two-step frame model:**
   - **Main extraction/side effects:** walk the simulation, camera and UI state in today’s exact
     order; keep every random draw/decision, `Particles.Burst`/spawn, `Lamp` first-wins selection,
     shake/probe/audio/UI side effect, and any mutation on the main thread. Produce compact,
     indexed draw items into preallocated arrays. No worker may consume an iterator, ECS handle or
     mutable list while rules could touch it.
   - **Workers:** for each item/slice compute pure results: world matrix, primitive matrix, look
     bits/tint, visibility decision, and any pure transform sub-values. Workers read only the
     snapshot they are given and write to their own indexed output slots.
   - **Main commit:** in original item index order, reserve `MeshBatch` slots (or write into
     pre-reserved slots in a linear pass) and apply all draw state/commands. No worker calls
     `MeshBatch.Add`, `Reserve`, `Stage`, raylib or OpenGL.
3. **Primitive reservation:** mirror the existing `Stage.Add` pattern for primitives:
   - Main decides what is drawn and in which order, and reserves `MeshBatch` places (`Reserve(tint,
     look)`).
   - Workers compute `Matrix4x4` for each reserved place.
   - Main or workers write matrices via `MeshBatch.SetMatrix(index, matrix)`; indices are disjoint.
   - For opaque and transparent items, the order of reserved indices must equal today’s insertion
     order exactly.
4. **Do not parallelize order-sensitive state:** lights (`Lamp`), `Drain`/`Mood`/`Flash`, camera
   setup, tile state affecting later draw decisions, and anything mutating `_particles`, `_random`,
   `Probe` or UI state stays on the main thread. Pure hash functions such as deterministic tile
   `Chance(x, y, salt)` may run on workers only if they read immutable inputs and produce the same
   output and the same ordering decision; simplest first version keeps decisions on main and only
   transforms/looks on workers.
5. **Fuse where possible:** currently a frame has enemy push inside rules, then draw-list work, then
   `Stage.Finish` poses, then GL. Multiple worker wake/join barriers per frame cost more on Switch
   than on PC. Prefer one combined parallel phase after all main extraction/reservations are ready,
   computing draw items and pose matrices together in the same `For` pass (or measure whether two
   passes are cheaper). Never call `Workers.For` inside another `For`.
6. **Memory/layout:**
   - Reuse per-slice output arrays and item arrays; grow only when count exceeds capacity.
   - Ensure no `Array.Resize` in the steady state once warmed up.
   - Group write ranges by slice so adjacent workers do not contend on the same cache lines; matrices
     in `MeshBatch` are laid out per instance, so assigning contiguous item ranges avoids false
     sharing across slots where possible.
   - Check that reading shared simulation arrays from multiple workers is read-only for the whole
     `For` duration; the rules are paused while draw preparation runs.
7. **Thresholds:** use/tune `MinPoses` and add per-job thresholds if needed. On Switch, zero
   minimums currently exist for poses/push because the owner wanted workers from the first enemy;
   they should not force waking workers for tiny draw batches where wake cost exceeds work. Measure
   both 0 and nonzero thresholds and keep the data.

**Tests and acceptance:**

- Unit/integration tests comparing serial vs parallel command output for fixed scenes, including
  shuffled slice order and forced small slices; assert identical item order, matrices (bitwise or
  documented float-identical), tints/looks and reserved indices.
- Screenshot regression at 1 vs 2/3/4 threads: title/select not affected; play scene with chase and
  above cameras; particle/effect-heavy scene; six window sizes from the existing screen suite.
  Prefer exact pixel comparison; if any float difference appears, treat it as a bug unless approved.
- Existing `tools/test.sh` groups, allocation tests, full-state/Checksum tests.
- Stress report shows `DrawWorld`, prepare, pose and frame p50/p95; Switch manual QA (normal and QA
  builds) checks smoothness and visuals.
- **Keep gate:** clear reduction in main-thread preparation CPU and frame p95 on the target Switch
  workload with no GPU regression. As a guide, around 10% of combined preparation cost is worth
  keeping; differences inside measurement noise are not.

**Likely touch points:** `src/Game.Engine/Stage.cs`, `MeshBatch.cs`, `WorldView.cs`,
`Landscape.cs`, `GameApp.cs`, new draw-list/job types in `Game.Engine`; possibly `Particles.cs`
interaction points. Keep `Game.Core` free of rendering types.

### 4.2 Phase 6.2 — Particles

**Goal:** remove particle bookkeeping and cube matrix generation from the main thread when the
particle count justifies it.

**Current behavior:** `Particles` uses one xorshift `_random`; `Add`/`Burst` consume random numbers
and append bits; `Advance(dt)` integrates each live bit and swap-removes dead entries while walking
backwards; `Draw(stage)` computes life-based size and rotation and calls `Stage.Cube` per particle.

**Design:**

- **Keep all spawning and random state on main.** `Add`, `Burst`, `Random` and event-triggered
  particle creation stay in the exact current call order. Workers never consume or seed RNG.
- **Advance:** snapshot live count and particle data, compute next position/velocity/life per index
  in parallel into scratch/preallocated output, then perform the same removal/compaction on main
  (or preserve exact swap-removal ordering). This keeps particle array order and future random
  behavior identical. Alternative first step if `Advance` is cheap: keep `Advance` on main and only
  parallelize `Draw` transform calculations.
- **Draw:** compute size, opacity, rotation matrices from a read-only snapshot on workers into
  indexed slots; main commits `Cube` draws in the existing index order through the 6.1 primitive
  path. No worker calls `Stage`.
- Keep particle count quality limits (`_quality.Particles`) and thresholds; skip parallel path for
  small counts.

**Tests and acceptance:**

- Compare serial vs parallel particle state/array order for fixed seeded sequences including
  deaths, swaps, bounce and varying dt; screenshots pixel-identical for burst/impact scenes.
- No allocations per frame once arrays are sized; Checksum unaffected (particles are visual only).
- Keep only if stress reports show particle advance + submission is a meaningful share (roughly
  2–3%+ of main frame on Switch). Otherwise fold useful pieces into 6.1 or drop.

### 4.3 Phase 6.3 — `FlowField.Build`

**Current behavior:** `FlowField.Build(map, target, avoidShock)` runs coordinate-compressed BFS over
64×64 cells into `_distance` and `_queue`, replacing the previous field. `Simulation` rebuilds at
start and whenever `StepCount % 10 == 0` and the target tile changed, inside the per-player loop
before `GridSystem`/`EnemySystem`. Consumers need the updated field during the same step (enemy
steering, spawners, events). Co-op has at most four independent player fields.

**6.3a — Parallel co-op fields (exact, low risk):**

- After the player movement loop, collect rebuild requests for all players. Each request has a
  target tile derived from that player’s current position and map read-only input.
- Build each player’s `FlowField` on a separate worker slice/job in parallel (one job per player or
  a job that writes indexed own-field buffers). Fields are distinct objects, map is read-only.
- Commit/use fields before `EnemySystem` as today. Verify individual fields are bit-identical to
  serial builds.
- Single-player Switch gets no gain from 6.3a alone.

**6.3b — Exact single-player overlap (preferred single-player approach):**

- Keep rule semantics identical: the new field is available before `EnemySystem` consumes it. No
  lazy/old field, no rebalance.
- After player movement determines a rebuild is needed, launch the BFS on a worker asynchronously.
- While it runs, main executes only work proven not to read `Player.Field`: currently `GridSystem.Run`
  (builds spatial grid) and `UltSystem.Cast` (and any other clearly independent sub-step verified
  by code/tests). Then join before `EnemySystem`.
- Requires an asynchronous/single-job facility:
  - Option A: extend `Workers` with a start/join handle for one detached slice job (worker-only, main
    does not join the work). The caller must complete it before any other `Workers.For` or pool use.
  - Option B: dedicated lightweight field lane/thread; on Switch this adds scheduling pressure on
    the three allowed cores, so prefer reusing existing workers or leave a helper idle if necessary.
  - Ensure nested-`For` guard, exception propagation, and disposal behavior remain sound. Never run
    an async field job concurrently with enemy separation `For` or pose `For`.
- Performance expectation: this overlaps BFS with main work instead of removing total CPU; benefit
  is bounded by `min(BFS time, independent main work time)`. If grid+ult work is much shorter than
  BFS, gain is small; keep only if measured.
- Add a contract test/assertion that `GridSystem` and `UltSystem.Cast` do not consume player fields;
  if future systems start reading fields during overlap, they must join first or be excluded.

**6.3c — Lazy/deferred field rebuild (semantic change, last resort):**

- Let enemies use the previous field until the async rebuild completes, or rebuild only on a fixed
  cadence. This takes BFS fully off the critical path but changes enemy paths, collisions, spawn
  positions, RNG call ordering and Checksums versus today’s rules.
- Requires explicit approval, a feature flag during validation, autopilot/seed balance runs,
  manual feel tests, new golden tests, and a decision entry explaining the rule change. Not
  recommended unless 6.3a/b fail and profiles prove BFS dominates enough to justify it.

**Tests and acceptance:**

- `FlowField` serial vs parallel oracle: compare all `_distance` entries, target, reachability and
  direction/farthest samples over many maps/targets/`avoidShock` cases.
- Full-state/Checksum equality across 1–8 threads and shuffled slice order for 6.3a and 6.3b; co-op
  4-player runs; allocation tests.
- Keep 6.3b only if stress shows a measurable reduction in the rules stage/main wait on Switch
  (guide: at least ~2% of main frame or a clear p95 improvement). Avoid rule changes for a few
  percent.

### 4.4 Phase 6 exit checklist

- Full `tools/test.sh` (rules, menus, run, graphics, rest) green.
- Stress on desktop and real Switch: 1 vs 3 threads, same fixed steps, identical Checksum; record
  stage medians/p95, CPU %, allocation and GC; normal and QA Switch builds checked manually.
- Update `docs/DECISIONS.md` with measured results and choices; update `docs/SWITCH.md` if stress
  request/options change.
- Regenerate normal/QA builds only after tests pass; keep web single-threaded.
- **Stop here if Switch meets the agreed target.** Otherwise decide whether remaining main cost is
  rules (Phase 7 candidate) or still draw/workers (tune Phase 6 before Phase 7).

---

## 5. Phase 7 — Rules and drawing in parallel (one-frame input delay)

**Precondition:** Phase 6 complete; Step 0/exit measurements show Switch still below the agreed
target and CPU-bound on rules/main thread, with GPU wait not dominant; Igor accepts the concept of
one frame of extra local input latency after trying a prototype. If the target is already met, do
not start Phase 7.

**Core idea:** run the deterministic fixed-step simulation on a dedicated simulation thread and
render from an immutable completed frame while the simulation advances the next frame. The main
thread keeps input, draw-list assembly, posing, OpenGL and panel drawing. Because input sampled during
frame N cannot affect simulation that has already run ahead, local input is applied on the next
tick: one frame (roughly one simulation/display tick at 60 FPS) of added local latency.

### 5.1 Thread and core model

**Switch (3 allowed cores / 3 game threads):**

- Core 0: main thread — platform events, local input sampling, draw-list assembly, `Stage.Finish`,
  `Stage.Render` (OpenGL), `PutOnScreen`, version label, audio/vibration dispatch.
- Core 1: simulation thread — owns all simulation state, runs fixed steps, builds/publishes frame
  packets, handles rule events and commands.
- Core 2: helper worker — shared parallel resource. It can help simulation (enemy push/field
  parallel work) or drawing (pose/draw-list slices), not both simultaneously unless scheduled via a
  shared work queue. Choose static assignment or a small shared task queue based on measurements;
  never oversubscribe beyond the three allowed cores.

**Desktop:** main + simulation + remaining workers; likely needs generalization of `Workers`.

**Browser:** unchanged single-threaded loop. No pipeline, no workers.

**Workers refactor needed:** current `Workers.For` is synchronous and assumes the caller participates
and blocks. Generalize so either:
- `Workers` supports a coordinator thread that is not the main thread (simulation thread coordinates
  rules jobs; main does not call `For` during that time), and/or
- a dedicated simulation thread uses a helper pool while main uses available helper slots via a
  deterministic scheduler.

Keep existing `Workers.For` behavior/tests working for callers; make the new scheduler a separate
mode or additive API. Nesting guard, first-error propagation, disposal, affinity/pinning and core
reporting must still work. Only one thread ever calls `For` on a given worker set at a time.

### 5.2 Frame handoff and packet model

- Preallocated **triple-buffer frame slots** (three immutable `FramePacket`s) with atomic
  ready/latest/published flags or sequence counters; no locks in the hot path. Main reads only a slot
  marked complete; simulation writes only a slot not currently held by main.
- **`FramePacket` contents** (compact structs, no object graphs):
  - simulation tick/time, previous/current interpolation data for local/remote players and enemies;
  - pose/animation inputs (model/form/clip/time/scale), transforms for dynamic objects;
  - world effect/zone/area/projectile/pickup/entrance/weather state needed for drawing;
  - particle events/inputs needed by main/helper (or emit particle cues; main owns visuals/RNG to
    preserve current visual randomness order if desired);
  - HUD/card/decision/outcome/message state, shake state and local player mapping;
  - once-only sound/vibration/UI events produced by rules since the previous packet;
  - Checksum/status for diagnostics.
- **Main thread** turns packet state into the current frame’s draw list (using Phase 6.1
  parallel preparation with whichever helper is available), poses, GL rendering, panel and audio.
- **Backpressure:** simulation may be at most one published packet ahead of the frame being drawn
  (or a bounded ring). Main consumes newest completed tick; if simulation is slower, main repeats
  latest packet/interpolates and does not race; if main is slower, simulation blocks/sleeps on
  available slot (no unbounded lead). Handle catch-up steps exactly per fixed-step accumulator.
- **Interpolation:** main holds the last two packets and interpolates positions/camera at display
  rate using the same alpha rules as today. Packets include previous positions; no mutation of the
  packet after publication.

### 5.3 Input, commands and determinism

- Local input is sampled on main during draw frame N. Convert to `InputSnapshot`/commands and stamp
  with the next simulation tick not yet executed (or a bounded tick delta); enqueue through an
  SPSC command ring to the simulation thread.
- Rules consume immutable tick-stamped commands. No wall clock, no “latest input” race, no drawing
  feedback. `Roll`/`Ult` one-shot flags remain deterministic per tick.
- Co-op: network inputs/commands already travel with ticks/session ordering; ensure every device
  applies each command on the exact same tick. Mixed native/web co-op must be tested. Web remains
  single-threaded and immediate; the protocol, not the render pipeline, defines which tick a command
  applies on. If mixed-platform local input queueing creates unfairness or mismatch, adopt a uniform
  input queue contract for co-op and document it.
- Menus/pause/decisions/results:
  - Outside active play, use explicit synchronization: simulation stops at a handshake/barrier; main
    draws the frozen packet and sends UI/card choices back as commands/events; simulation resumes.
  - Pause, level-up card selections, deals, room changes and co-op waiting screens must not race
    mutable sim state. Any transition tears down pipeline or waits for a clean handshake.
- Determinism contract:
  - For any fixed list of `(tick, InputSnapshot)` commands, full state and Checksum must match
    across 1–8 threads, shuffled slices and arbitrary frame pacing/jitter.
  - Add a reference test proving the pipelined run equals a serial run fed the same tick-delayed
    command schedule (the deliberate one-tick delay is explicit, not hidden drift).
  - Never move RNG or rule ordering into workers; parallel slices remain indexed writes.
- Audio/vibration events are emitted by simulation once and consumed once by main; avoid snapshot
  diff logic firing twice or missing events. Extra audio latency is at most the handoff frame;
  mention it in manual QA.

### 5.4 Lifecycle, errors and fallback

- Startup: create simulation thread/packets after content/world load; handshake ready.
- Shutdown: stop/cancel simulation loop, close queues, join thread, dispose workers; safe repeated
  calls.
- Simulation exception: capture first exception, wake main, show existing fatal/error path, never
  deadlock waiting on a dead thread.
- Runtime fallback: if pipeline disabled, workers==1, browser, or handshake fails, use Phase 6
  synchronous frame model. Keep the fallback path tested and intact.
- Stress mode must be able to run the pipeline with fixed steps and input script, report Checksum
  and both thread stages, and support no-GL verification if applicable.

### 5.5 Tests and acceptance gates

1. **Unit tests:** frame ring/triple buffer state transitions, tick-stamped command ring, slot
   backpressure, shutdown/error paths, deterministic scheduling with fake clock.
2. **Determinism:** long fixed-input stress (multiple maps, cards/events/bosses, co-op 4 players)
   comparing full state/Checksum across 1–8 threads, shuffled slices and injected frame jitter.
3. **Race/deadlock stress:** deliberately slow main and slow simulation, repeated high-frequency
   runs, no hangs/allocations in steady state; assertions that published packets are immutable.
4. **UI/scene transitions:** pause, resume, cards, deals, results, map transitions, co-op lobby/wait,
   rotation/window resize; screenshots/interpolation at 60/120 FPS display.
5. **Regression:** full `tools/test.sh`, allocation tests, existing serial tests unchanged.
6. **Switch manual:** input feel, card selection, bosses/crowds, audio/vibration timing, 10-minute
   run, handheld/docked, thermal; normal and QA builds.
7. **Quantitative gate:** pipeline must deliver a clear improvement over Phase 6 on the agreed
   Switch workload (frame time/p95 enough to reach target FPS) without checksum divergence or
   pacing regressions. If gain is marginal or input latency feels bad to Igor, discard it and keep
   Phase 6 behavior.
8. **Prototype first:** implement behind an internal/experimental switch (e.g. measurement flag or
   QA-only setting) before exposing UI; only enable automatically on Switch after acceptance and
   docs decision entry.

---

## 6. Rollout, documentation and maintenance

- **Decision entries:** after every phase/subphase add a short Portuguese `DECISIONS.md` entry with
  what changed, measurements (Switch and desktop), Checksum results and decision (keep/drop/default).
- **Tuning values:** any new threshold/minimum/slice or switch belongs in `content/*.json` with a
  line comment explaining it (Ajustes lists JSON values; tests enforce commented tuning), unless it
  is a build/platform constant.
- **Tests before commit:** run the relevant group during work and full `tools/test.sh` before
  declaring a phase done; keep commits small and compiling.
- **Docs:** update `CLAUDE.md` commands only if new stress/QA options are added; update
  `docs/SWITCH.md` for new `stress.txt` fields or console instructions.
- **Artifacts/versioning:** after accepted changes and tests, generate normal and QA builds using
  the existing Makefile switch/QA targets; version strings are derived automatically from commit
  and already shown in web/native label/NACP/log. Never create public links unless explicitly asked.
- **No web threading:** web build remains one thread; verify `Game.Web` still passes one-thread
  defaults and no worker files are introduced.
- **Keep docs current:** if code structure changes (e.g. `Workers` async API, packet types), update
  this document’s file paths and architecture notes.

---

## 7. Execution checklist

1. **Step 0:** add split timers/optional stress fields; collect Switch + desktop baselines; classify
   GPU vs CPU bottleneck; record target FPS/resolution/quality with Igor; write decision note.
2. **6.1:** parallel draw-list prep with ordered indexed commit and serial fallback; pixel/checksum
   tests; measure on Switch; keep only if clear gain.
3. **6.2:** particles (spawning/RNG on main; advance/draw prep parallel); measure; keep only if
   worthwhile or fold into 6.1.
4. **6.3a/b:** exact parallel/overlapped FlowField rebuilds; 6.3c lazy field only with explicit
   approval + rebalance; measure.
5. **Phase 6 exit:** full suite, Switch normal/QA manual QA, stress checksum/alloc reports, decision
   entries; **stop if target met**.
6. **Phase 7 prototype:** pipeline behind flag, packet/ring/state machine, determinism and stress
   tests; measure Switch and latency with Igor; keep/enable only if it clearly beats Phase 6 and
   feels good; otherwise rollback to Phase 6 and document why.
