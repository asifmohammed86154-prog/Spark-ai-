using Spark.Core;

namespace Spark.Engine;

public enum LightType
{
    Directional = 0,
    Point = 1,
    Spot = 2
}

/// <summary>A light. How many of these are actually rendered is decided by the machine, not the author.</summary>
public sealed class Light : Component
{
    [SerializeField]
    public LightType Type = LightType.Directional;

    [SerializeField]
    public Color32 Color = Color32.White;

    [SerializeField, Range(0f, 10f)]
    public float Intensity = 1f;

    [SerializeField, Range(0f, 500f)]
    public float Range = 10f;

    [SerializeField]
    public bool CastsShadows = true;

    /// <summary>
    /// False when the current machine's <c>maxVisibleLights</c> budget is already spent. The renderer
    /// decides this; a light never decides it for itself.
    /// </summary>
    public bool IsVisibleThisFrame { get; internal set; } = true;
}
