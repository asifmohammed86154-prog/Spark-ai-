namespace Spark.Engine;

/// <summary>
/// Frame timing, driven by the engine loop and read-only to game code.
///
/// This is the only place wall-clock time enters Spark (ADR: determinism). Nothing in gameplay reads
/// <c>DateTime</c>; everything asks here.
/// </summary>
public static class Time
{
    /// <summary>Seconds since the previous frame. Clamped by the loop so a breakpoint cannot explode physics.</summary>
    public static float DeltaTime { get; private set; }

    /// <summary>Fixed physics timestep, in seconds.</summary>
    public static float FixedDeltaTime { get; internal set; } = 0.02f;

    /// <summary>Seconds since the engine started.</summary>
    public static float Current { get; private set; }

    public static int FrameCount { get; private set; }

    /// <summary>How many <c>FixedUpdate</c> steps ran this frame. Useful for profiling catch-up.</summary>
    public static int FixedStepsThisFrame { get; internal set; }

    public static float FramesPerSecond => DeltaTime > 0f ? 1f / DeltaTime : 0f;

    internal static void BeginFrame(float deltaSeconds)
    {
        DeltaTime = deltaSeconds;
        Current += deltaSeconds;
        FrameCount++;
    }

    /// <summary>Returns the clock to zero. Used when a host restarts a game, and by tests.</summary>
    public static void Reset()
    {
        DeltaTime = 0f;
        Current = 0f;
        FrameCount = 0;
        FixedStepsThisFrame = 0;
        FixedDeltaTime = 0.02f;
    }
}
