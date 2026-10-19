using System;
using System.Globalization;
using Spark.Core;

namespace Spark.Rendering;

/// <summary>
/// Stage 4: the feedback loop that makes adaptive graphics actually work.
///
/// A tier picked at startup is only a guess. The machine might have been misclassified (unknown GPU),
/// it might be thermally throttling, another process might be eating the GPU. So Spark measures every
/// frame and adjusts, cheapest lever first, until the target frame rate holds.
///
/// Scaling DOWN walks this ladder and stops at the first lever that helps:
///   renderScale → particleBudget → shadowResolution → shadows off → lights → MSAA → drop a tier
///
/// Scaling UP walks it backwards, but only after a full second of proven headroom, and it can climb
/// into a higher tier once everything in the current one is restored.
///
/// Hysteresis (headroom at 0.80x budget, overshoot at 1.15x) plus a cooldown means quality can never
/// visibly oscillate.
/// </summary>
public sealed class FrameGovernor
{
    private readonly QualityTable _table;
    private readonly QualityScaler _scaler;

    private QualitySettings _settings;
    private float _smoothedFrameMs;
    private int _overshootStreak;
    private int _headroomStreak;
    private int _cooldownFrames;
    private int _frameIndex;

    public FrameGovernor(QualityTable table, QualitySettings initialSettings, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(initialSettings);

        _table = table;
        _scaler = new QualityScaler(table);
        _settings = initialSettings.Clone();
        Enabled = enabled;
        LastAction = GovernorAction.None;
    }

    /// <summary>When false the governor observes and reports but never changes anything (<c>"mode": "Fixed"</c>).</summary>
    public bool Enabled { get; set; }

    public QualitySettings Current => _settings;

    public QualityTier Tier => _settings.Tier;

    /// <summary>Exponentially-weighted moving average of frame time. Zero until the first sample.</summary>
    public float SmoothedFrameMs => _smoothedFrameMs;

    public float TargetFrameMs => _settings.TargetFrameRate > 0 ? 1000f / _settings.TargetFrameRate : 16.6f;

    public GovernorAction LastAction { get; private set; }

    public int FrameIndex => _frameIndex;

    /// <summary>How far the governor has wandered from the tier it started on, in levers. For diagnostics.</summary>
    public int AdjustmentsMade { get; private set; }

    /// <summary>Feeds one measured frame in and returns what the governor changed.</summary>
    public GovernorAction Update(float frameMilliseconds)
    {
        _frameIndex++;
        if (_cooldownFrames > 0) _cooldownFrames--;

        if (!Enabled || frameMilliseconds <= 0f || float.IsNaN(frameMilliseconds))
        {
            LastAction = GovernorAction.None;
            return GovernorAction.None;
        }

        GovernorConfig cfg = _table.Governor;
        _smoothedFrameMs = _smoothedFrameMs <= 0f
            ? frameMilliseconds
            : _smoothedFrameMs * (1f - cfg.SmoothingAlpha) + frameMilliseconds * cfg.SmoothingAlpha;

        float budget = TargetFrameMs;

        if (_smoothedFrameMs > budget * cfg.OvershootRatio)
        {
            _overshootStreak++;
            _headroomStreak = 0;
        }
        else if (_smoothedFrameMs < budget * cfg.HeadroomRatio)
        {
            _headroomStreak++;
            _overshootStreak = 0;
        }
        else
        {
            // Inside the hysteresis band: the machine is coping. Deliberately do nothing.
            _overshootStreak = 0;
            _headroomStreak = 0;
        }

        if (_overshootStreak >= cfg.OvershootSamplesRequired)
        {
            _overshootStreak = 0;
            LastAction = StepDown();
            return LastAction;
        }

        if (_headroomStreak >= cfg.HeadroomSamplesRequired)
        {
            _headroomStreak = 0;
            LastAction = StepUp();
            return LastAction;
        }

        LastAction = GovernorAction.None;
        return GovernorAction.None;
    }

    private float RenderScaleFloor =>
        _settings.Tier == QualityTier.Minimal ? _table.Governor.RenderScaleHardFloor : _table.Governor.RenderScaleFloor;

    private GovernorAction StepDown()
    {
        GovernorConfig cfg = _table.Governor;
        float floor = RenderScaleFloor;

        if (_settings.RenderScale - cfg.RenderScaleStep >= floor - 1e-4f)
        {
            _settings.RenderScale = Mathf.Max(floor, _settings.RenderScale - cfg.RenderScaleStep);
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.ParticleBudget > 200)
        {
            _settings.ParticleBudget = Mathf.Max(200, _settings.ParticleBudget / 2);
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.ShadowsEnabled && _settings.ShadowResolution > 512)
        {
            _settings.ShadowResolution /= 2;
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.ShadowsEnabled)
        {
            _settings.ShadowsEnabled = false;
            _settings.ShadowResolution = 0;
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.MaxVisibleLights > 1)
        {
            _settings.MaxVisibleLights = Mathf.Max(1, _settings.MaxVisibleLights / 2);
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.AntiAliasing > 0)
        {
            _settings.AntiAliasing = Mathf.Max(0, _settings.AntiAliasing / 2);
            AdjustmentsMade++;
            return GovernorAction.ScaledDown;
        }

        if (_settings.Tier > QualityTier.Minimal && _cooldownFrames == 0)
        {
            DropTier();
            return GovernorAction.TierDropped;
        }

        return GovernorAction.FloorReached;
    }

    private GovernorAction StepUp()
    {
        GovernorConfig cfg = _table.Governor;
        QualityTierDefinition def = _table.DefinitionOf(_settings.Tier);

        if (_settings.AntiAliasing < def.AntiAliasing)
        {
            _settings.AntiAliasing = Mathf.Min(def.AntiAliasing, Mathf.Max(1, _settings.AntiAliasing * 2));
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        if (_settings.MaxVisibleLights < def.MaxVisibleLights)
        {
            _settings.MaxVisibleLights = Mathf.Min(def.MaxVisibleLights, Mathf.Max(1, _settings.MaxVisibleLights * 2));
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        if (!_settings.ShadowsEnabled && def.ShadowsEnabled)
        {
            _settings.ShadowsEnabled = true;
            _settings.ShadowResolution = Mathf.Max(512, def.ShadowResolution / 2);
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        if (_settings.ShadowsEnabled && _settings.ShadowResolution < def.ShadowResolution)
        {
            _settings.ShadowResolution = Mathf.Min(def.ShadowResolution, Mathf.Max(512, _settings.ShadowResolution * 2));
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        if (_settings.ParticleBudget < def.ParticleBudget)
        {
            _settings.ParticleBudget = Mathf.Min(def.ParticleBudget, Mathf.Max(200, _settings.ParticleBudget * 2));
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        if (_settings.RenderScale < def.RenderScale - 1e-4f)
        {
            _settings.RenderScale = Mathf.Min(def.RenderScale, _settings.RenderScale + cfg.RenderScaleStep);
            AdjustmentsMade++;
            return GovernorAction.ScaledUp;
        }

        // Everything this tier offers is restored and there is still headroom: the tier itself was
        // too pessimistic. This is how an unidentified GPU climbs out of the conservative guess.
        if (_settings.Tier < _table.HighestTier && _cooldownFrames == 0)
        {
            RaiseTier();
            return GovernorAction.TierRaised;
        }

        return GovernorAction.CeilingReached;
    }

    private void DropTier()
    {
        _settings = _scaler.BuildSettings((QualityTier)((int)_settings.Tier - 1));
        _cooldownFrames = _table.Governor.TierDropCooldownFrames;
        _overshootStreak = 0;
        AdjustmentsMade++;
    }

    private void RaiseTier()
    {
        _settings = _scaler.BuildSettings((QualityTier)((int)_settings.Tier + 1));
        _cooldownFrames = _table.Governor.TierDropCooldownFrames;
        _headroomStreak = 0;
        AdjustmentsMade++;
    }

    /// <summary>Human-readable explanation of the last change, for the overlay and <c>spark run</c>.</summary>
    public string DescribeLastAction() => LastAction switch
    {
        GovernorAction.ScaledDown => "reduced quality to hold frame budget",
        GovernorAction.ScaledUp => "headroom available, restoring quality",
        GovernorAction.TierDropped => $"dropped to {_settings.Tier}",
        GovernorAction.TierRaised => $"raised to {_settings.Tier}",
        GovernorAction.FloorReached => "already at the lowest quality Spark will go",
        GovernorAction.CeilingReached => "already at the highest quality this machine was given",
        _ => "no change"
    };

    public string DescribeState() =>
        $"frame {_frameIndex}, smoothed {_smoothedFrameMs.ToString("0.00", CultureInfo.InvariantCulture)} ms " +
        $"vs budget {TargetFrameMs.ToString("0.00", CultureInfo.InvariantCulture)} ms, " +
        $"{_settings}, {_adjustmentsText()}";

    private string _adjustmentsText() =>
        AdjustmentsMade == 1 ? "1 adjustment" : $"{AdjustmentsMade.ToString(CultureInfo.InvariantCulture)} adjustments";
}
