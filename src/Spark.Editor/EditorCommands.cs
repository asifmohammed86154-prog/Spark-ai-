using System;
using System.Collections.Generic;
using System.Reflection;
using Spark.Engine;

namespace Spark.Editor;

/// <summary>
/// A reversible edit. Every panel goes through <see cref="EditorApp.Execute"/> with one of these, which
/// is what makes undo/redo possible at all — no panel ever writes to a GameObject directly.
/// </summary>
public interface IEditorCommand
{
    string Description { get; }

    void Do();

    void Undo();
}

public sealed class RenameCommand : IEditorCommand
{
    private readonly GameObject _target;
    private readonly string _previous;

    public RenameCommand(GameObject target, string newName)
    {
        ArgumentNullException.ThrowIfNull(target);
        _target = target;
        _previous = target.Name;
        NewName = newName;
    }

    public string NewName { get; }

    public string Description => $"Rename '{_previous}' to '{NewName}'";

    public void Do() => _target.Name = NewName;

    public void Undo() => _target.Name = _previous;
}

/// <summary>Edits one serialised field. This is what the inspector emits for every keystroke-commit.</summary>
public sealed class SetFieldCommand : IEditorCommand
{
    private readonly Component _component;
    private readonly FieldInfo _field;
    private readonly object? _previous;

    public SetFieldCommand(Component component, string fieldName, object? newValue)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);

        _component = component;
        _field = component.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new ArgumentException($"'{component.GetType().Name}' has no field '{fieldName}'.", nameof(fieldName));

        _previous = _field.GetValue(component);
        NewValue = newValue;
    }

    public object? NewValue { get; }

    public string Description => $"Set {_component.GetType().Name}.{_field.Name} = {NewValue}";

    public void Do() => _field.SetValue(_component, NewValue);

    public void Undo() => _field.SetValue(_component, _previous);
}

public sealed class SetTransformCommand : IEditorCommand
{
    private readonly Transform _transform;
    private readonly Core.Vector3 _previousPosition;
    private readonly Core.Vector3 _previousRotation;
    private readonly Core.Vector3 _previousScale;

    public SetTransformCommand(
        Transform transform,
        Core.Vector3? position = null,
        Core.Vector3? rotationEuler = null,
        Core.Vector3? scale = null)
    {
        ArgumentNullException.ThrowIfNull(transform);
        _transform = transform;
        _previousPosition = transform.Position;
        _previousRotation = transform.RotationEuler;
        _previousScale = transform.Scale;

        NewPosition = position ?? transform.Position;
        NewRotationEuler = rotationEuler ?? transform.RotationEuler;
        NewScale = scale ?? transform.Scale;
    }

    public Core.Vector3 NewPosition { get; }
    public Core.Vector3 NewRotationEuler { get; }
    public Core.Vector3 NewScale { get; }

    public string Description => $"Transform '{_transform.GameObject.Name}'";

    public void Do()
    {
        _transform.Position = NewPosition;
        _transform.RotationEuler = NewRotationEuler;
        _transform.Scale = NewScale;
    }

    public void Undo()
    {
        _transform.Position = _previousPosition;
        _transform.RotationEuler = _previousRotation;
        _transform.Scale = _previousScale;
    }
}

/// <summary>Adds a component and removes it again on undo.</summary>
public sealed class AddComponentCommand : IEditorCommand
{
    private readonly GameObject _target;
    private Component? _added;

    public AddComponentCommand(GameObject target, Type componentType)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(componentType);
        _target = target;
        ComponentType = componentType;
    }

    public Type ComponentType { get; }

    public string Description => $"Add {ComponentType.Name} to '{_target.Name}'";

    public void Do() => _added = _target.AddComponent(ComponentType);

    public void Undo()
    {
        if (_added is null) return;
        _target.RemoveComponent(_added);
        _added = null;
    }
}

/// <summary>Sets the active flag. Deleting an object is a separate command in a later milestone.</summary>
public sealed class SetActiveCommand : IEditorCommand
{
    private readonly GameObject _target;
    private readonly bool _previous;

    public SetActiveCommand(GameObject target, bool active)
    {
        ArgumentNullException.ThrowIfNull(target);
        _target = target;
        _previous = target.Active;
        NewValue = active;
    }

    public bool NewValue { get; }

    public string Description => $"{(NewValue ? "Enable" : "Disable")} '{_target.Name}'";

    public void Do() => _target.Active = NewValue;

    public void Undo() => _target.Active = _previous;
}

/// <summary>Groups several commands into one undo step, so "duplicate object" undoes in one press.</summary>
public sealed class CompositeCommand : IEditorCommand
{
    private readonly List<IEditorCommand> _commands = new();

    public CompositeCommand(string description) => Description = description;

    public string Description { get; }

    public IReadOnlyList<IEditorCommand> Commands => _commands;

    public CompositeCommand Add(IEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Add(command);
        return this;
    }

    public void Do()
    {
        foreach (IEditorCommand command in _commands) command.Do();
    }

    public void Undo()
    {
        for (int i = _commands.Count - 1; i >= 0; i--) _commands[i].Undo();
    }
}
