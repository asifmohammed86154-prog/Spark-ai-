# Scripting API

The API a game developer writes against. It is intentionally close to Unity's, because the point is
a short learning curve — but it is *Spark's* API, not a reimplementation, and the differences are
deliberate (noted inline).

## 1. Hello cube

```csharp
using Spark.Engine;

public class SpinCube : Component
{
    [SerializeField, Range(0f, 360f)]
    public float DegreesPerSecond = 45f;

    public override void Start()
    {
        Log.Info($"{GameObject.Name} spinning at {DegreesPerSecond} deg/s");
    }

    public override void Update()
    {
        Transform.Rotate(0f, DegreesPerSecond * Time.DeltaTime, 0f);
    }
}
```

That is the whole program. Attach it in the inspector, press `F5`.

## 2. Lifecycle

```
Awake()        once, when the component is created (even if inactive)
OnEnable()     every time the GameObject becomes active
Start()        once, before the first Update, only if active
FixedUpdate()  fixed timestep (0.02 s) — physics
Update()       every frame — gameplay
LateUpdate()   every frame, after all Update — camera follow, IK
OnDisable()    when deactivated
OnDestroy()    when removed
```

All are `virtual` on `Component` with empty bodies — override only what you need.
Ordering inside a phase is registration order; there is no script-execution-order setting in v1
(ADR-006).

## 3. Core types

| Type | Notes |
|---|---|
| `Vector3`, `Quaternion`, `Matrix4x4`, `Color32` | `readonly record struct`, value equality, no allocations |
| `Mathf` | `Lerp`, `Clamp`, `MoveTowards`, `Deg2Rad`, `Approximately`, … |
| `Transform` | `Position`, `Rotation`, `LocalScale`, `Parent`, `Children`, `LookAt`, `TransformPoint`, `Rotate` |
| `GameObject` | `Name`, `Tag`, `Layer`, `Active`, `AddComponent<T>`, `GetComponent<T>`, `Find` |
| `Time` | `DeltaTime`, `FixedDeltaTime`, `Current`, `FrameCount`, `FramesPerSecond` — static, engine-driven, read-only to scripts |
| `Input` | `GetAxis`, `GetButtonDown`, `GetMouseButton`, `MousePosition` — snapshot per frame |
| `Scene` / `SceneManager` | `LoadScene`, `ActiveScene`, `RootObjects` |
| `Log` | `Info`, `Warn`, `Error` → editor console + `Logs/` |

## 4. Differences from Unity (on purpose)

| Unity | Spark | Why |
|---|---|---|
| `MonoBehaviour` | `Component` | No Unity runtime to be a "behaviour" of; `Component` is honest. |
| `GetComponent<T>()` allocates on miss, logs warnings | Returns `T?`, never throws | Nullable returns are checked by the compiler. |
| Magic messages found by name (`"Update"`) | `override` a `virtual` method | Typos are compile errors, and the call is a real virtual call. |
| `Debug.Log` | `Log.Info` | Clearer levels, no `Debug`/`Debugger` confusion. |
| Script execution order asset | Registration order only | One less system to explain. |
| Public fields serialize implicitly | Public fields **or** private ones marked `[SerializeField]` | A field is authored data only if you said so. |

## 5. Graphics-related attributes

The only graphics knowledge a script needs:

```csharp
[QualityCost(QualityFeature.PostProcessing)]  // method skipped if the tier lacks the feature
private void ApplyBloom() { }

[MinTier(QualityTier.High)]                   // component disabled below High
public class VolumetricClouds : Component { }

Quality.Current.Tier                          // QualityTier, read-only
Quality.Current.RenderScale                   // float, read-only
Quality.SettingsChanged += s => { };         // react to a governor change (e.g. rebuild a LOD)
```

A script may **read** quality and **react** to it. It may not **set** it — that is the governor's job,
and it is the rule that keeps Promise B true for every game built on Spark.

## 6. What is *not* in the API yet

Documented so nobody designs around a gap by accident: coroutines, `async` integration, `Resources`,
asset bundling, `Physics.Raycast` (interface exists, no solver), animation, audio, UI/canvas,
networking. See [05-ROADMAP.md](05-ROADMAP.md).
