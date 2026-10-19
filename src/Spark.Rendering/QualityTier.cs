namespace Spark.Rendering;

/// <summary>
/// Graphics quality levels. Ordered from weakest machine to strongest; the ordering is load-bearing
/// (the governor walks it up and down), so <see cref="QualityTable"/> validates it at load time.
/// </summary>
public enum QualityTier
{
    Minimal = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Ultra = 4
}

/// <summary>
/// Optional rendering features. A component or method tagged <c>[QualityCost(feature)]</c> is skipped
/// when the current tier does not provide it. This is how a game declares "I cost something" without
/// ever choosing a quality level itself.
/// </summary>
[System.Flags]
public enum QualityFeature
{
    None = 0,
    Shadows = 1 << 0,
    AntiAliasing = 1 << 1,
    PostProcessing = 1 << 2,
    Particles = 1 << 3,
    AnisotropicFiltering = 1 << 4,
    MultipleLights = 1 << 5
}

public static class QualityTierExtensions
{
    public static bool IsAtLeast(this QualityTier tier, QualityTier minimum) => tier >= minimum;

    /// <summary>Features a tier provides, derived from its settings so the two can never disagree.</summary>
    public static QualityFeature FeaturesOf(this QualitySettings settings)
    {
        QualityFeature features = QualityFeature.None;
        if (settings.ShadowsEnabled) features |= QualityFeature.Shadows;
        if (settings.AntiAliasing > 1) features |= QualityFeature.AntiAliasing;
        if (settings.PostProcessing) features |= QualityFeature.PostProcessing;
        if (settings.ParticleBudget > 0) features |= QualityFeature.Particles;
        if (settings.AnisotropicFiltering > 1) features |= QualityFeature.AnisotropicFiltering;
        if (settings.MaxVisibleLights > 1) features |= QualityFeature.MultipleLights;
        return features;
    }

    public static bool Supports(this QualitySettings settings, QualityFeature feature) =>
        (settings.FeaturesOf() & feature) == feature;
}
