using System;
using System.Collections.Generic;
using Spark.Core;

namespace Spark.Rendering;

/// <summary>One potentially visible object, in a form the renderer can consume without knowing about scenes.</summary>
public readonly record struct VisibleRenderer(
    int MeshHandle,
    int MaterialHandle,
    Matrix4x4 LocalToWorld,
    Color32 Tint,
    Vector3 WorldPosition,
    float BoundsRadius);

/// <summary>
/// Supplies visible renderers. Implemented by the scene, so <c>Spark.Rendering</c> never has to know
/// what a GameObject is and the dependency stays Engine → Rendering (ADR-008).
/// </summary>
public interface IRenderableSource
{
    /// <summary>Appends every renderer within <paramref name="maxDistance"/> of <paramref name="cameraPosition"/>.</summary>
    int CollectVisible(Vector3 cameraPosition, float maxDistance, List<VisibleRenderer> output);
}

/// <summary>
/// Turns a scene into a <see cref="RenderFrame"/>: cull, sort, fill. Quality-aware — a lower tier
/// culls harder, so the governor's <c>drawDistance</c> lever actually reduces work.
/// </summary>
public sealed class RenderPipeline
{
    private readonly List<VisibleRenderer> _visible = new();

    public int VisibleCount => _visible.Count;

    public int CulledCount { get; private set; }

    /// <summary>
    /// Fills <paramref name="target"/> for one frame. Returns the number of draw commands produced.
    /// </summary>
    public int BuildFrame(
        IRenderableSource source,
        Matrix4x4 view,
        Matrix4x4 projection,
        Vector3 cameraPosition,
        QualitySettings quality,
        int frameIndex,
        RenderTargetInfo targetInfo,
        RenderFrame target,
        ObjectPool<DrawCommand> pool)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(quality);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(pool);

        _visible.Clear();
        target.Reset();

        int found = source.CollectVisible(cameraPosition, quality.DrawDistance, _visible);
        CulledCount = Mathf.Max(0, found - _visible.Count);

        // Sort by material so a real backend can merge state changes. Stable enough for v0.
        _visible.Sort(static (a, b) => a.MaterialHandle.CompareTo(b.MaterialHandle));

        target.FrameIndex = frameIndex;
        target.View = view;
        target.Projection = projection;
        target.CameraPosition = cameraPosition;
        target.BackbufferWidth = targetInfo.Width;
        target.BackbufferHeight = targetInfo.Height;

        foreach (VisibleRenderer visible in _visible)
        {
            DrawCommand command = pool.Get();
            command.MeshHandle = visible.MeshHandle;
            command.MaterialHandle = visible.MaterialHandle;
            command.LocalToWorld = visible.LocalToWorld;
            command.Tint = visible.Tint;
            target.Commands.Add(command);
        }

        return target.Commands.Count;
    }

    /// <summary>Returns commands to the pool once the backend is done with them.</summary>
    public static void Release(RenderFrame frame, ObjectPool<DrawCommand> pool)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(pool);

        foreach (DrawCommand command in frame.Commands)
        {
            command.Reset();
            pool.Release(command);
        }
        frame.Reset();
    }
}
