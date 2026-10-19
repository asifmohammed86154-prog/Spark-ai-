namespace Spark.Core;

/// <summary>Axis-aligned box, used for culling and gizmos.</summary>
public readonly record struct Bounds(Vector3 Center, Vector3 Extents)
{
    public Vector3 Min => Center - Extents;
    public Vector3 Max => Center + Extents;
    public Vector3 Size => Extents * 2f;

    public bool Contains(Vector3 point) =>
        point.X >= Min.X && point.X <= Max.X &&
        point.Y >= Min.Y && point.Y <= Max.Y &&
        point.Z >= Min.Z && point.Z <= Max.Z;

    /// <summary>Conservative sphere radius around the centre. Cheap distance culling uses this.</summary>
    public float BoundingRadius => Extents.Magnitude;

    public static Bounds Encapsulate(Vector3 a, Vector3 b)
    {
        Vector3 min = Vector3.Min(a, b);
        Vector3 max = Vector3.Max(a, b);
        Vector3 center = (min + max) * 0.5f;
        return new Bounds(center, max - center);
    }

    public static Bounds FromCenterAndSize(Vector3 center, Vector3 size) => new(center, size * 0.5f);
}
