# Architecture Decision Records

Each ADR: the decision, why, and what it costs. Superseded ADRs stay here with a note.

---

## ADR-001 — C# on .NET 8 as the engine language · **Accepted**

**Decision.** The engine core, editor and game runtime are C# targeting `net8.0`. Native code is
permitted only inside render/audio backend implementations behind an interface.

**Why.**
- Matches Unity's scripting language, so the API can be familiar and existing skills transfer.
- The .NET SDK *is* a build system: `dotnet publish` already produces self-contained desktop apps, so
  Spark does not need to build a compiler, linker driver or packager.
- One codebase for Windows, Linux, macOS.
- Excellent tooling: nullable reference types catch whole bug classes at compile time.

**Cost / mitigation.**
- *GC pauses* → per-frame allocations are banned in hot paths; object pooling in `Spark.Core`.
- *No GPU access from managed code* → all GPU work behind `IRenderBackend` in native code (M1).
- *Runtime size* → self-contained publish is ~70 MB; acceptable for desktop games.

**Rejected alternatives.**
- **C++ + Vulkan** — best performance, but the developer-facing build story (compiling user scripts)
  becomes the hardest problem in the project, and it directly fights the "easy to build" promise.
- **Rust + wgpu** — strong safety, but no script-embedding story as smooth as C#, and a much smaller
  pool of contributors.
- **TypeScript + WebGPU** — fastest to a visible result, but a browser-shaped engine struggles to
  become a shipped desktop game.

---

## ADR-002 — Zero NuGet dependencies in `src/` · **Accepted**

**Decision.** No project under `src/` or `tests/` declares a `PackageReference`. Only the BCL.

**Why.** The engine must build from a clean clone with nothing but the SDK — offline, air-gapped, in
CI, in 2030 when a package has been deleted. Supply-chain surface stays at zero. `tools/validate_repo.py`
enforces this and fails the build if a `PackageReference` appears.

**Cost.** Hand-written math and JSON glue instead of libraries. That is a few hundred lines, and it is
code we would have written anyway for value-type control.

---

## ADR-003 — Adaptive graphics is a subsystem, not a setting · **Accepted**

**Decision.** Quality is *derived* from hardware and frame-time history
(see [02-ADAPTIVE-GRAPHICS.md](02-ADAPTIVE-GRAPHICS.md)). There is no default quality constant
anywhere in the codebase; `QualityTier` is always computed.

**Why.** This is the project's reason to exist. A "quality settings menu" would let a shipped game
run badly on a machine it could have run well on, and it pushes hardware knowledge onto every game
developer.

**Cost.** Every rendering feature must declare its cost, and every quality lever must exist in
`quality-tiers.json` *and* in the governor's ladder. Enforced in review and by the repo validator.

**Enforcement.** `Quality.Current` exposes read-only values to game scripts. There is no public
setter; the only writer is `FrameGovernor`.

---

## ADR-004 — Everything serialises to plain JSON · **Accepted**

**Decision.** `*.sparkproj`, `*.sparkscene`, `*.sparkprefab` are UTF-8 JSON with an integer
`format` version. No binary scene format, no embedded database.

**Why.** Diffable, mergeable, hand-editable, debuggable with any text editor, and trivially
validatable in CI. Binary formats are an optimisation for load time, which is not Spark's bottleneck
at indie scale.

**Cost.** Larger files and slower loads on huge scenes. Revisit only if a real project needs it;
the `format` version field leaves room for a binary variant later.

---

## ADR-005 — GameObject/Component, not ECS · **Accepted (v1)**

**Decision.** Classic `GameObject` holding a `List<Component>`, single simulation thread.

**Why.** It is the model the "easy to build" promise is made of, and it is what every Unity user
already knows. ECS buys frame time Spark does not need yet and costs enormous API complexity.

**Cost.** Cache-unfriendly iteration; ~10k active GameObjects is the practical ceiling.
`Component` is designed to be data-oriented-friendly later (state in fields, no per-frame
allocation), so an ECS renderer pass can be added without changing the scripting API.

---

## ADR-006 — No script execution order system · **Accepted**

**Decision.** Within a lifecycle phase, components run in registration order. Full stop.

**Why.** Unity's execution-order asset is a frequent source of confusion and non-determinism.
Anything that needs ordering belongs in `LateUpdate` (after gameplay) or `FixedUpdate` (physics).

**Cost.** Two scripts that genuinely need relative order must communicate explicitly. That is a
feature: it makes the dependency visible in code.

---

## ADR-007 — Editor UI toolkit deferred · **Open**

**Decision.** Not chosen yet. All editor panels are implemented as headless data models
(`HierarchyModel`, `InspectorModel`, `ViewportModel`, …) with no UI dependency, so the toolkit choice
is a rendering concern only.

**Candidates.**
| Option | For | Against |
|---|---|---|
| Avalonia (C#) | One language, real widgets, cross-platform | Not GPU-viewport-native; interop for the 3D view |
| Dear ImGui via native | Immediate mode, trivially fast viewport overlay | C ABI, no accessibility, widget set is thin |
| Custom GPU UI | Total control | A second engine to build |

**Decision needed by:** start of M2. Leaning Avalonia for panels + ImGui overlay for the viewport.

---

## ADR-008 — Render backend is native, chosen at runtime · **Accepted**

**Decision.** `IRenderBackend` is the only rendering abstraction. Vulkan first; DX12/Metal follow.
The managed engine never sees a GPU handle.

**Why.** Keeps the engine testable headless (`NullRenderBackend` is the default in CI) and lets one
build work on any GPU vendor — which is a prerequisite for ADR-003, since "adapts to the player's
machine" includes "adapts to whichever vendor's driver they have".

**Cost.** A C ABI boundary and marshalling on every submit. Mitigated by passing a pointer to a
serialised `RenderFrame` once per frame rather than per draw call.
