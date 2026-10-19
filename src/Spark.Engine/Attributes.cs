using System;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>Marks a field as authored data: it appears in the inspector and is written to the scene file.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class SerializeFieldAttribute : Attribute
{
}

/// <summary>Keeps a serialised field out of the inspector. Still saved.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class HideInInspectorAttribute : Attribute
{
}

/// <summary>Clamps a numeric field in the inspector and validates it on load.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class RangeAttribute : Attribute
{
    public RangeAttribute(float min, float max)
    {
        Min = min;
        Max = max;
    }

    public float Min { get; }
    public float Max { get; }
}

/// <summary>Draws a heading above the field in the inspector.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class HeaderAttribute : Attribute
{
    public HeaderAttribute(string text) => Text = text;

    public string Text { get; }
}

/// <summary>Hover text for the inspector.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class TooltipAttribute : Attribute
{
    public TooltipAttribute(string text) => Text = text;

    public string Text { get; }
}

/// <summary>
/// Declares that this method costs a graphics feature. Spark skips the call when the current tier
/// does not provide it, so a game declares cost without ever choosing a quality level.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class QualityCostAttribute : Attribute
{
    public QualityCostAttribute(QualityFeature feature) => Feature = feature;

    public QualityFeature Feature { get; }

    /// <summary>True when the current machine affords this feature.</summary>
    public bool IsAffordable => Quality.Current.Supports(Feature);
}

/// <summary>
/// Disables the component entirely below a tier. Use for expensive decoration that should simply not
/// exist on a weak machine.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class MinTierAttribute : Attribute
{
    public MinTierAttribute(QualityTier tier) => Tier = tier;

    public QualityTier Tier { get; }

    public bool IsSatisfied => Quality.Current.Tier.IsAtLeast(Tier);
}
