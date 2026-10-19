using System;
using System.Collections.Generic;
using Spark.Core;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>
/// A named thing in a scene that holds components. There is no inheritance tree of game classes in
/// Spark: behaviour comes from the components attached here, which is the whole point of the model.
/// </summary>
public sealed class GameObject
{
    private readonly List<Component> _components = new();
    private bool _active = true;

    public GameObject(SceneObjectId id, string name)
    {
        Id = id;
        Name = name;
        Transform = new Transform(this);
    }

    /// <summary>Stable id, written to the scene file. Never reused inside a scene.</summary>
    public SceneObjectId Id { get; }

    public string Name { get; set; }

    public string Tag { get; set; } = "Untagged";

    public int Layer { get; set; }

    public Transform Transform { get; }

    public Scene? Scene { get; internal set; }

    public IReadOnlyList<Component> Components => _components;

    /// <summary>Local active flag. Does not account for inactive parents — see <see cref="ActiveInHierarchy"/>.</summary>
    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            Scene?.NotifyActiveStateChanged(this);
        }
    }

    /// <summary>True only when this object and every ancestor are active. This is what the loop checks.</summary>
    public bool ActiveInHierarchy
    {
        get
        {
            if (!_active) return false;
            for (Transform? t = Transform.Parent; t is not null; t = t.Parent)
            {
                if (!t.GameObject.Active) return false;
            }
            return true;
        }
    }

    public T AddComponent<T>() where T : Component, new() => (T)AddComponent(typeof(T));

    public Component AddComponent(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!typeof(Component).IsAssignableFrom(type))
            throw new ArgumentException($"'{type.Name}' is not a Component.", nameof(type));

        if (type.GetConstructor(Type.EmptyTypes) is null)
            throw new ArgumentException($"'{type.Name}' needs a public parameterless constructor.", nameof(type));

        Component component = (Component)Activator.CreateInstance(type)!;
        component.GameObject = this;
        _components.Add(component);
        Scene?.NotifyComponentAdded(this);
        return component;
    }

    /// <summary>Returns null when absent rather than throwing — the compiler then forces a null check.</summary>
    public T? GetComponent<T>() where T : Component
    {
        foreach (Component component in _components)
        {
            if (component is T match) return match;
        }
        return null;
    }

    public Component? GetComponent(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        foreach (Component component in _components)
        {
            if (type.IsInstanceOfType(component)) return component;
        }
        return null;
    }

    public bool TryGetComponent<T>(out T? component) where T : Component
    {
        component = GetComponent<T>();
        return component is not null;
    }

    public List<T> GetComponents<T>(List<T> results) where T : Component
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        foreach (Component component in _components)
        {
            if (component is T match) results.Add(match);
        }
        return results;
    }

    public void RemoveComponent(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (!_components.Remove(component)) return;

        component.OnDestroy();
        Scene?.NotifyComponentRemoved(this);
    }

    /// <summary>Removes this object from its scene and destroys its components.</summary>
    public void Destroy()
    {
        Scene?.Remove(this);
        foreach (Component component in _components) component.OnDestroy();
        _components.Clear();
    }

    /// <summary>
    /// True when the component's <see cref="MinTierAttribute"/> is satisfied by the machine Spark is
    /// running on. Checked by the loop, which is how decoration switches itself off on weak hardware.
    /// </summary>
    public static bool SatisfiesMinTier(Type componentType)
    {
        ArgumentNullException.ThrowIfNull(componentType);
        if (Attribute.GetCustomAttribute(componentType, typeof(MinTierAttribute)) is not MinTierAttribute minTier)
            return true;
        return Quality.Current.Tier.IsAtLeast(minTier.Tier);
    }

    public override string ToString() => $"'{Name}' (id {Id}, {_components.Count} components)";
}
