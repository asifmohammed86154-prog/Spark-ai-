using System;
using System.Collections.Generic;

namespace Spark.Core;

/// <summary>
/// Minimal typed publish/subscribe bus. The engine uses it for cross-subsystem signals
/// (quality changed, scene loaded, object selected) so subsystems never reference each other.
/// Not thread-safe; the engine is single-threaded by design (ADR-005).
/// </summary>
public sealed class EventBus
{
    private readonly Dictionary<Type, Delegate> _handlers = new();

    public void Subscribe<T>(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Type key = typeof(T);
        if (_handlers.TryGetValue(key, out Delegate? existing) && existing is Action<T> typed)
        {
            if (Delegate.Combine(typed, handler) is Action<T> combined) _handlers[key] = combined;
            else _handlers.Remove(key);
        }
        else
        {
            _handlers[key] = handler;
        }
    }

    public void Unsubscribe<T>(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Type key = typeof(T);
        if (_handlers.TryGetValue(key, out Delegate? existing) && existing is Action<T> typed)
        {
            Delegate? remaining = Delegate.Remove(typed, handler);
            if (remaining is null) _handlers.Remove(key);
            else _handlers[key] = remaining;
        }
    }

    public void Publish<T>(T message)
    {
        if (_handlers.TryGetValue(typeof(T), out Delegate? handler) && handler is Action<T> typed)
            typed(message);
    }

    public void Clear() => _handlers.Clear();

    public int SubscriberCount<T>() =>
        _handlers.TryGetValue(typeof(T), out Delegate? handler) && handler is Action<T> typed
            ? typed.GetInvocationList().Length
            : 0;
}
