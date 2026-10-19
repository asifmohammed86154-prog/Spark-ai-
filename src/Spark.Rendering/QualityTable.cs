using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Spark.Rendering;

/// <summary>
/// The quality table: every graphics policy Spark has, as data.
///
/// This is the file that makes "graphics depend on the user's computer" concrete. Nothing in the
/// engine hardcodes a quality default (ADR-003); the values here are the only source. It ships
/// embedded in <c>Spark.Rendering.dll</c> and can be overridden per install by dropping a copy next
/// to the executable.
/// </summary>
public sealed class QualityTable
{
    public const string EmbeddedResourceName = "Spark.Rendering.quality-tiers.json";

    public int Format { get; set; } = 1;
    public ClassificationConfig Classification { get; set; } = new();
    public List<QualityTierDefinition> Tiers { get; set; } = new();
    public GovernorConfig Governor { get; set; } = new();
    public Dictionary<string, int> GpuDatabase { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonIgnore]
    public GpuScoreDatabase Gpus { get; private set; } = new(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Loads the table embedded in this assembly. Always succeeds unless the build is broken.</summary>
    public static QualityTable LoadEmbedded()
    {
        System.Reflection.Assembly assembly = typeof(QualityTable).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException(
                $"Quality table resource '{EmbeddedResourceName}' is missing from {assembly.GetName().Name}. " +
                "Check the EmbeddedResource item in Spark.Rendering.csproj.");

        using StreamReader reader = new(stream);
        return Parse(reader.ReadToEnd(), EmbeddedResourceName);
    }

    public static QualityTable LoadFromFile(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException($"Quality table not found: {path}", path);
        return Parse(File.ReadAllText(path), path);
    }

    /// <summary>
    /// Uses a side-by-side override file when present, otherwise the embedded table. Lets a player or
    /// a platform partner tune quality without rebuilding the game.
    /// </summary>
    public static QualityTable LoadWithOptionalOverride(string? overridePath)
    {
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return LoadFromFile(overridePath);
        return LoadEmbedded();
    }

    private static QualityTable Parse(string json, string source)
    {
        QualityTable? table = JsonSerializer.Deserialize<QualityTable>(json, SerializerOptions);
        if (table is null) throw new InvalidDataException($"Quality table '{source}' deserialised to null.");
        table.Validate(source);
        table.Gpus = new GpuScoreDatabase(table.GpuDatabase);
        return table;
    }

    /// <summary>
    /// Refuses to run on a table that could silently degrade every game built on Spark.
    /// <c>tools/validate_repo.py</c> runs the same checks over the JSON at build time.
    /// </summary>
    public void Validate(string source)
    {
        if (Tiers.Count == 0) throw new InvalidDataException($"{source}: no tiers defined.");

        for (int i = 0; i < Tiers.Count; i++)
        {
            QualityTierDefinition tier = Tiers[i];

            if ((int)tier.Name != i)
                throw new InvalidDataException(
                    $"{source}: tier at index {i} is named '{tier.Name}'; tiers must be listed " +
                    "Minimal, Low, Medium, High, Ultra in that order.");

            if (tier.RenderScale < 0.25f || tier.RenderScale > 2.0f)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' renderScale {tier.RenderScale} is outside [0.25, 2.0].");

            if (tier.ShadowResolution < 0 || tier.ShadowResolution > 16384)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' shadowResolution {tier.ShadowResolution} is implausible.");

            if (tier.MaxVisibleLights < 1)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' must allow at least one light.");

            if (tier.ParticleBudget < 0)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' particleBudget cannot be negative.");

            if (tier.TargetFrameRate < 15 || tier.TargetFrameRate > 360)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' targetFrameRate {tier.TargetFrameRate} is outside [15, 360].");

            if (tier.MaxPixelCount < 65_536)
                throw new InvalidDataException($"{source}: tier '{tier.Name}' maxPixelCount is too small to be visible.");

            if (i > 0)
            {
                QualityTierDefinition previous = Tiers[i - 1];

                if (tier.RenderScale < previous.RenderScale)
                    throw new InvalidDataException(
                        $"{source}: tier '{tier.Name}' renderScale {tier.RenderScale} is lower than " +
                        $"'{previous.Name}' ({previous.RenderScale}). Quality must never decrease as the tier rises.");

                if (previous.ShadowsEnabled && !tier.ShadowsEnabled)
                    throw new InvalidDataException($"{source}: tier '{tier.Name}' disables shadows that '{previous.Name}' enables.");

                if (tier.TargetFrameRate < previous.TargetFrameRate)
                    throw new InvalidDataException(
                        $"{source}: tier '{tier.Name}' targets {tier.TargetFrameRate} fps, below '{previous.Name}' ({previous.TargetFrameRate}).");
            }
        }

        float weightSum = Classification.Weights.Total;
        if (weightSum <= 0.0001f || Math.Abs(weightSum - 1f) > 0.0001f)
            throw new InvalidDataException($"{source}: classification weights must sum to 1.0 (got {weightSum}).");

        if (Classification.Thresholds.Count == 0)
            throw new InvalidDataException($"{source}: no classification thresholds.");

        if (Classification.Thresholds[^1].MinScore != 0f)
            throw new InvalidDataException($"{source}: the lowest classification threshold must be 0 so every machine gets a tier.");

        for (int i = 1; i < Classification.Thresholds.Count; i++)
        {
            if (Classification.Thresholds[i].MinScore >= Classification.Thresholds[i - 1].MinScore)
                throw new InvalidDataException($"{source}: classification thresholds must strictly descend.");
        }

        if (Governor.SmoothingAlpha <= 0f || Governor.SmoothingAlpha > 1f)
            throw new InvalidDataException($"{source}: governor smoothingAlpha must be in (0, 1].");
        if (Governor.HeadroomRatio >= Governor.OvershootRatio)
            throw new InvalidDataException($"{source}: governor headroomRatio must be below overshootRatio or quality will oscillate.");
        if (Governor.RenderScaleHardFloor > Governor.RenderScaleFloor)
            throw new InvalidDataException($"{source}: governor renderScaleHardFloor must not exceed renderScaleFloor.");

        foreach ((string gpu, int score) in GpuDatabase)
        {
            if (score < 0 || score > 100)
                throw new InvalidDataException($"{source}: gpu '{gpu}' score {score} is outside [0, 100].");
        }
    }

    public QualityTierDefinition DefinitionOf(QualityTier tier)
    {
        int index = (int)tier;
        if (index < 0 || index >= Tiers.Count)
            throw new ArgumentOutOfRangeException(nameof(tier), $"No definition for tier '{tier}'.");
        return Tiers[index];
    }

    public QualityTier HighestTier => (QualityTier)(Tiers.Count - 1);
}

public sealed class ClassificationConfig
{
    public ClassificationWeights Weights { get; set; } = new();
    public List<TierThreshold> Thresholds { get; set; } = new();
}

public sealed class ClassificationWeights
{
    public float GpuScore { get; set; } = 0.45f;
    public float CpuScore { get; set; } = 0.20f;
    public float MemoryScore { get; set; } = 0.15f;
    public float VramScore { get; set; } = 0.20f;

    [JsonIgnore]
    public float Total => GpuScore + CpuScore + MemoryScore + VramScore;
}

public sealed class TierThreshold
{
    public float MinScore { get; set; }
    public QualityTier Tier { get; set; }
}

/// <summary>One row of the quality table: everything the engine will do differently on this machine.</summary>
public sealed class QualityTierDefinition
{
    public QualityTier Name { get; set; }
    public float RenderScale { get; set; } = 1.0f;
    public bool ShadowsEnabled { get; set; }
    public int ShadowResolution { get; set; }
    public int AntiAliasing { get; set; }
    public int AnisotropicFiltering { get; set; } = 1;
    public int TextureMipBias { get; set; }
    public float DrawDistance { get; set; } = 600f;
    public int MaxVisibleLights { get; set; } = 1;
    public bool PostProcessing { get; set; }
    public int ParticleBudget { get; set; }
    public int TargetFrameRate { get; set; } = 60;
    public int MaxPixelCount { get; set; } = 2_073_600;
}

public sealed class GovernorConfig
{
    public float SmoothingAlpha { get; set; } = 0.10f;
    public float OvershootRatio { get; set; } = 1.15f;
    public float HeadroomRatio { get; set; } = 0.80f;
    public int OvershootSamplesRequired { get; set; } = 3;
    public int HeadroomSamplesRequired { get; set; } = 60;
    public float RenderScaleStep { get; set; } = 0.05f;
    public float RenderScaleFloor { get; set; } = 0.50f;
    public float RenderScaleHardFloor { get; set; } = 0.25f;
    public int TierDropCooldownFrames { get; set; } = 120;
}
