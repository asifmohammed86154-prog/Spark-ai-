using System;

namespace Spark.Core;

/// <summary>
/// Unit quaternion rotation, stored as (X, Y, Z, W).
///
/// Euler convention: <see cref="Euler(float, float, float)"/> builds <c>Rz * Rx * Ry</c>, i.e. the same
/// intrinsic Z-X-Y order Unity uses for <c>Transform.eulerAngles</c>. <see cref="ToEulerAngles"/> is the
/// exact inverse, so an authored angle survives a load/save round trip.
/// </summary>
public readonly record struct Quaternion(float X, float Y, float Z, float W)
{
    public static readonly Quaternion Identity = new(0f, 0f, 0f, 1f);

    public static Quaternion FromAxisAngle(Vector3 axis, float degrees)
    {
        Vector3 n = axis.Normalized;
        float half = degrees * Mathf.Deg2Rad * 0.5f;
        float s = Mathf.Sin(half);
        return new Quaternion(n.X * s, n.Y * s, n.Z * s, Mathf.Cos(half));
    }

    /// <summary>Rotation from Euler angles in degrees, applied in Unity's intrinsic Z-X-Y order.</summary>
    public static Quaternion Euler(float xDegrees, float yDegrees, float zDegrees)
    {
        float hx = xDegrees * Mathf.Deg2Rad * 0.5f;
        float hy = yDegrees * Mathf.Deg2Rad * 0.5f;
        float hz = zDegrees * Mathf.Deg2Rad * 0.5f;

        float cx = Mathf.Cos(hx), sx = Mathf.Sin(hx);
        float cy = Mathf.Cos(hy), sy = Mathf.Sin(hy);
        float cz = Mathf.Cos(hz), sz = Mathf.Sin(hz);

        Quaternion qx = new(sx, 0f, 0f, cx);
        Quaternion qy = new(0f, sy, 0f, cy);
        Quaternion qz = new(0f, 0f, sz, cz);

        return Multiply(Multiply(qz, qx), qy);
    }

    public static Quaternion Euler(Vector3 degrees) => Euler(degrees.X, degrees.Y, degrees.Z);

    /// <summary>Hamilton product. <c>Multiply(a, b)</c> applies <paramref name="b"/> first, then <paramref name="a"/>.</summary>
    public static Quaternion Multiply(Quaternion a, Quaternion b) => new(
        a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
        a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

    public static Quaternion operator *(Quaternion a, Quaternion b) => Multiply(a, b);

    public static Quaternion operator *(Quaternion q, Vector3 v) => q.Rotate(v);

    public float SqrMagnitude => X * X + Y * Y + Z * Z + W * W;

    public Quaternion Normalized
    {
        get
        {
            float m = Mathf.Sqrt(SqrMagnitude);
            return m > Mathf.Epsilon ? new Quaternion(X / m, Y / m, Z / m, W / m) : Identity;
        }
    }

    /// <summary>Conjugate. Equals the inverse for a unit quaternion.</summary>
    public Quaternion Inverse() => new(-X, -Y, -Z, W);

    public Vector3 Rotate(Vector3 v)
    {
        Vector3 qv = new(X, Y, Z);
        Vector3 t = 2f * Vector3.Cross(qv, v);
        return v + W * t + Vector3.Cross(qv, t);
    }

    /// <summary>The direction this rotation maps <see cref="Vector3.Forward"/> onto.</summary>
    public Vector3 Forward => Rotate(Vector3.Forward);

    /// <summary>The direction this rotation maps <see cref="Vector3.Up"/> onto.</summary>
    public Vector3 Up => Rotate(Vector3.Up);

    /// <summary>
    /// Rotation that looks along <paramref name="forward"/> with <paramref name="up"/> as close to up as possible.
    /// Returns <see cref="Identity"/> when the inputs are degenerate.
    /// </summary>
    public static Quaternion LookRotation(Vector3 forward, Vector3 up)
    {
        Vector3 f = forward.Normalized;
        if (f.SqrMagnitude < Mathf.Epsilon) return Identity;

        Vector3 right = Vector3.Cross(up, f);
        if (right.SqrMagnitude < Mathf.Epsilon)
        {
            // `up` is parallel to `forward`; fall back to any perpendicular axis.
            Vector3 fallback = Mathf.Abs(Vector3.Dot(up, Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up;
            right = Vector3.Cross(fallback, f);
        }
        right = right.Normalized;
        Vector3 correctedUp = Vector3.Cross(f, right);

        // Columns of the rotation matrix are (right, correctedUp, forward).
        Matrix4x4 m = new(
            right.X, correctedUp.X, f.X, 0f,
            right.Y, correctedUp.Y, f.Y, 0f,
            right.Z, correctedUp.Z, f.Z, 0f,
            0f, 0f, 0f, 1f);

        return FromMatrix(m).Normalized;
    }

    public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.Up);

    /// <summary>Quaternion for a rotation matrix whose upper-left 3x3 is orthonormal.</summary>
    public static Quaternion FromMatrix(Matrix4x4 m)
    {
        float trace = m.M00 + m.M11 + m.M22;

        if (trace > 0f)
        {
            float s = Mathf.Sqrt(trace + 1f) * 2f;
            return new Quaternion((m.M21 - m.M12) / s, (m.M02 - m.M20) / s, (m.M10 - m.M01) / s, 0.25f * s);
        }

        if (m.M00 > m.M11 && m.M00 > m.M22)
        {
            float s = Mathf.Sqrt(1f + m.M00 - m.M11 - m.M22) * 2f;
            return new Quaternion(0.25f * s, (m.M01 + m.M10) / s, (m.M02 + m.M20) / s, (m.M21 - m.M12) / s);
        }

        if (m.M11 > m.M22)
        {
            float s = Mathf.Sqrt(1f + m.M11 - m.M00 - m.M22) * 2f;
            return new Quaternion((m.M01 + m.M10) / s, 0.25f * s, (m.M12 + m.M21) / s, (m.M02 - m.M20) / s);
        }

        {
            float s = Mathf.Sqrt(1f + m.M22 - m.M00 - m.M11) * 2f;
            return new Quaternion((m.M02 + m.M20) / s, (m.M12 + m.M21) / s, 0.25f * s, (m.M10 - m.M01) / s);
        }
    }

    /// <summary>Inverse of <see cref="Euler(float, float, float)"/>, in degrees. Exact for the same convention.</summary>
    public Vector3 ToEulerAngles()
    {
        Matrix4x4 m = Matrix4x4.CreateFromQuaternion(Normalized);

        // Gimbal lock: cos(x) == 0, so Z and Y are coupled. Pin Z to 0.
        if (Mathf.Abs(m.M21) >= 1f - 1e-6f)
        {
            float xLocked = m.M21 > 0f ? 90f : -90f;
            float yLocked = Mathf.Atan2(m.M02, m.M00) * Mathf.Rad2Deg;
            return new Vector3(xLocked, yLocked, 0f);
        }

        float x = Mathf.Asin(Mathf.Clamp(m.M21, -1f, 1f)) * Mathf.Rad2Deg;
        float y = Mathf.Atan2(-m.M20, m.M22) * Mathf.Rad2Deg;
        float z = Mathf.Atan2(-m.M01, m.M11) * Mathf.Rad2Deg;
        return new Vector3(x, y, z);
    }

    public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
    {
        t = Mathf.Clamp01(t);

        float dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        if (dot < 0f)
        {
            b = new Quaternion(-b.X, -b.Y, -b.Z, -b.W);
            dot = -dot;
        }

        // Nearly identical rotations: fall back to a normalised lerp to avoid division by ~0.
        if (dot > 0.9995f)
        {
            return new Quaternion(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t,
                a.W + (b.W - a.W) * t).Normalized;
        }

        float theta = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));
        float thetaT = theta * t;
        Quaternion relative = (b - a * dot).Normalized;
        return a * Mathf.Cos(thetaT) + relative * Mathf.Sin(thetaT);
    }

    public static Quaternion operator +(Quaternion a, Quaternion b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
    public static Quaternion operator -(Quaternion a, Quaternion b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
    public static Quaternion operator *(Quaternion a, float s) => new(a.X * s, a.Y * s, a.Z * s, a.W * s);
}
