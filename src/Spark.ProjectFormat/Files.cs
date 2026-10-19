using System.Collections.Generic;

namespace Spark.ProjectFormat;

/// <summary>
/// The on-disk shape of a Spark file. Deliberately boring: UTF-8 JSON, integer <c>format</c> version,
/// no binary blobs, no asset database. Readable in any editor, diffable in git (ADR-004).
/// </summary>
public static class SparkFile
{
    public const int CurrentFormat = 1;

    public const string ProjectExtension = ".sparkproj";
    public const string SceneExtension = ".sparkscene";
    public const string PrefabExtension = ".sparkprefab";
}

/// <summary>Contents of <c>*.sparkproj</c>.</summary>
public sealed class ProjectFile
{
    public int Format { get; set; } = SparkFile.CurrentFormat;

    public string Name { get; set; } = "Untitled";

    public string Company { get; set; } = "Spark";

    public string Version { get; set; } = "0.1.0";

    /// <summary>Scene loaded first, as a project-relative path.</summary>
    public string EntryScene { get; set; } = string.Empty;

    public GraphicsMode Graphics { get; set; } = new();

    /// <summary>Glob patterns of C# sources compiled into the game assembly.</summary>
    public List<string> Scripts { get; set; } = new() { "Scripts/**/*.cs" };
}

/// <summary>
/// How the game chooses graphics quality. <c>Adaptive</c> is the default and the point of the engine:
/// the machine decides, not the author.
/// </summary>
public sealed class GraphicsMode
{
    /// <summary>"Adaptive" (governor active) or "Fixed" (tier pinned, governor observes only).</summary>
    public string Mode { get; set; } = "Adaptive";

    /// <summary>When true the shipped game shows the player a 5-step quality slider mapped onto tiers.</summary>
    public bool PlayerOverride { get; set; } = true;

    /// <summary>Tier used when <see cref="Mode"/> is "Fixed". Ignored otherwise.</summary>
    public string FixedTier { get; set; } = "High";

    public bool IsFixed => string.Equals(Mode, "Fixed", System.StringComparison.OrdinalIgnoreCase);
}

/// <summary>Contents of <c>*.sparkscene</c> and <c>*.sparkprefab</c> (a prefab is a scene with one root).</summary>
public sealed class SceneFile
{
    public int Format { get; set; } = SparkFile.CurrentFormat;

    public string Name { get; set; } = "Untitled";

    /// <summary>Flat list. Hierarchy comes from <see cref="GameObjectFile.Parent"/>.</summary>
    public List<GameObjectFile> Objects { get; set; } = new();
}

public sealed class GameObjectFile
{
    public int Id { get; set; }

    public string Name { get; set; } = "GameObject";

    public string Tag { get; set; } = "Untagged";

    public int Layer { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>Id of the parent object, or 0 for a root.</summary>
    public int Parent { get; set; }

    public TransformFile Transform { get; set; } = new();

    public List<ComponentFile> Components { get; set; } = new();
}

public sealed class TransformFile
{
    public float[] Position { get; set; } = { 0f, 0f, 0f };

    /// <summary>Euler degrees. Stored as angles, not quaternions, so a scene round-trips exactly.</summary>
    public float[] Rotation { get; set; } = { 0f, 0f, 0f };

    public float[] Scale { get; set; } = { 1f, 1f, 1f };
}

public sealed class ComponentFile
{
    /// <summary>
    /// Short type name, resolved through <see cref="ComponentRegistry"/>. A missing type is a load
    /// warning, not a crash: a scene must still open when one script has been renamed.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    public Dictionary<string, object?> Properties { get; set; } = new();
}
