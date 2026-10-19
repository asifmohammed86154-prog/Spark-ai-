using System;
using System.Collections.Generic;

namespace Spark.Core;

/// <summary>
/// Reuse pool. Spark bans per-frame allocation in hot paths (ADR-001), so anything created and
/// destroyed repeatedly — draw commands, raycast hits, temp lists — comes from here.
/// </summary>
public sealed class ObjectPool<T> where T : class
{
    private readonly Stack<T> _items;
    private readonly Func<T> _create;
    private readonly Action<T>? _onGet;
    private readonly Action<T>? _onRelease;
    private readonly int _maxSize;

    public ObjectPool(Func<T> create, Action<T>? onGet = null, Action<T>? onRelease = null, int maxSize = 128)
    {
        ArgumentNullException.ThrowIfNull(create);
        if (maxSize < 1) throw new ArgumentOutOfRangeException(nameof(maxSize), "Pool size must be at least 1.");

        _create = create;
        _onGet = onGet;
        _onRelease = onRelease;
        _maxSize = maxSize;
        _items = new Stack<T>();
    }

    /// <summary>Items currently parked in the pool, not checked out.</summary>
    public int CountInactive => _items.Count;

    public T Get()
    {
        T item = _items.Count > 0 ? _items.Pop() : _create();
        _onGet?.Invoke(item);
        return item;
    }

    public void Release(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _onRelease?.Invoke(item);
        if (_items.Count < _maxSize) _items.Push(item);
    }

    public void Clear() => _items.Clear();
}
