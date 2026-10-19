using System;

namespace Spark.Core;

/// <summary>
/// A 3D vector. Value type with value equality, so it is safe to pass around per frame without
/// allocating. This is the workhorse type of the whole engine.
/// </summary>
public readonly record struct Vector3(float X, float Y, float Z)
{
    public static readonly Vector3 Zero = new(0f, 0f, 0f);
    public static readonly Vector3 One = new(1f, 1f, 1f);
    public static readonly Vector3 Up = new(0f, 1f, 0f);
    public static readonly Vector3 Down = new(0f, -1f, 0f);
    public static readonly Vector3 Left = new(-1f, 0f, 0f);
    public static readonly Vector3 Right = new(1f, 0f, 0f);
    public static readonly Vector3 Forward = new(0f, 0f, 1f);
    public static readonly Vector3 Back = new(0f, 0f, -1f);

    public float this[int index] => index switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(index), "Vector3 has 3 components.")
    };

    public float Magnitude => Mathf.Sqrt(X * X + Y * Y + Z * Z);
    public float SqrMagnitude => X * X + Y * Y + Z * Z;

    /// <summary>Unit-length copy. Returns <see cref="Zero"/> for a degenerate vector instead of NaN.</summary>
    public Vector3 Normalized
    {
        get
        {
            float m = Magnitude;
            return m > Mathf.Epsilon ? new Vector3(X / m, Y / m, Z / m) : Zero;
        }
    }

    public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vector3 operator -(Vector3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vector3 operator *(Vector3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vector3 operator *(float s, Vector3 a) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vector3 operator /(Vector3 a, float s) => new(a.X / s, a.Y / s, a.Z / s);

    public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public static Vector3 Cross(Vector3 a, Vector3 b) => new(
        a.Y * b.Z - a.Z * b.Y,
        a.Z * b.X - a.X * b.Z,
        a.X * b.Y - a.Y * b.X);

    public static float Distance(Vector3 a, Vector3 b) => (a - b).Magnitude;
    public static float SqrDistance(Vector3 a, Vector3 b) => (a - b).SqrMagnitude;

    public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);

    public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta)
    {
        Vector3 delta = target - current;
        float distance = delta.Magnitude;
        if (distance <= maxDistanceDelta || distance <= Mathf.Epsilon) return target;
        return current + delta * (maxDistanceDelta / distance);
    }

    public static Vector3 Min(Vector3 a, Vector3 b) => new(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y), Mathf.Min(a.Z, b.Z));
    public static Vector3 Max(Vector3 a, Vector3 b) => new(Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y), Mathf.Max(a.Z, b.Z));
    public static Vector3 Scale(Vector3 a, Vector3 b) => new(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
}
