using System;
using System.Collections.Generic;
using Spark.Engine;

namespace Spark.ProjectFormat;

/// <summary>
/// Maps the short type names used in scene files onto real component types.
/// Engine components are registered up front; a game registers its own at startup so its scripts can
/// be saved and loaded like any built-in component.
/// </summary>
public sealed class ComponentRegistry
{
    private readonly Dictionary<string, Type> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, string> _byType = new();

    public ComponentRegistry(bool registerBuiltins = true)
    {
        if (registerBuiltins)
        {
            Register<Camera>("Camera");
            Register<Light>("Light");
            Register<MeshRenderer>("MeshRenderer");
        }
    }

    public static ComponentRegistry Default { get; } = new();

    public int Count => _byName.Count;

    public void Register<T>(string name) where T : Component => Register(typeof(T), name);

    public void Register(Type type, string name)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Component name cannot be empty.", nameof(name));
        if (!typeof(Component).IsAssignableFrom(type))
            throw new ArgumentException($"'{type.Name}' is not a Component.", nameof(type));

        _byName[name] = type;
        _byType[type] = name;
    }

    public bool TryGetType(string name, out Type? type) => _byName.TryGetValue(name, out type);

    public string NameOf(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _byType.TryGetValue(type, out string? name) ? name : type.Name;
    }

    public string NameOf(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return NameOf(component.GetType());
    }

    public IReadOnlyCollection<string> RegisteredNames => _byName.Keys;
}
