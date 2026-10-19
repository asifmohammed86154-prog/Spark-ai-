# Editor & Workflow

## 1. What the editor is

The editor is **not** a separate program with its own object model. It is the same
`Spark.Engine` running in `EditMode`, plus panels that read and write the live scene.
One engine, two modes — which is why what you see in the viewport is literally what ships.

```
spark new  →  spark open  →  spark play  →  spark build  →  spark run
   scaffold      edit           test           package         ship
```

## 2. Panels (v1)

| Panel | Does | Model class |
|---|---|---|
| Hierarchy | Tree of GameObjects, drag to reparent, search by name/tag | `HierarchyModel` |
| Viewport | 3D scene view, orbit/pan/zoom, gizmos, selection outline | `ViewportModel` |
| Inspector | Edits the selected object's components, field by field | `InspectorModel` |
| Project | File browser over the project folder | `ProjectModel` |
| Console | Logs, warnings, errors; click to select the source object | `ConsoleModel` |
| Game view | The actual game camera output; play mode target | `GameViewModel` |

The UI toolkit is deliberately **not chosen yet** (see ADR-007). All six panels are implemented
headless as plain data models — `HierarchyModel`, `InspectorModel`, etc. — with no dependency on
any windowing library. When a toolkit is picked, it renders these models; it does not own them.
This is what keeps the editor testable and keeps a future UI swap from being a rewrite.

## 3. The Inspector is reflection + attributes

```csharp
public class PlayerMotor : Component
{
    [SerializeField, Range(0f, 20f), Tooltip("Metres per second")]
    public float MoveSpeed = 6f;

    [SerializeField, Header("Jump")]
    public float JumpHeight = 1.4f;

    public float InternalDebugValue;      // no [SerializeField] → not shown, not saved
}
```

`InspectorModel.For(gameObject)` produces a list of `InspectorField` (name, type, value, range,
tooltip, header). The UI just draws the list. Attributes: `[SerializeField]`, `[HideInInspector]`,
`[Range]`, `[Header]`, `[Tooltip]`, `[QualityCost]`, `[MinTier]`.

**Every inspector edit is an undoable command.** `EditorApp.Execute(IEditorCommand)` is the only
mutator; `Undo`/`Redo` replay the command list. No panel ever writes to a GameObject directly.

## 4. Asset & file layout

```
MyGame/
├── MyGame.sparkproj          # project: name, entry scene, graphics mode, script refs
├── Scenes/
│   └── Main.sparkscene       # JSON scene
├── Prefabs/
│   └── Enemy.sparkprefab     # JSON, same shape as a scene but rooted
├── Scripts/
│   └── PlayerMotor.cs        # plain C#, compiled by the .NET SDK
├── Assets/                   # meshes, textures, audio (imported lazily)
└── Library/                  # generated cache; git-ignored, always rebuildable
```

Rules:
- **No asset database to reimport.** `Library/` is a cache; deleting it is always safe.
- **IDs are stable integers assigned by the editor** and stored in the JSON, so references between
  objects survive renames, reordering and git merges.
- **Prefabs are scenes with a root.** No separate format to learn; a prefab instance records
  `prefabId` + property overrides.

## 5. Play mode

| State | Meaning |
|---|---|
| `EditMode` | Normal editing. Changes persist. |
| `PlayMode` | Engine loop runs. Changes are **temporary** and reverted on exit. |
| `Paused` | Loop halted mid-frame; you can still inspect and nudge values. |
| `Step` | Advance exactly one frame — for debugging. |

On entering play mode the editor **snapshots** the scene; on exit it restores it. That single rule
removes Unity's most famous footgun (edits lost when you press Play) without any special-casing.

## 6. Build pipeline

`spark build [--tier-profile <name>] [--self-contained] [--rid <rid>]`

```
1. Validate     project + scenes parse; every script compiles; no missing references
2. Compile      dotnet publish of the game assembly (Release, trimming off by default)
3. Bundle       engine-data/quality-tiers.json + project JSON + assets  →  build/<name>/Data
4. Runtime      copy the Spark runtime + native render backend for the target RID
5. Report       size, included scenes, and the tier table shipped
```

Output is a **self-contained folder** — the player installs nothing, not even .NET.

Because the graphics table ships as data, one build serves every machine: the same folder runs on a
RTX 4090 box at `Ultra` and on a 2015 laptop at `Low`, decided at runtime on the player's hardware.
There is no "low-spec build" and no "high-spec build" to make.

## 7. Keyboard shortcuts (defaults)

| Keys | Action |
|---|---|
| `Ctrl+S` | Save scene |
| `Ctrl+D` | Duplicate selection |
| `F` | Frame selection in viewport |
| `F5` / `F6` / `F7` | Play / Pause / Step |
| `F3` | Toggle adaptive-graphics overlay (tier, render scale, frame time) |
| `W E R` | Move / Rotate / Scale tool |
