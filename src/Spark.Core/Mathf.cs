using System;

namespace Spark.Core;

/// <summary>
/// Float math helpers. Mirrors the parts of Unity's <c>Mathf</c> that Spark actually uses.
/// Static and allocation-free so it is safe inside per-frame code.
/// </summary>
public static class Mathf
{
    /// <summary>Smallest value Spark treats as "not zero". Deliberately loose for gameplay use.</summary>
    public const float Epsilon = 1e-6f;

    public const float Pi = MathF.PI;
    public const float Infinity = float.PositiveInfinity;

    public const float Deg2Rad = MathF.PI / 180f;
    public const float Rad2Deg = 180f / MathF.PI;

    public static float Abs(float value) => MathF.Abs(value);
    public static float Min(float a, float b) => a < b ? a : b;
    public static float Max(float a, float b) => a > b ? a : b;
    public static float Sqrt(float value) => MathF.Sqrt(value);
    public static float Sin(float radians) => MathF.Sin(radians);
    public static float Cos(float radians) => MathF.Cos(radians);
    public static float Tan(float radians) => MathF.Tan(radians);
    public static float Atan2(float y, float x) => MathF.Atan2(y, x);
    public static float Asin(float value) => MathF.Asin(value);
    public static float Acos(float value) => MathF.Acos(value);
    public static float Pow(float value, float exponent) => MathF.Pow(value, exponent);
    public static float Floor(float value) => MathF.Floor(value);
    public static float Ceil(float value) => MathF.Ceiling(value);
    public static float Round(float value) => MathF.Round(value);

    public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

    /// <summary>Integer overloads. Without these, <c>Mathf.Max(1, count / 2)</c> silently widens to
    /// float and then fails to assign back to an int property.</summary>
    public static int Min(int a, int b) => a < b ? a : b;
    public static int Max(int a, int b) => a > b ? a : b;

    public static float Clamp(float value, float min, float max)
    {
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }

    public static float Clamp01(float value) => Clamp(value, 0f, 1f);

    public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

    public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> without overshooting.</summary>
    public static float MoveTowards(float current, float target, float maxDelta)
    {
        if (Abs(target - current) <= maxDelta) return target;
        return current + Sign(target - current) * maxDelta;
    }

    public static float Sign(float value) => value < 0f ? -1f : 1f;

    /// <summary>True when two floats are equal for gameplay purposes.</summary>
    public static bool Approximately(float a, float b) => Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), Epsilon * 8f);

    /// <summary>Wraps <paramref name="t"/> into <c>[0, length)</c>.</summary>
    public static float Repeat(float t, float length)
    {
        if (length <= 0f) return 0f;
        float r = t % length;
        return r < 0f ? r + length : r;
    }

    /// <summary>Shortest signed distance between two angles in degrees, in <c>(-180, 180]</c>.</summary>
    public static float DeltaAngle(float current, float target)
    {
        float delta = Repeat(target - current, 360f);
        if (delta > 180f) delta -= 360f;
        return delta;
    }
}
