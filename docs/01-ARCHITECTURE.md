# Architecture

## 1. Layers

```
┌────────────────────────────────────────────────────────────────────────┐
│  TOOLS      spark CLI (new / open / build / run / doctor)              │
│             src/Spark.Cli                                              │
├───────────────────────────────┬────────────────────────────────────────┤
│  EDITOR                       │  GAME RUNTIME                          │
│  src/Spark.Editor             │  src/Spark.Runtime                     │
│  Hierarchy, Viewport,         │  Headless + windowed game host         │
│  Inspector, Console, PlayMode │  Boots a built project, runs the loop  │
├───────────────────────────────┴────────────────────────────────────────┤
│  PROJECT FORMAT   src/Spark.ProjectFormat                              │
│  *.sparkproj / *.sparkscene / *.sparkprefab  (plain JSON, versioned)   │
├────────────────────────────────────────────────────────────────────────┤
│  ENGINE           src/Spark.Engine                                     │
│  GameObject · Component · Transform · Scene · SceneManager             │
│  EngineLoop · Time · Physics · Input · Camera · Renderer components    │
├────────────────────────────────────────────────────────────────────────┤
│  RENDERING        src/Spark.Rendering                                  │
│  IRenderBackend · HardwareProbe · QualityScaler · FrameGovernor        │
│  NullRenderBackend (default, headless) · future Vulkan/DX12/Metal      │
├────────────────────────────────────────────────────────────────────────┤
│  CORE             src/Spark.Core                                       │
│  Math (Vector3, Quaternion, Matrix4x4, Mathf) · IDs · EventBus · Pool  │
└────────────────────────────────────────────────────────────────────────┘
```

**Dependency rule:** arrows point downward only. `Spark.Core` knows nothing about scenes;
`Spark.Engine` knows nothing about Vulkan; the editor and the game runtime are siblings that share
the engine but never reference each other.

```
Spark.Cli ──▶ Spark.Editor ──▶ Spark.ProjectFormat ──▶ Spark.Engine ──▶ Spark.Rendering ──▶ Spark.Core
   │                                                         ▲
   └────────────────▶ Spark.Runtime ─────────────────────────┘
```

## 2. Why C# on .NET

Chosen by the project owner; recorded with its consequences in
[06-DECISIONS.md](06-DECISIONS.md) (ADR-001).

- **Same language as Unity scripting**, so the API can feel familiar (`Awake/Start/Update`).
- **The SDK is the build system.** `dotnet build` / `dotnet publish` already produce
  self-contained desktop apps — Spark does not need its own compiler or packager.
- **Cross-platform** on Windows, Linux, macOS from one codebase.
- **Cost:** GC pauses and no direct GPU access from managed code. Both are contained:
  gameplay allocations are pooled, and all GPU work lives behind `IRenderBackend` in native code.

## 3. Object model

Unity-shaped on purpose:

```
Scene
 └── GameObject (name, tag, layer, active)
      ├── Transform      (always exactly one; position/rotation/scale + parent/children)
      ├── Camera         (0..n)
      ├── Light          (0..n)
      ├── MeshRenderer   (0..n)
      └── YourScript : Component
```

- `GameObject` is a bag of components plus a `Transform`. No inheritance trees of game classes.
- `Component` is the only base class a developer derives from.
- Scenes are flat lists of GameObjects with a parent index; hierarchy is rebuilt on load. This makes
  the JSON trivially diffable and load order deterministic.

## 4. The frame

```
EngineLoop.Tick(wallClockNow)
 ├─ 1. Time.BeginFrame()                     // deltaTime, time, frameCount
 ├─ 2. InputSource.Poll()                    // buffered, snapshot per frame
 ├─ 3. while (accumulator >= fixedDelta)     // FixedUpdate, deterministic, N times max
 │        Physics.Simulate(fixedDelta)
 │        components.FixedUpdate()
 ├─ 4. components.Update()                   // in registration order
 ├─ 5. components.LateUpdate()               // camera follow, IK
 ├─ 6. Render:
 │        RenderPipeline.Cull(scene, camera) → DrawCommands
 │        FrameGovernor.Update(frameStats)   → QualitySettings for NEXT frame
 │        backend.Submit(commands, settings)
 └─ 7. Time.EndFrame()                       // publish measured frame time
```

**Threading model (v1):** single simulation thread. The render backend may own its own threads
internally; the engine hands it an immutable `RenderFrame` and moves on. Job scheduling and
data-oriented ECS are explicitly deferred (ADR-005) — a GameObject model plus one thread is what
makes the engine *easy*, and it is fast enough for Spark's target: indie-scale 3D games.

## 5. Determinism

- Physics and `FixedUpdate` run on a fixed timestep accumulator (`0.02 s`, max 5 catch-up steps).
- Wall clock is only read in `Time.BeginFrame`; nothing else touches `DateTime`.
- RNG is an explicit `System.Random` instance owned by the scene, seeded and saveable.
- No LINQ in per-frame hot paths (allocation); `foreach` over `List<T>`/`Span<T>` only.

## 6. Testability

Every boundary is an interface so the engine runs with zero hardware:

| Interface | Headless implementation | Real implementation |
|---|---|---|
| `IRenderBackend` | `NullRenderBackend` | Vulkan / DX12 / Metal (planned) |
| `IHardwareProbe` | `FixedHardwareProbe` | `EnvironmentHardwareProbe` |
| `IWindow` | `HeadlessWindow` | platform window (planned) |
| `IInputSource` | `ScriptedInput` | OS input (planned) |

Consequence: `spark run` works on a machine with no GPU, and CI can run the whole engine.

## 7. What is real vs. skeleton today

| Subsystem | State |
|---|---|
| Core math, IDs, event bus | **Implemented** |
| Scene graph, components, lifecycle, fixed-step loop | **Implemented** |
| Adaptive graphics (probe → classify → apply → govern) | **Implemented**, data-driven |
| Project/scene JSON load & save | **Implemented** |
| Editor application model (headless) | **Implemented** |
| Editor UI (window, panels, gizmos) | Interface only — no backend chosen yet |
| Render backend that draws pixels | **Not started** — `NullRenderBackend` only |
| Physics | Interfaces + gravity integration only |
| Audio, particles, animation | Not started |
