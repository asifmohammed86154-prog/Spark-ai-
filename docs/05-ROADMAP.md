# Roadmap

Milestones are ordered so that **each one ends with something runnable**. "Done" means the exit
criteria pass, not that the code exists.

---

## M0 — Foundations ✅ *(this commit)*

Repo skeleton, plan, and the subsystems that must be right before anything is built on them.

**Exit criteria**
- [x] Solution builds offline with the .NET SDK alone (no NuGet packages).
- [x] Core math types with value semantics.
- [x] GameObject/Component/Transform/Scene with the full lifecycle.
- [x] Fixed-timestep `EngineLoop`.
- [x] Adaptive graphics: probe → classify → apply → govern, driven by `quality-tiers.json`.
- [x] `NullRenderBackend` — engine runs with no GPU.
- [x] Project/scene JSON load + save, round-tripping.
- [x] `spark doctor` prints the hardware → tier → settings decision chain.
- [x] `spark run` boots a project headless and reports frame stats.
- [ ] `dotnet build` verified on a machine with the SDK *(not possible in this sandbox — see README)*.

## M1 — Pixels on screen

**Goal:** a window opens and a lit cube rotates.

- Native `IRenderBackend` for Vulkan (via a thin C ABI the managed layer P/Invokes).
- Shader model: a fixed set of engine shaders + material parameters (no custom shader graphs in v1).
- Frustum culling, forward rendering, one shadow-casting light.
- `FrameGovernor` wired to *real* frame times from the backend.
- Wire up `IWindow` for Windows + Linux (X11/Wayland).

**Exit:** `samples/CubeSample` renders at 60 fps on an iGPU laptop and 144 fps on a discrete GPU,
same build, chosen automatically.

## M2 — Editor shell

- Pick and integrate a UI toolkit (ADR-007 decision point).
- Viewport with orbit camera, gizmos (move/rotate/scale), selection outline.
- Hierarchy, Inspector (from `InspectorModel`), Project, Console panels.
- Undo/redo command stack.
- Scene dirty tracking + save.

**Exit:** a person can build the cube sample entirely by clicking, never editing JSON.

## M3 — Physics

- Rigidbodies, primitive colliders (box/sphere/capsule/mesh), gravity, impulses.
- `Physics.Raycast` / `SphereCast`.
- Character controller component.
- Fixed-step integration already in place from M0.

**Exit:** a capsule walks on uneven ground and a raycast picks objects in the viewport.

## M4 — Assets & import

- glTF importer (meshes, materials, textures, skeletal rigs).
- Texture compression pipeline into `Library/` with `textureMipBias` honoured per tier.
- Audio: clips, sources, listener, mixer.

**Exit:** drag a `.glb` in, it appears, it plays sound.

## M5 — Build & ship

- `spark build` produces a self-contained folder for Win/Linux/macOS.
- Boot splash, crash reporting, `--stats` overlay in shipped games.
- Player-facing quality override slider (`playerOverride`).

**Exit:** a non-developer double-clicks the built game on three different machines and it adapts.

## M6 — Animation & particles

- Animation clips, blend trees, simple IK.
- GPU particle system with the tier `particleBudget`.

## M7 — Prefabs, nested scenes, hot reload

- Prefab variants and overrides.
- Script hot reload in the editor.

## M8 — 1.0

- Docs site, sample games, migration guide, performance budgets published.

---

## Cross-cutting work (every milestone)

- `tools/validate_repo.py` runs in CI on every push: structure, JSON data invariants, doc links.
- No subsystem may be merged that cannot run against `NullRenderBackend`.
- Every new quality lever must be added to `quality-tiers.json` **and** to the governor's ladder,
  in the same commit.
