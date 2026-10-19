using System;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>
/// The frame. One <see cref="Tick"/> call advances the simulation exactly once:
/// lifecycle pump → fixed-step physics/gameplay → Update → LateUpdate.
///
/// Physics runs on an accumulator so gameplay is deterministic regardless of frame rate, with a hard
/// cap on catch-up steps so a stall cannot produce a spiral of death.
/// </summary>
public sealed class EngineLoop
{
    private float _accumulator;

    public EngineLoop(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        Scene = scene;
    }

    public Scene Scene { get; }

    /// <summary>Fixed timestep in seconds. 50 Hz by default, matching the project convention.</summary>
    public float FixedDeltaTime { get; set; } = 0.02f;

    /// <summary>Maximum fixed steps per frame before the backlog is dropped.</summary>
    public int MaxCatchUpSteps { get; set; } = 5;

    /// <summary>Longest frame the loop will believe, in seconds. Guards against debugger pauses.</summary>
    public float MaxDeltaSeconds { get; set; } = 0.25f;

    public int FixedUpdateCount { get; private set; }

    public int UpdateCount { get; private set; }

    /// <summary>True once a backlog was dropped. Surfaced in the console because it means the machine is behind.</summary>
    public int DroppedBacklogs { get; private set; }

    public void Tick(float deltaSeconds)
    {
        if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds)) deltaSeconds = 0f;
        if (deltaSeconds < 0f) deltaSeconds = 0f;
        if (deltaSeconds > MaxDeltaSeconds) deltaSeconds = MaxDeltaSeconds;

        Time.FixedDeltaTime = FixedDeltaTime;
        Time.BeginFrame(deltaSeconds);

        PumpLifecycle();

        _accumulator += deltaSeconds;
        int steps = 0;
        while (_accumulator >= FixedDeltaTime && steps < MaxCatchUpSteps)
        {
            RunFixedUpdate();
            _accumulator -= FixedDeltaTime;
            steps++;
        }

        if (steps == MaxCatchUpSteps && _accumulator >= FixedDeltaTime)
        {
            // Behind schedule. Drop the backlog rather than falling further behind every frame.
            _accumulator = 0f;
            DroppedBacklogs++;
        }

        Time.FixedStepsThisFrame = steps;
        FixedUpdateCount += steps;

        RunUpdate();
        RunLateUpdate();

        UpdateCount++;
    }

    /// <summary>Awake/OnEnable/Start, in that order, for components that have not had them yet.</summary>
    private void PumpLifecycle()
    {
        foreach (GameObject go in Scene.Objects)
        {
            foreach (Component component in go.Components)
            {
                if (!component.AwakeCalled)
                {
                    component.AwakeCalled = true;
                    TryInvoke(component, static c => c.Awake());
                }

                bool active = go.ActiveInHierarchy && component.Enabled && GameObject.SatisfiesMinTier(component.GetType());

                if (active && !component.EnableNotified)
                {
                    component.EnableNotified = true;
                    TryInvoke(component, static c => c.OnEnable());
                }
                else if (!active && component.EnableNotified)
                {
                    component.EnableNotified = false;
                    TryInvoke(component, static c => c.OnDisable());
                }

                if (active && !component.StartCalled)
                {
                    component.StartCalled = true;
                    TryInvoke(component, static c => c.Start());
                }
            }
        }
    }

    private void RunFixedUpdate()
    {
        foreach (GameObject go in Scene.Objects)
        {
            if (!go.ActiveInHierarchy) continue;
            foreach (Component component in go.Components)
            {
                if (!component.Enabled) continue;
                TryInvoke(component, static c => c.FixedUpdate());
            }
        }
    }

    private void RunUpdate()
    {
        foreach (GameObject go in Scene.Objects)
        {
            if (!go.ActiveInHierarchy) continue;
            foreach (Component component in go.Components)
            {
                if (!component.Enabled) continue;
                TryInvoke(component, static c => c.Update());
            }
        }
    }

    private void RunLateUpdate()
    {
        foreach (GameObject go in Scene.Objects)
        {
            if (!go.ActiveInHierarchy) continue;
            foreach (Component component in go.Components)
            {
                if (!component.Enabled) continue;
                TryInvoke(component, static c => c.LateUpdate());
            }
        }
    }

    /// <summary>
    /// A throwing component must not take the whole game down. It is disabled and reported, which is
    /// the "fail soft in a shipped game" principle from the plan.
    /// </summary>
    private static void TryInvoke(Component component, Action<Component> body)
    {
        try
        {
            body(component);
        }
        catch (Exception ex)
        {
            component.Enabled = false;
            Log.Error($"{component.GetType().Name} threw and was disabled: {ex.GetType().Name}: {ex.Message}", component.GameObject);
        }
    }

    public void Reset()
    {
        _accumulator = 0f;
        FixedUpdateCount = 0;
        UpdateCount = 0;
        DroppedBacklogs = 0;
        Time.Reset();
    }
}
