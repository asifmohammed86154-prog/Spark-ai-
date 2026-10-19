using System;
using System.Collections.Generic;
using System.Reflection;
using Spark.Core;
using Spark.Engine;

namespace Spark.Editor;

/// <summary>One row of the hierarchy panel.</summary>
public readonly record struct HierarchyRow(SceneObjectId Id, string Name, int Depth, bool Active, bool IsSelected, int ChildCount);

/// <summary>
/// The hierarchy panel's data. A UI toolkit draws this list; it never walks the scene graph itself.
/// </summary>
public sealed class HierarchyModel
{
    private readonly List<HierarchyRow> _rows = new();

    public IReadOnlyList<HierarchyRow> Rows => _rows;

    public string Filter { get; set; } = string.Empty;

    public int Rebuild(Scene? scene, SceneObjectId? selection)
    {
        _rows.Clear();
        if (scene is null) return 0;

        foreach (GameObject go in scene.Objects)
        {
            if (Filter.Length > 0 && !go.Name.Contains(Filter, StringComparison.OrdinalIgnoreCase)) continue;

            _rows.Add(new HierarchyRow(
                go.Id,
                go.Name,
                go.Transform.Depth,
                go.Active,
                selection.HasValue && selection.Value == go.Id,
                go.Transform.Children.Count));
        }

        return _rows.Count;
    }
}

/// <summary>One editable row of the inspector.</summary>
public readonly record struct InspectorField(
    string Component,
    string Name,
    Type FieldType,
    object? Value,
    float RangeMin,
    float RangeMax,
    string Header,
    string Tooltip,
    bool HasRange);

/// <summary>
/// The inspector panel's data, produced by reflection over a component's serialised fields.
/// The UI just draws the list — which is why adding a new attribute never requires touching a toolkit.
/// </summary>
public sealed class InspectorModel
{
    private readonly List<InspectorField> _fields = new();

    public IReadOnlyList<InspectorField> Fields => _fields;

    public GameObject? Target { get; private set; }

    public int Rebuild(GameObject? selection)
    {
        _fields.Clear();
        Target = selection;
        if (selection is null) return 0;

        foreach (Component component in selection.Components)
        {
            string componentName = component.GetType().Name;
            string currentHeader = string.Empty;

            foreach (FieldInfo field in component.GetType()
                         .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.IsStatic || field.IsInitOnly || field.IsLiteral) continue;
                if (field.GetCustomAttribute<System.Runtime.CompilerServices.CompilerGeneratedAttribute>() is not null) continue;
                if (field.GetCustomAttribute<HideInInspectorAttribute>() is not null) continue;
                if (!field.IsPublic && field.GetCustomAttribute<SerializeFieldAttribute>() is null) continue;

                HeaderAttribute? header = field.GetCustomAttribute<HeaderAttribute>();
                if (header is not null) currentHeader = header.Text;

                RangeAttribute? range = field.GetCustomAttribute<RangeAttribute>();

                _fields.Add(new InspectorField(
                    componentName,
                    field.Name,
                    field.FieldType,
                    field.GetValue(component),
                    range?.Min ?? 0f,
                    range?.Max ?? 0f,
                    currentHeader,
                    field.GetCustomAttribute<TooltipAttribute>()?.Text ?? string.Empty,
                    range is not null));
            }
        }

        return _fields.Count;
    }

    /// <summary>Builds the command that applies an inspector edit, clamped to the field's declared range.</summary>
    public static IEditorCommand CreateEditCommand(Component component, string fieldName, object? value)
    {
        ArgumentNullException.ThrowIfNull(component);

        FieldInfo? field = component.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (field is not null && value is float floatValue)
        {
            RangeAttribute? range = field.GetCustomAttribute<RangeAttribute>();
            if (range is not null) value = Mathf.Clamp(floatValue, range.Min, range.Max);
        }

        return new SetFieldCommand(component, fieldName, value);
    }
}

/// <summary>Scene-view camera state. Orbit/pan/zoom live here so the editor camera never touches gameplay.</summary>
public sealed class ViewportModel
{
    public Vector3 Focus { get; set; }

    public float Yaw { get; set; } = 35f;

    public float Pitch { get; set; } = 20f;

    public float Distance { get; set; } = 10f;

    public EditorTool Tool { get; set; } = EditorTool.Move;

    /// <summary>Where the scene-view camera sits, derived from the orbit state.</summary>
    public Vector3 CameraPosition
    {
        get
        {
            float pitch = Pitch * Mathf.Deg2Rad;
            float yaw = Yaw * Mathf.Deg2Rad;
            float horizontal = Mathf.Cos(pitch) * Distance;
            return Focus + new Vector3(
                horizontal * Mathf.Sin(yaw),
                Mathf.Sin(pitch) * Distance,
                horizontal * Mathf.Cos(yaw));
        }
    }

    /// <summary>Points the scene camera at an object. Bound to the F key.</summary>
    public void Frame(Bounds bounds)
    {
        Focus = bounds.Center;
        Distance = Mathf.Max(2f, bounds.BoundingRadius * 3.5f);
    }

    public void Orbit(float deltaYaw, float deltaPitch)
    {
        Yaw = Mathf.Repeat(Yaw + deltaYaw, 360f);
        Pitch = Mathf.Clamp(Pitch + deltaPitch, -89f, 89f);
    }

    public void Zoom(float delta) => Distance = Mathf.Clamp(Distance * (1f - delta * 0.1f), 0.5f, 5000f);
}

public enum EditorTool
{
    Move = 0,
    Rotate = 1,
    Scale = 2
}

/// <summary>The console panel. Mirrors <see cref="Log"/> so errors can be selected back to their object.</summary>
public sealed class ConsoleModel
{
    private readonly List<LogEntry> _entries = new();
    private bool _subscribed;

    public IReadOnlyList<LogEntry> Entries => _entries;

    public int MaxEntries { get; set; } = 2000;

    public bool ShowInfo { get; set; } = true;

    public bool ShowWarnings { get; set; } = true;

    public bool ShowErrors { get; set; } = true;

    public void Attach()
    {
        if (_subscribed) return;
        Log.EntryLogged += OnEntry;
        _subscribed = true;
    }

    public void Detach()
    {
        if (!_subscribed) return;
        Log.EntryLogged -= OnEntry;
        _subscribed = false;
    }

    private void OnEntry(LogEntry entry)
    {
        if (entry.Level == LogLevel.Info && !ShowInfo) return;
        if (entry.Level == LogLevel.Warning && !ShowWarnings) return;
        if (entry.Level == LogLevel.Error && !ShowErrors) return;

        _entries.Add(entry);
        if (_entries.Count > MaxEntries) _entries.RemoveAt(0);
    }

    public void Clear() => _entries.Clear();
}
