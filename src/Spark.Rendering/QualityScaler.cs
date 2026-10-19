using System;
using Spark.Core;

namespace Spark.Rendering;

/// <summary>
/// Stage 2 and 3 of the adaptive pipeline: turn a <see cref="HardwareProfile"/> into a
/// <see cref="QualityTier"/>, and a tier into <see cref="QualitySettings"/>.
///
/// There is no "default quality" anywhere in Spark. Every value returned here is derived from the
/// machine plus the quality table (ADR-003).
/// </summary>
public sealed class QualityScaler
{
    /// <summary>Upper bound applied to a GPU score that had to be guessed, so an unknown card never starts on Ultra.</summary>
    public const float UnknownGpuScoreCap = 55f;

    private readonly QualityTable _table;

    public QualityScaler(QualityTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _table = table;
    }

    public QualityTable Table => _table;

    public HardwareScore Score(HardwareProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        float cpu = Mathf.Clamp(profile.CpuLogicalCores * 7f, 5f, 100f);
        float memory = Mathf.Clamp(profile.SystemMemoryGb * 4f, 2f, 100f);
        float vram = Mathf.Clamp(profile.VramGb * 8f, 0f, 100f);

        float gpu;
        bool estimated = true;
        string matchedKey;

        if (_table.Gpus.TryGetScore(profile.GpuName, out int knownScore))
        {
            gpu = knownScore;
            estimated = false;
            matchedKey = _table.Gpus.MatchedKey(profile.GpuName);
        }
        else
        {
            // Unknown card. Guess low: CPU capability is a weak proxy, VRAM a slightly better one.
            gpu = Mathf.Clamp(cpu * 0.5f, 5f, UnknownGpuScoreCap);
            if (profile.VramGb > 0f) gpu = Mathf.Clamp(Mathf.Max(gpu, vram * 0.8f), 5f, UnknownGpuScoreCap + 15f);
            matchedKey = _table.Gpus.MatchedKey(profile.GpuName);
        }

        // A software rasterizer cannot afford anything.
        if (profile.IsSoftwareRasterizer) gpu = Mathf.Min(gpu, 8f);

        // Battery implies thermal headroom is limited; start lower and let the governor climb.
        if (profile.IsBatteryPowered) gpu *= 0.8f;

        ClassificationWeights w = _table.Classification.Weights;
        float composite = w.GpuScore * gpu + w.CpuScore * cpu + w.MemoryScore * memory + w.VramScore * vram;

        return new HardwareScore(gpu, cpu, memory, vram, composite, matchedKey, estimated);
    }

    /// <summary>Maps a profile to a tier. Always returns a tier: the lowest threshold is 0.</summary>
    public QualityTier Classify(HardwareProfile profile)
    {
        float composite = Score(profile).Composite;

        foreach (TierThreshold threshold in _table.Classification.Thresholds)
        {
            if (composite >= threshold.MinScore) return threshold.Tier;
        }

        return QualityTier.Minimal;
    }

    /// <summary>Materialises a tier's row of the table into live settings.</summary>
    public QualitySettings BuildSettings(QualityTier tier)
    {
        QualityTierDefinition def = _table.DefinitionOf(tier);

        return new QualitySettings
        {
            Tier = def.Name,
            RenderScale = def.RenderScale,
            ShadowsEnabled = def.ShadowsEnabled,
            ShadowResolution = def.ShadowResolution,
            AntiAliasing = def.AntiAliasing,
            AnisotropicFiltering = def.AnisotropicFiltering,
            TextureMipBias = def.TextureMipBias,
            DrawDistance = def.DrawDistance,
            MaxVisibleLights = def.MaxVisibleLights,
            PostProcessing = def.PostProcessing,
            ParticleBudget = def.ParticleBudget,
            TargetFrameRate = def.TargetFrameRate,
            MaxPixelCount = def.MaxPixelCount
        };
    }

    /// <summary>Probe → classify → apply, in one call. This is what a game host does at startup.</summary>
    public QualitySettings Resolve(IHardwareProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        return BuildSettings(Classify(probe.Probe()));
    }
}
