# Spark Engine — Master Plan

**Codename:** Spark
**One-line goal:** a Unity-like, 3D-only game engine that is *easy to build games with*, and whose
**graphics quality is never fixed — it is derived from the machine the game actually runs on.**

---

## 1. Why this engine exists

Unity's value is not its renderer. It is:

1. A **GameObject + Component** model you can understand in an afternoon.
2. A **visual editor** where you assemble a scene instead of writing a program.
3. A **build button** that turns a project into something you can hand to a player.

Spark copies exactly those three things and deliberately does *not* try to out-render Unreal.
Instead Spark's differentiator is requirement #4:

4. **The engine never hardcodes a graphics target.** A game authored on a high-end machine must
   look "as good as this computer can handle" on a 10-year-old laptop, an integrated-GPU office
   machine, and a handheld — with no work from the game developer.

### Non-goals (explicit)

| Not doing | Why |
|---|---|
| 2D engine | Scope control. 3D only, forever, in v1. |
| AAA cinematic rendering (Lumen/Nanite class) | Contradicts "runs on the user's computer". |
| Visual scripting graph | Scripts are plain C#. Fewer systems, less to maintain. |
| Multiplayer networking in v1 | Additive later; core is designed to allow it. |
| Mobile/AR/VR in v1 | Desktop (Windows/Linux/macOS) first; web export later. |

---

## 2. The two promises Spark makes

### Promise A — "Easy to build"
A developer goes from *nothing* to *playable 3D game* in under an hour:

```
spark new MyGame            # project + sample scene + one script
spark open MyGame           # editor
spark build MyGame          # shippable game folder
```

Enforced by these rules:

- **Everything is a file you can read.** Projects, scenes, prefabs and settings are plain JSON
  (`*.sparkproj`, `*.sparkscene`, `*.sparkprefab`). No binary blobs, no proprietary databases,
  git-friendly diffs, hand-editable.
- **One concept per system.** Scene → GameObject → Component. No modes, no "editor vs runtime
  object" split, no asset database to reimport.
- **Defaults that work.** A new project already has a camera, a light, a ground plane and a
  player controller. Deleting things is easier than discovering them.
- **No native build step for the developer.** Scripts are C# compiled by the .NET SDK; the engine
  core is a managed library. Native code exists only inside the optional render backend.

### Promise B — "Graphics depend on the user's computer"
There is **no** `Graphics Quality = Ultra` setting that Spark ships as the default, because there
is no default. See [02-ADAPTIVE-GRAPHICS.md](02-ADAPTIVE-GRAPHICS.md) for the full design. Summary:

- **No hardcoded graphics.** Quality is a *derived value*: `quality = f(hardware, frame-time history)`.
- **Probe → Classify → Apply → Govern.** At startup Spark measures the machine, maps it to a tier,
  and then *keeps measuring* every frame, nudging render scale and effects up or down to hold the
  target frame rate.
- **The developer authors ranges, not settings.** A material or effect declares "I cost this much";
  the runtime decides whether the current machine can afford it.
- **Graceful floor.** On the weakest supported machine Spark still renders — lower resolution,
  no shadows, fewer lights — rather than refusing to start.

---

## 3. Scope of v1.0 ("Spark One")

**In:**
- 3D scene graph, transforms, cameras, lights, skinned + static meshes.
- C# scripting with the Unity-shaped lifecycle (`Awake/Start/Update/FixedUpdate/LateUpdate/OnDestroy`).
- Prefabs, scenes, tags, layers, simple physics (rigidbody + primitive colliders + raycasts).
- Editor: hierarchy, viewport, inspector, project view, console, play/pause/step.
- Adaptive graphics subsystem (this is a first-class module, not a setting).
- Project build pipeline to self-contained desktop executables.

**Out:** terrain, animation state machines beyond clips + blending, particles beyond a basic system,
audio beyond clips + mixers, navmesh, scripting hot-reload (planned for v1.1).

---

## 4. Product principles (used to settle arguments)

1. **Managed first, native only where unavoidable.** Rendering is the only mandatory native layer.
2. **The core must run headless.** If a subsystem needs a window or a GPU to be tested, it is
   designed wrong. This is why `NullRenderBackend` exists and is the default in CI.
3. **Every subsystem is behind an interface.** `IRenderBackend`, `IAudioBackend`, `IInputSource`,
   `IWindow`, `IHardwareProbe`. Swap them for tests, for new platforms, for the editor.
4. **Deterministic simulation.** Fixed timestep physics, seeded RNG, no wall-clock in gameplay code.
5. **Fail loud in the editor, fail soft in a shipped game.** A shipped game degrades quality; it
   never crashes because a machine is too weak.

---

## 5. Document map

| Doc | Contents |
|---|---|
| [00-PLAN.md](00-PLAN.md) | This file — vision, scope, principles |
| [01-ARCHITECTURE.md](01-ARCHITECTURE.md) | Layers, projects, data flow, threading model |
| [02-ADAPTIVE-GRAPHICS.md](02-ADAPTIVE-GRAPHICS.md) | The "graphics depend on the machine" design |
| [03-EDITOR-AND-WORKFLOW.md](03-EDITOR-AND-WORKFLOW.md) | Editor UI, asset workflow, build pipeline |
| [04-SCRIPTING-API.md](04-SCRIPTING-API.md) | The C# API a game developer actually writes against |
| [05-ROADMAP.md](05-ROADMAP.md) | Milestones M0–M8 with entry/exit criteria |
| [06-DECISIONS.md](06-DECISIONS.md) | Architecture decision records and rejected alternatives |

Code layout and how to build what exists today: [../README.md](../README.md).
