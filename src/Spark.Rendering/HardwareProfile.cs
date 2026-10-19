using System;

namespace Spark.Rendering;

/// <summary>What Spark knows about the machine it is running on. The input to quality classification.</summary>
public sealed record HardwareProfile
{
    public string CpuName { get; init; } = "Unknown CPU";
    public int CpuLogicalCores { get; init; } = 2;
    public float SystemMemoryGb { get; init; }

    /// <summary>Empty when no render backend reported a device. Treated as "weak and unknown".</summary>
    public string GpuName { get; init; } = string.Empty;

    public float VramGb { get; init; }
    public bool IsSoftwareRasterizer { get; init; }
    public bool IsBatteryPowered { get; init; }
    public int DisplayWidth { get; init; } = 1280;
    public int DisplayHeight { get; init; } = 720;
    public string OsDescription { get; init; } = string.Empty;

    /// <summary>True when the GPU was named by a real backend rather than guessed.</summary>
    public bool GpuIdentified => GpuName.Length > 0;

    /// <summary>A deliberately pessimistic profile, used when probing fails entirely.</summary>
    public static HardwareProfile Fallback { get; } = new()
    {
        CpuName = "Unknown CPU",
        CpuLogicalCores = 2,
        SystemMemoryGb = 4f,
        GpuName = string.Empty,
        VramGb = 0f,
        OsDescription = "unknown"
    };

    public string Describe() =>
        $"CPU {CpuName} ({CpuLogicalCores} logical cores), {SystemMemoryGb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} GB RAM, " +
        $"GPU {(GpuIdentified ? GpuName : "not identified")}, {VramGb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} GB VRAM" +
        (IsSoftwareRasterizer ? " [software rasterizer]" : string.Empty);
}

/// <summary>Per-axis scores plus the composite. Returned by <see cref="QualityScaler.Score"/> for diagnostics.</summary>
public readonly record struct HardwareScore(
    float GpuScore,
    float CpuScore,
    float MemoryScore,
    float VramScore,
    float Composite,
    string GpuMatchedKey,
    bool GpuWasEstimated)
{
    public string Describe() =>
        $"gpu {GpuScore.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}" +
        $" (cpu {CpuScore.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}," +
        $" ram {MemoryScore.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}," +
        $" vram {VramScore.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)})" +
        $" => {Composite.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}" +
        (GpuWasEstimated
            ? $" [gpu estimated{(GpuMatchedKey.Length > 0 ? $" from '{GpuMatchedKey}'" : string.Empty)}]"
            : $" [gpu '{GpuMatchedKey}']");
}

/// <summary>Supplies a <see cref="HardwareProfile"/>. Swappable so tests can pin the machine.</summary>
public interface IHardwareProbe
{
    HardwareProfile Probe();
}

/// <summary>Returns a fixed profile. Used by tests and by <c>SPARK_OVERRIDE_TIER</c>-style debugging.</summary>
public sealed class FixedHardwareProbe : IHardwareProbe
{
    private readonly HardwareProfile _profile;

    public FixedHardwareProbe(HardwareProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
    }

    public HardwareProfile Probe() => _profile;
}
