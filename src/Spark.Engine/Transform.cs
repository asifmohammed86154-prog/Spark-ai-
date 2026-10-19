using System;
using System.Collections.Generic;
using Spark.Core;

namespace Spark.Engine;

/// <summary>
/// Position, rotation and scale of a <see cref="GameObject"/>, plus its place in the hierarchy.
/// Every GameObject has exactly one, created with it.
///
/// Rotation is authored in Euler degrees (<see cref="RotationEuler"/>) and that is the stored value;
/// <see cref="Rotation"/> is derived from it. Storing the angles rather than the quaternion is what
/// lets a scene file round-trip through save/load without drifting, and it is what the inspector edits.
/// </summary>
public sealed class Transform
{
    private Transform? _parent;
    private readonly List<Transform> _children = new();

    internal Transform(GameObject owner) => GameObject = owner;

    public GameObject GameObject { get; }

    /// <summary>Position relative to the parent, or world position when there is no parent.</summary>
    public Vector3 Position { get; set; }

    /// <summary>Rotation in degrees, applied in Unity's intrinsic Z-X-Y order. The authored value.</summary>
    public Vector3 RotationEuler { get; set; }

    public Vector3 Scale { get; set; } = Vector3.One;

    public Quaternion Rotation
    {
        get => Quaternion.Euler(RotationEuler);
        set => RotationEuler = value.ToEulerAngles();
    }

    public Transform? Parent => _parent;

    public IReadOnlyList<Transform> Children => _children;

    public bool IsRoot => _parent is null;

    /// <summary>Local-to-world matrix, walking up the hierarchy.</summary>
    public Matrix4x4 LocalToWorldMatrix
    {
        get
        {
            Matrix4x4 local = Matrix4x4.CreateTRS(Position, Rotation, Scale);
            return _parent is null ? local : _parent.LocalToWorldMatrix * local;
        }
    }

    public Vector3 WorldPosition => _parent is null
        ? Position
        : _parent.LocalToWorldMatrix.TransformPoint(Position);

    public Quaternion WorldRotation => _parent is null ? Rotation : _parent.WorldRotation * Rotation;

    /// <summary>The world-space direction this transform's local +Z axis points at.</summary>
    public Vector3 Forward => WorldRotation.Rotate(Vector3.Forward);

    public Vector3 Up => WorldRotation.Rotate(Vector3.Up);

    public Vector3 Right => WorldRotation.Rotate(Vector3.Right);

    /// <summary>Adds to the Euler rotation, in degrees.</summary>
    public void Rotate(float xDegrees, float yDegrees, float zDegrees) =>
        RotationEuler = RotationEuler + new Vector3(xDegrees, yDegrees, zDegrees);

    public void Rotate(Vector3 degrees) => RotationEuler = RotationEuler + degrees;

    /// <summary>Adds to the local position.</summary>
    public void Translate(Vector3 delta) => Position += delta;

    public void SetParent(Transform? newParent)
    {
        if (ReferenceEquals(_parent, newParent)) return;
        if (newParent is not null && newParent.IsDescendantOf(this))
            throw new InvalidOperationException($"Cannot parent '{newParent.GameObject.Name}' under '{GameObject.Name}': that would create a cycle.");

        _parent?._children.Remove(this);
        _parent = newParent;
        newParent?._children.Add(this);
    }

    public bool IsDescendantOf(Transform ancestor)
    {
        for (Transform? t = _parent; t is not null; t = t._parent)
        {
            if (ReferenceEquals(t, ancestor)) return true;
        }
        return false;
    }

    /// <summary>This transform, then every descendant, depth-first.</summary>
    public IEnumerable<Transform> SelfAndDescendants()
    {
        yield return this;
        foreach (Transform child in _children)
        {
            foreach (Transform descendant in child.SelfAndDescendants())
                yield return descendant;
        }
    }

    /// <summary>Number of transforms below this one.</summary>
    public int Depth
    {
        get
        {
            int depth = 0;
            for (Transform? t = _parent; t is not null; t = t._parent) depth++;
            return depth;
        }
    }

    public override string ToString() =>
        $"'{GameObject.Name}' pos={Position} rot={RotationEuler} scale={Scale}";
}
