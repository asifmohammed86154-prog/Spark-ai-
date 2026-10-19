# Adaptive Graphics — "quality depends on the user's computer"

This is Spark's defining subsystem. The rule is simple and absolute:

> **Spark ships no fixed graphics setting.** A game never renders at a quality the author picked.
> It renders at the highest quality the *player's* machine can hold at the target frame rate.

---

## 1. The four stages

```
        ┌──────────────┐   ┌──────────────┐   ┌──────────────┐   ┌──────────────┐
        │  1. PROBE    │──▶│ 2. CLASSIFY  │──▶│  3. APPLY    │──▶│  4. GOVERN   │
        └──────────────┘   └──────────────┘   └──────────────┘   └──────┬───────┘
         what is this      score 0..100       QualityTier       every frame,
         machine?          → tier             → RenderSettings  nudge up/down
                                                                      │
                    └────────────────────────────────────────────────┘
                                  feedback loop (frame times)
```

| Stage | Class | Runs | Output |
|---|---|---|---|
| Probe | `HardwareProbe` / `IHardwareProbe` | once at startup (+ on device change) | `HardwareProfile` |
| Classify | `QualityScaler.Classify` | once at startup | `QualityTier` |
| Apply | `QualityScaler.BuildSettings` | on tier change | `QualitySettings` |
| Govern | `FrameGovernor.Update` | every frame | adjusted `QualitySettings` |

All four are pure managed code with no GPU dependency, which is why the whole subsystem can be
unit-tested and run headless (`NullRenderBackend`).

---

## 2. Stage 1 — Probe

`HardwareProfile` is the machine's résumé:

| Field | Source (today) | Source (with a real backend) |
|---|---|---|
| `CpuName` | `RuntimeInformation` / env | same |
| `CpuLogicalCores` | `Environment.ProcessorCount` | same |
| `SystemMemoryGb` | `GC.GetGCMemoryInfo().TotalAvailableMemoryBytes` | same |
| `GpuName` | unknown → `""` | `IRenderBackend.QueryDeviceCaps().DeviceName` |
| `VramGb` | unknown → `0` | backend query |
| `GpuScore` | lookup in `gpu-database`, else estimated from cores/memory | backend query + lookup |
| `IsBatteryPowered` | false | OS power state |
| `DisplayWidth/Height` | fallback 1280x720 | window/monitor query |

**Honest limitation, stated up front:** a managed process cannot enumerate GPUs portably without a
native call. So today `GpuName`/`VramGb` come from `IRenderBackend.QueryDeviceCaps()`, and until a
real backend (Vulkan/DX12) is wired up Spark uses the *conservative* estimate. That is the correct
failure direction: an unknown machine is treated as a weak machine and the governor relaxes upward
once frame times prove there is headroom.

Every field can be overridden for testing or for a user who knows better. The names are the
`Env*` constants on `EnvironmentHardwareProbe`:

```
SPARK_CPU_NAME="Intel Core i7-9700K"   SPARK_GPU_NAME="NVIDIA GeForce RTX 3060"
SPARK_CPU_CORES=8                      SPARK_VRAM_GB=12
SPARK_MEMORY_GB=16                     SPARK_SOFTWARE_RASTERIZER=0
SPARK_DISPLAY_WIDTH=1920               SPARK_ON_BATTERY=0
SPARK_DISPLAY_HEIGHT=1080
```

Pinning a tier outright is a *project* decision, not a machine one: set
`"graphics": { "mode": "Fixed", "fixedTier": "Medium" }` in the `.sparkproj`.

### GPU database

`engine-data/quality-tiers.json → gpuDatabase` maps GPU name substrings to a 0–100 score. Matching
is case-insensitive, longest-substring-wins, so `"RTX 4090"` beats `"RTX 40"` beats `"RTX"`. Unknown
cards fall back to estimation and the governor. The table is data, not code — it ships as a JSON
file the community can extend without recompiling.

---

## 3. Stage 2 — Classify

A weighted score, then thresholds:

```
score = 0.45 * gpuScore + 0.20 * cpuScore + 0.15 * memoryScore + 0.20 * vramScore
```

| Tier | Min score | Intended machine |
|---|---|---|
| `Ultra` | 85 | Modern discrete GPU, 16 GB+ |
| `High` | 68 | Mid discrete / strong iGPU |
| `Medium` | 48 | Older discrete, current iGPU |
| `Low` | 25 | Weak iGPU, old laptop |
| `Minimal` | 0 | Software rendering, ancient hardware |

Weights and thresholds live in `quality-tiers.json` under `classification`, not in code, so they can
be tuned per game without a rebuild.

---

## 4. Stage 3 — Apply

Each tier is a complete `QualitySettings` bundle. Current values:

| Setting | Minimal | Low | Medium | High | Ultra |
|---|---|---|---|---|---|
| `renderScale` | 0.50 | 0.70 | 0.85 | 1.00 | 1.00 |
| `shadowsEnabled` | no | no | yes | yes | yes |
| `shadowResolution` | 0 | 0 | 1024 | 2048 | 4096 |
| `antiAliasing` (MSAA) | 0 | 0 | 2 | 4 | 8 |
| `anisotropicFiltering` | 1 | 2 | 4 | 8 | 16 |
| `textureMipBias` (mips skipped) | 4 | 3 | 2 | 1 | 0 |
| `drawDistance` | 100 | 250 | 600 | 1200 | 3000 |
| `maxVisibleLights` | 1 | 2 | 4 | 8 | 16 |
| `postProcessing` | no | no | yes | yes | yes |
| `particleBudget` | 200 | 1000 | 5000 | 20000 | 60000 |
| `targetFrameRate` | 30 | 45 | 60 | 60 | 144 |
| `maxPixelCount` | 921 600 | 2 073 600 | 2 073 600 | 3 686 400 | 8 294 400 |

`maxPixelCount` is the resolution cap. Combined with `renderScale` this is how Spark keeps a
4K/240 Hz display from melting a weak machine: **output resolution is a budget, not an identity.**

`QualityScaler.Classify` enforces invariants:
- tiers must be ordered `Minimal → Ultra`;
- `renderScale` must be non-decreasing as tier rises;
- every field must be within a legal range (e.g. `renderScale ∈ [0.25, 2.0]`).
`tools/validate_repo.py` re-checks the same invariants over the JSON at build time, so the data file
can never drift out of sync with the code.

---

## 5. Stage 4 — Govern (the part that makes it real)

A static tier guess is not enough — a machine can be classified *Medium* and then thermally
throttle, or be misclassified because the GPU was unknown. So Spark closes the loop.

`FrameGovernor` keeps an exponentially-weighted moving average of frame time and compares it to the
budget (`1000 / targetFrameRate` ms):

```
ewma   = ewma * (1 - alpha) + frameMs * alpha          alpha = 0.10
budget = 1000 / targetFrameRate

if ewma > budget * 1.15  → sustained overshoot (3 consecutive samples) → scale DOWN
if ewma < budget * 0.80  → sustained headroom  (60 consecutive samples) → scale UP
```

**Levers, cheapest first.** Scaling down walks this ladder and stops at the first lever that recovers
budget, so the image degrades gracefully instead of all at once:

1. `renderScale` in −0.05 steps, floor 0.5 (or 0.25 below `Medium`).
2. `particleBudget` halved.
3. `shadowResolution` halved, then `shadowsEnabled = false`.
4. `maxVisibleLights` halved.
5. `antiAliasing` halved.
6. Finally, drop a whole `QualityTier` (which resets the ladder).

Scaling up walks the same ladder backwards but only after **1 second of proven headroom**, with
hysteresis (`0.80 * budget`) and a cooldown so quality can never oscillate visibly.

**Never below the floor.** The governor stops at `Minimal` with `renderScale = 0.25`. If the game
still cannot hold 30 fps there, Spark reports it in the console rather than shrinking further into
unreadability.

---

## 6. What the game developer writes

Nothing about hardware. Two optional attributes:

```csharp
[QualityCost(QualityFeature.PostProcessing)]   // skipped entirely below Medium
void Bloom() { ... }

[MinTier(QualityTier.High)]                    // whole GameObject hidden below High
class VolumetricClouds : Component { ... }
```

And one line in the project file to opt out of automation entirely for players who want control:

```json
{ "graphics": { "mode": "Adaptive", "playerOverride": true } }
```

`playerOverride: true` exposes a simple 5-step slider in the game's options menu that maps onto the
same tiers — the player still never configures 14 individual settings.

---

## 7. Observability

`spark doctor` prints the whole decision chain for the current machine:

```
Spark doctor
  CPU        : Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz (8 logical cores)  -> 56
  Memory     : 15.6 GB  -> 62
  GPU        : not identified (needs a native render backend, M1)  -> 28 [estimated]
  VRAM       : 0.0 GB  -> 0
  Composite  : 27.7  ->  tier Low
  Applied    : tier=Low scale=0.70 shadows=off msaa=0 lights=2 post=off particles=1000 target=45fps
```

Until a native backend can name the GPU (M1), most machines will show `[estimated]` and start
conservatively — then the governor climbs once frame times prove there is headroom.

In a running game, `F3` (editor) / `spark --stats` (runtime) shows live frame time, current tier,
render scale and which lever the governor last pulled.

---

## 8. Failure modes and how Spark behaves

| Situation | Behaviour |
|---|---|
| Unknown GPU | Treated conservatively (score from cores/memory); governor relaxes upward when frame times allow. |
| No GPU at all | `NullRenderBackend` + `Minimal`; game still runs, logic still ticks, nothing is drawn. |
| Battery / thermal throttle | Frame times rise → governor scales down automatically. |
| Player on a 4K display, weak GPU | `maxPixelCount` caps the backbuffer; `renderScale` does the rest. |
| Governor oscillating | Hysteresis band (0.80 / 1.15 × budget) + 1 s up-delay + cooldown. |
| Developer wants fixed quality | `"mode": "Fixed"` in the project file; governor disabled, tier pinned. |
