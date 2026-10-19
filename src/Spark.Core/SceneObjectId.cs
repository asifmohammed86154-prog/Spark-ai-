using System;

namespace Spark.Core;

/// <summary>
/// Stable identifier for a GameObject inside a scene. Assigned by the editor, stored in the scene
/// JSON, and never reused — that is what lets references between objects survive renames and
/// reordering, and what makes scenes mergeable in git.
/// </summary>
public readonly record struct SceneObjectId(int Value) : IComparable<SceneObjectId>
{
    /// <summary>Value used for "no object". Never a legal id.</summary>
    public static readonly SceneObjectId None = new(0);

    public bool IsNone => Value == 0;

    public int CompareTo(SceneObjectId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Monotonic source of scene object ids. Starts at 1; 0 is reserved for <see cref="SceneObjectId.None"/>.</summary>
public sealed class SceneObjectIdAllocator
{
    private int _next;

    public SceneObjectIdAllocator(int startAfter = 0) => _next = startAfter;

    public SceneObjectId Next()
    {
        _next++;
        return new SceneObjectId(_next);
    }

    /// <summary>Reserves an id seen while loading a file so future ids never collide with it.</summary>
    public void Reserve(SceneObjectId id)
    {
        if (id.Value > _next) _next = id.Value;
    }

    public int HighestIssued => _next;
}
