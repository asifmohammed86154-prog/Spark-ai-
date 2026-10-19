using System;

namespace Spark.Core;

/// <summary>
/// 4x4 matrix, row-major, column-vector convention: <c>v' = M * v</c>.
/// Row <c>r</c> column <c>c</c> is <c>M{r}{c}</c>. The bottom row is the projective row.
/// </summary>
public readonly struct Matrix4x4 : IEquatable<Matrix4x4>
{
    public readonly float M00, M01, M02, M03;
    public readonly float M10, M11, M12, M13;
    public readonly float M20, M21, M22, M23;
    public readonly float M30, M31, M32, M33;

    public Matrix4x4(
        float m00, float m01, float m02, float m03,
        float m10, float m11, float m12, float m13,
        float m20, float m21, float m22, float m23,
        float m30, float m31, float m32, float m33)
    {
        M00 = m00; M01 = m01; M02 = m02; M03 = m03;
        M10 = m10; M11 = m11; M12 = m12; M13 = m13;
        M20 = m20; M21 = m21; M22 = m22; M23 = m23;
        M30 = m30; M31 = m31; M32 = m32; M33 = m33;
    }

    public static Matrix4x4 Identity => new(
        1f, 0f, 0f, 0f,
        0f, 1f, 0f, 0f,
        0f, 0f, 1f, 0f,
        0f, 0f, 0f, 1f);

    public static Matrix4x4 CreateTranslation(Vector3 position) => new(
        1f, 0f, 0f, position.X,
        0f, 1f, 0f, position.Y,
        0f, 0f, 1f, position.Z,
        0f, 0f, 0f, 1f);

    public static Matrix4x4 CreateScale(Vector3 scale) => new(
        scale.X, 0f, 0f, 0f,
        0f, scale.Y, 0f, 0f,
        0f, 0f, scale.Z, 0f,
        0f, 0f, 0f, 1f);

    /// <summary>Rotation matrix for a unit quaternion.</summary>
    public static Matrix4x4 CreateFromQuaternion(Quaternion q)
    {
        float xx = q.X * q.X, yy = q.Y * q.Y, zz = q.Z * q.Z;
        float xy = q.X * q.Y, xz = q.X * q.Z, yz = q.Y * q.Z;
        float wx = q.W * q.X, wy = q.W * q.Y, wz = q.W * q.Z;

        return new Matrix4x4(
            1f - 2f * (yy + zz), 2f * (xy - wz), 2f * (xz + wy), 0f,
            2f * (xy + wz), 1f - 2f * (xx + zz), 2f * (yz - wx), 0f,
            2f * (xz - wy), 2f * (yz + wx), 1f - 2f * (xx + yy), 0f,
            0f, 0f, 0f, 1f);
    }

    /// <summary>Translation * Rotation * Scale, the standard local-to-world matrix.</summary>
    public static Matrix4x4 CreateTRS(Vector3 position, Quaternion rotation, Vector3 scale) =>
        CreateTranslation(position) * CreateFromQuaternion(rotation) * CreateScale(scale);

    public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => new(
        a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20 + a.M03 * b.M30,
        a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21 + a.M03 * b.M31,
        a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22 + a.M03 * b.M32,
        a.M00 * b.M03 + a.M01 * b.M13 + a.M02 * b.M23 + a.M03 * b.M33,

        a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20 + a.M13 * b.M30,
        a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31,
        a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32,
        a.M10 * b.M03 + a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,

        a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20 + a.M23 * b.M30,
        a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31,
        a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32,
        a.M20 * b.M03 + a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,

        a.M30 * b.M00 + a.M31 * b.M10 + a.M32 * b.M20 + a.M33 * b.M30,
        a.M30 * b.M01 + a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31,
        a.M30 * b.M02 + a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32,
        a.M30 * b.M03 + a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33);

    /// <summary>Transforms a point: translation applies.</summary>
    public Vector3 TransformPoint(Vector3 p) => new(
        M00 * p.X + M01 * p.Y + M02 * p.Z + M03,
        M10 * p.X + M11 * p.Y + M12 * p.Z + M13,
        M20 * p.X + M21 * p.Y + M22 * p.Z + M23);

    /// <summary>Transforms a direction: translation is ignored.</summary>
    public Vector3 TransformDirection(Vector3 d) => new(
        M00 * d.X + M01 * d.Y + M02 * d.Z,
        M10 * d.X + M11 * d.Y + M12 * d.Z,
        M20 * d.X + M21 * d.Y + M22 * d.Z);

    /// <summary>
    /// World-to-camera matrix for a camera at <paramref name="position"/> facing along the rotation's
    /// forward axis. Non-uniform scale on the camera is ignored.
    /// </summary>
    public static Matrix4x4 CreateView(Vector3 position, Quaternion rotation)
    {
        Vector3 right = rotation.Rotate(Vector3.Right);
        Vector3 up = rotation.Rotate(Vector3.Up);
        Vector3 forward = rotation.Rotate(Vector3.Forward);

        return new Matrix4x4(
            right.X, right.Y, right.Z, -Vector3.Dot(right, position),
            up.X, up.Y, up.Z, -Vector3.Dot(up, position),
            forward.X, forward.Y, forward.Z, -Vector3.Dot(forward, position),
            0f, 0f, 0f, 1f);
    }

    /// <summary>Left-handed perspective projection, field of view in degrees, depth mapped to [0, 1].</summary>
    public static Matrix4x4 CreatePerspective(float fieldOfViewDegrees, float aspect, float near, float far)
    {
        float f = 1f / Mathf.Tan(fieldOfViewDegrees * Mathf.Deg2Rad * 0.5f);
        float range = far - near;
        return new Matrix4x4(
            f / aspect, 0f, 0f, 0f,
            0f, f, 0f, 0f,
            0f, 0f, far / range, -(far * near) / range,
            0f, 0f, 1f, 0f);
    }

    public bool Equals(Matrix4x4 other) =>
        M00.Equals(other.M00) && M01.Equals(other.M01) && M02.Equals(other.M02) && M03.Equals(other.M03) &&
        M10.Equals(other.M10) && M11.Equals(other.M11) && M12.Equals(other.M12) && M13.Equals(other.M13) &&
        M20.Equals(other.M20) && M21.Equals(other.M21) && M22.Equals(other.M22) && M23.Equals(other.M23) &&
        M30.Equals(other.M30) && M31.Equals(other.M31) && M32.Equals(other.M32) && M33.Equals(other.M33);

    public override bool Equals(object? obj) => obj is Matrix4x4 other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(
        HashCode.Combine(M00, M01, M02, M03),
        HashCode.Combine(M10, M11, M12, M13),
        HashCode.Combine(M20, M21, M22, M23),
        HashCode.Combine(M30, M31, M32, M33));

    public static bool operator ==(Matrix4x4 left, Matrix4x4 right) => left.Equals(right);
    public static bool operator !=(Matrix4x4 left, Matrix4x4 right) => !left.Equals(right);
}
