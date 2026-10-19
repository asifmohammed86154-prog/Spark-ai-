using System;

namespace Spark.Rendering;

/// <summary>
/// The game-code-facing window onto graphics quality. Read-only by design.
///
/// A script can ask what quality it is getting and react to a change. It cannot set quality — the only
/// writer is <see cref="FrameGovernor"/>. That asymmetry is what makes "graphics depend on the user's
/// computer" true for every game built on Spark, not just well-behaved ones (ADR-003).
/// </summary>
public static class Quality
{
    private static QualitySnapshot _current = QualitySnapshot.Fallback;

    /// <summary>Raised after the governor changes settings. Subscribe to rebuild LODs, particle pools, etc.</summary>
    public static event Action<QualitySnapshot>? SettingsChanged;

    public static QualitySnapshot Current => _current;

    /// <summary>The machine Spark resolved at startup. Never null after <see cref="Initialize"/>.</summary>
    public static HardwareProfile Hardware { get; private set; } = HardwareProfile.Fallback;

    /// <summary>Per-axis and composite scores behind the tier decision. For the F3 overlay and <c>spark doctor</c>.</summary>
    public static HardwareScore Score { get; private set; }

    /// <summary>The tier the machine was classified as at startup, before the governor touched it.</summary>
    public static QualityTier StartupTier { get; private set; } = QualityTier.Minimal;

    /// <summary>True when a game asked for <c>"mode": "Fixed"</c> and the governor is only observing.</summary>
    public static bool IsFixedMode { get; private set; }

    /// <summary>Called once at startup by the game host. Not part of the scripting API.</summary>
    public static void Initialize(HardwareProfile hardware, HardwareScore score, QualitySettings settings, bool fixedMode)
    {
        ArgumentNullException.ThrowIfNull(hardware);
        ArgumentNullException.ThrowIfNull(settings);

        Hardware = hardware;
        Score = score;
        StartupTier = settings.Tier;
        IsFixedMode = fixedMode;
        Publish(settings);
    }

    /// <summary>Called by the governor after any change. Not part of the scripting API.</summary>
    public static void Publish(QualitySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _current = settings.ToSnapshot();
        SettingsChanged?.Invoke(_current);
    }

    /// <summary>Resets to the fallback state. Used by tests.</summary>
    public static void Reset()
    {
        Hardware = HardwareProfile.Fallback;
        Score = default;
        StartupTier = QualityTier.Minimal;
        IsFixedMode = false;
        _current = QualitySnapshot.Fallback;
    }
}
