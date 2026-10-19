namespace Spark.Rendering;

/// <summary>
/// A fully resolved set of graphics settings. Produced by <see cref="QualityScaler.BuildSettings"/>
/// from the quality table and then mutated only by <see cref="FrameGovernor"/>.
///
/// Game code never sees this type — it sees the immutable <see cref="QualitySnapshot"/>. Keeping the
/// mutable object internal to the graphics subsystem is what enforces ADR-003: a game can read
/// quality and react to it, but it cannot set it.
/// </summary>
public sealed class QualitySettings
{
    public QualityTier Tier { get; set; } = QualityTier.Medium;

    /// <summary>Backbuffer resolution multiplier. The single cheapest lever the governor pulls.</summary>
    public float RenderScale { get; set; } = 1.0f;

    public bool ShadowsEnabled { get; set; }
    public int ShadowResolution { get; set; }
    public int AntiAliasing { get; set; }
    public int AnisotropicFiltering { get; set; } = 1;

    /// <summary>How many mip levels to skip. 4 = quarter-resolution textures.</summary>
    public int TextureMipBias { get; set; }

    /// <summary>World units beyond which renderers are culled.</summary>
    public float DrawDistance { get; set; } = 600f;

    public int MaxVisibleLights { get; set; } = 1;
    public bool PostProcessing { get; set; }
    public int ParticleBudget { get; set; }

    /// <summary>The frame rate the governor defends. Not a vsync setting — a budget.</summary>
    public int TargetFrameRate { get; set; } = 60;

    /// <summary>Hard cap on backbuffer pixels. Keeps a 4K display from overwhelming a weak GPU.</summary>
    public int MaxPixelCount { get; set; } = 2_073_600;

    public QualitySettings Clone() => (QualitySettings)MemberwiseClone();

    /// <summary>Immutable, script-visible projection of these settings.</summary>
    public QualitySnapshot ToSnapshot() => new(
        Tier,
        RenderScale,
        ShadowsEnabled,
        ShadowResolution,
        AntiAliasing,
        AnisotropicFiltering,
        MaxVisibleLights,
        PostProcessing,
        ParticleBudget,
        DrawDistance,
        TargetFrameRate);

    public override string ToString() =>
        $"tier={Tier} scale={RenderScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}" +
        $" shadows={(ShadowsEnabled ? ShadowResolution.ToString(System.Globalization.CultureInfo.InvariantCulture) : "off")}" +
        $" msaa={AntiAliasing} lights={MaxVisibleLights} post={(PostProcessing ? "on" : "off")}" +
        $" particles={ParticleBudget} target={TargetFrameRate}fps";
}

/// <summary>
/// Read-only view of the current graphics settings, handed to game code.
/// There is deliberately no writer: the only thing that changes quality is the governor.
/// </summary>
public readonly record struct QualitySnapshot(
    QualityTier Tier,
    float RenderScale,
    bool ShadowsEnabled,
    int ShadowResolution,
    int AntiAliasing,
    int AnisotropicFiltering,
    int MaxVisibleLights,
    bool PostProcessing,
    int ParticleBudget,
    float DrawDistance,
    int TargetFrameRate)
{
    public bool Supports(QualityFeature feature)
    {
        QualityFeature available = QualityFeature.None;
        if (ShadowsEnabled) available |= QualityFeature.Shadows;
        if (AntiAliasing > 1) available |= QualityFeature.AntiAliasing;
        if (PostProcessing) available |= QualityFeature.PostProcessing;
        if (ParticleBudget > 0) available |= QualityFeature.Particles;
        if (AnisotropicFiltering > 1) available |= QualityFeature.AnisotropicFiltering;
        if (MaxVisibleLights > 1) available |= QualityFeature.MultipleLights;
        return (available & feature) == feature;
    }

    public static QualitySnapshot Fallback { get; } = new(
        QualityTier.Minimal, 0.5f, false, 0, 0, 1, 1, false, 200, 100f, 30);
}
