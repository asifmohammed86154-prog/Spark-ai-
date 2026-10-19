using System;
using System.Collections.Generic;
using Spark.Core;

namespace Spark.Engine;

/// <summary>Where input comes from. Swappable so tests can drive a game deterministically.</summary>
public interface IInputSource
{
    void Poll();

    bool IsButtonDown(string button);

    bool IsButtonHeld(string button);

    float GetAxis(string axis);

    Vector3 MousePosition { get; }
}

/// <summary>
/// Input, read by game code. Values are a snapshot taken once per frame by the loop, so a frame can
/// never observe two different input states halfway through.
/// </summary>
public static class Input
{
    public static IInputSource? Source { get; set; }

    public static bool GetButtonDown(string button) => Source?.IsButtonDown(button) ?? false;

    public static bool GetButton(string button) => Source?.IsButtonHeld(button) ?? false;

    public static float GetAxis(string axis) => Source?.GetAxis(axis) ?? 0f;

    public static Vector3 MousePosition => Source?.MousePosition ?? Vector3.Zero;

    public static void Poll() => Source?.Poll();
}

/// <summary>
/// Input fed by code rather than a keyboard. This is what makes gameplay testable: a test can play
/// 600 frames of a game with a scripted controller and assert the result.
/// </summary>
public sealed class ScriptedInput : IInputSource
{
    private readonly HashSet<string> _down = new(StringComparer.Ordinal);
    private readonly HashSet<string> _held = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _axes = new(StringComparer.Ordinal);

    public Vector3 MousePosition { get; set; }

    public int PollCount { get; private set; }

    public void Poll() => PollCount++;

    public bool IsButtonDown(string button) => _down.Contains(button);

    public bool IsButtonHeld(string button) => _held.Contains(button);

    public float GetAxis(string axis) => _axes.TryGetValue(axis, out float value) ? value : 0f;

    public ScriptedInput Press(string button)
    {
        _down.Add(button);
        _held.Add(button);
        return this;
    }

    public ScriptedInput Release(string button)
    {
        _down.Remove(button);
        _held.Remove(button);
        return this;
    }

    /// <summary>Clears the one-frame "just pressed" set. The loop calls this at the end of each frame.</summary>
    public void EndFrame() => _down.Clear();

    public ScriptedInput SetAxis(string axis, float value)
    {
        _axes[axis] = value;
        return this;
    }

    public void Clear()
    {
        _down.Clear();
        _held.Clear();
        _axes.Clear();
    }
}
