using Spark.Engine;
using Spark.Rendering;

/// <summary>
/// Shows the one thing a game script is allowed to do with graphics quality: read it and react.
/// There is no setter, because on Spark the player's machine decides quality, not the game.
/// </summary>
public class QualityReadout : Component
{
    [SerializeField, Range(1f, 30f), Tooltip("Seconds between reports")]
    public float ReportEverySeconds = 5f;

    private float _nextReport;

    public override void Awake()
    {
        Quality.SettingsChanged += OnQualityChanged;
    }

    public override void OnDestroy()
    {
        Quality.SettingsChanged -= OnQualityChanged;
    }

    public override void Start()
    {
        QualitySnapshot quality = Quality.Current;
        Log.Info($"Running on {quality.Tier} at render scale {quality.RenderScale:0.00}. " +
                 $"Spark chose this from the machine, not from a setting.");
    }

    public override void Update()
    {
        if (Time.Current < _nextReport) return;
        _nextReport = Time.Current + ReportEverySeconds;

        QualitySnapshot quality = Quality.Current;
        Log.Info($"quality {quality.Tier}, scale {quality.RenderScale:0.00}, " +
                 $"shadows {(quality.ShadowsEnabled ? quality.ShadowResolution.ToString() : "off")}, " +
                 $"lights {quality.MaxVisibleLights}, budget {quality.TargetFrameRate} fps");
    }

    private void OnQualityChanged(QualitySnapshot quality)
    {
        // The governor just moved. This is where a game would rebuild a LOD or resize a particle pool.
        Log.Info($"Quality is now {quality.Tier} at render scale {quality.RenderScale:0.00}.");
    }
}
