# Spark Engine

A Unity-like, **3D-only** game engine built around one rule the others do not have:

> **Spark ships no fixed graphics setting.** A game renders at the highest quality the *player's*
> machine can hold at the target frame rate — decided at runtime, on their hardware, with nothing
> for the game developer to configure.

Status: **milestone M0** — plan, architecture and a working engine skeleton. See
[docs/05-ROADMAP.md](docs/05-ROADMAP.md).

---

## The plan

| Document | What it covers |
|---|---|
| [docs/00-PLAN.md](docs/00-PLAN.md) | Vision, the two promises, scope, non-goals |
| [docs/01-ARCHITECTURE.md](docs/01-ARCHITECTURE.md) | Layers, projects, the frame, threading, determinism |
| [docs/02-ADAPTIVE-GRAPHICS.md](docs/02-ADAPTIVE-GRAPHICS.md) | **Probe → Classify → Apply → Govern** |
| [docs/03-EDITOR-AND-WORKFLOW.md](docs/03-EDITOR-AND-WORKFLOW.md) | Panels, assets, play mode, build pipeline |
| [docs/04-SCRIPTING-API.md](docs/04-SCRIPTING-API.md) | The C# API a game developer writes against |
| [docs/05-ROADMAP.md](docs/05-ROADMAP.md) | Milestones M0–M8 with exit criteria |
| [docs/06-DECISIONS.md](docs/06-DECISIONS.md) | ADRs, including what was rejected and why |

## How adaptive graphics works

```
PROBE ──▶ CLASSIFY ──▶ APPLY ──▶ GOVERN ──┐
 ▲                                        │  every frame, from real frame times
 └────────────────────────────────────────┘
```

1. **Probe** — `EnvironmentHardwareProbe` + `IRenderBackend.QueryDeviceCapabilities()` produce a
   `HardwareProfile` (CPU, cores, RAM, GPU, VRAM, battery).
2. **Classify** — `QualityScaler` scores it 0–100 and maps it to `Minimal…Ultra`.
3. **Apply** — the tier's row of `engine-data/quality-tiers.json` becomes live `QualitySettings`
   (render scale, shadows, MSAA, lights, draw distance, particles, target frame rate, pixel budget).
4. **Govern** — `FrameGovernor` keeps an EWMA of frame time and pulls the cheapest lever that
   recovers the budget: render scale → particles → shadow resolution → shadows → lights → MSAA →
   drop a tier. With headroom for a full second it climbs back, and can raise the tier.

The whole subsystem is data-driven and GPU-free, so it is unit-tested and runs headless.
There is no default quality constant anywhere in the codebase.

## Layout

```
src/Spark.Core/            math, ids, events, pooling
src/Spark.Rendering/       IRenderBackend, NullRenderBackend, probe, scaler, governor
src/Spark.Engine/          GameObject, Component, Transform, Scene, EngineLoop, Time
src/Spark.ProjectFormat/   *.sparkproj / *.sparkscene — plain JSON
src/Spark.Editor/          headless editor model: hierarchy, inspector, undo, play mode
src/Spark.Runtime/         GameHost — what runs on the player's machine
src/Spark.Cli/             the `spark` command
tests/Spark.Tests/         test suite (no NuGet, runs with just the SDK)
engine-data/               quality-tiers.json — the graphics policy, as data
samples/CubeSample/        a project with a scene and two scripts
tools/validate_repo.py     repo-level checks; runs in CI on every change
```

Dependencies point downward only. `Spark.Core` knows nothing about scenes; `Spark.Engine` knows
nothing about Vulkan; the editor and the game runtime are siblings.

## Building

Requires the **.NET 8 SDK**. There are no NuGet dependencies — a clean clone builds offline
([ADR-002](docs/06-DECISIONS.md)).

```bash
dotnet build Spark.sln
python3 tools/validate_repo.py     # repo-level checks, no SDK needed
dotnet run --project tests/Spark.Tests
```

```bash
# how would THIS machine be classified?
dotnet run --project src/Spark.Cli -- doctor

# run the sample headless; --speed simulates the machine (1.0 = mid-range GPU)
dotnet run --project src/Spark.Cli -- run samples/CubeSample --frames 600 --speed 0.3 --verbose
dotnet run --project src/Spark.Cli -- run samples/CubeSample --frames 600 --speed 5.0

# scaffold a project
dotnet run --project src/Spark.Cli -- new MyGame
```

`spark run` prints the tier it chose, then the frame times, then every adjustment the governor made.
Run it at `--speed 0.3` and again at `--speed 5.0` and the tier, render scale and frame time all
differ — from the same build. That is the whole point.

## What works today, and what does not

| | |
|---|---|
| ✅ Core math, ids, event bus, pooling | Implemented |
| ✅ Scene graph, components, full lifecycle, fixed-step loop | Implemented |
| ✅ **Adaptive graphics: probe → classify → apply → govern** | Implemented, data-driven |
| ✅ `NullRenderBackend` — the engine runs with no GPU | Implemented |
| ✅ Project/scene JSON load and save, round-tripping | Implemented |
| ✅ Editor application model (headless), undo/redo, play mode | Implemented |
| ✅ `spark` CLI: `new`, `open`, `build`, `run`, `doctor` | Implemented |
| ⚠️ Editor UI (window, panels, gizmos) | Models only — toolkit not chosen ([ADR-007](docs/06-DECISIONS.md)) |
| ❌ A backend that draws pixels | Not started; M1 |
| ❌ Physics solver, audio, animation, particles | Interfaces only; M3–M6 |

Nothing renders yet. `NullRenderBackend` models frame *cost* without drawing, which is what lets the
engine, the tests and the whole adaptive loop run on a machine with no GPU at all.

## Verification

Two layers, because they check different things:

**`python3 tools/validate_repo.py`** — runs anywhere, no SDK needed. 620 checks over the real files:
the solution graph and every `ProjectReference`, the offline-build rule (no `PackageReference`), the
quality table's invariants (the same ones `QualityTable.Validate` enforces at runtime, plus a
cross-check that every JSON key maps to a real C# property — `System.Text.Json` silently ignores
typos), that every component named in a scene resolves to a real class, that every referenced type
and `using` resolves, that delimiters balance, that namespaces match folders, and that every doc link
resolves.

**`.github/workflows/ci.yml`** — the real check. `dotnet build` on Ubuntu, Windows and macOS, then
`tests/Spark.Tests` (34 tests: 4 math, 8 quality classification, 5 governor, 2 backend cost,
7 engine, 2 scene, 1 project, 3 editor, 2 end-to-end), then
`spark run` at `--speed 0.3` and `--speed 5.0` from the same build.

Compiling the C# requires the .NET SDK, which is not present in every environment — where it is
missing, only the first layer runs and that is stated rather than papered over.

---

*For personal use.*
