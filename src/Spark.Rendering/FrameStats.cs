namespace Spark.Rendering;

/// <summary>Timing and workload for one presented frame. Produced by the backend, consumed by the governor.</summary>
public readonly record struct FrameStats(
    int FrameIndex,
    float FrameMs,
    float CpuMs,
    float GpuMs,
    int DrawCalls,
    int Triangles,
    float RenderScale)
{
    public float FramesPerSecond => FrameMs > 0f ? 1000f / FrameMs : 0f;

    public string Describe() =>
        $"{FrameMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} ms " +
        $"({FramesPerSecond.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} fps), " +
        $"{DrawCalls} draws, scale {RenderScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
}

/// <summary>What the governor did on a frame. Surfaced in the F3 overlay and in <c>spark run</c> output.</summary>
public enum GovernorAction
{
    None = 0,
    ScaledDown,
    ScaledUp,
    TierDropped,
    TierRaised,
    FloorReached,
    CeilingReached
}
