using System.Collections.Generic;
using Spark.Core;

namespace Spark.Rendering;

/// <summary>What a GPU reported about itself. The honest half of the hardware probe.</summary>
public sealed record DeviceCapabilities(
    string DeviceName,
    float VramGb,
    int MaxTextureSize,
    bool SupportsCompute,
    bool IsSoftwareRasterizer)
{
    /// <summary>Capabilities for "no GPU here at all".</summary>
    public static DeviceCapabilities None { get; } = new("none", 0f, 0, false, true);
}

/// <summary>The backbuffer a backend draws into.</summary>
public readonly record struct RenderTargetInfo(int Width, int Height, bool VSync);

/// <summary>
/// The only rendering abstraction in Spark (ADR-008). The managed engine never sees a GPU handle;
/// it hands over one immutable <see cref="RenderFrame"/> per frame and gets back timing.
///
/// <see cref="NullRenderBackend"/> is the reference implementation and the default in CI: it makes the
/// whole engine runnable with no GPU at all, which is a hard requirement for every subsystem.
/// </summary>
public interface IRenderBackend
{
    /// <summary>Backend name for logs, e.g. "null", "vulkan", "d3d12".</summary>
    string Name { get; }

    DeviceCapabilities QueryDeviceCapabilities();

    void Initialize(RenderTargetInfo target);

    /// <summary>Draws one frame at the given quality. Must not mutate <paramref name="frame"/>.</summary>
    void Submit(RenderFrame frame, QualitySettings quality);

    /// <summary>Returns the measured cost of the last submitted frame. Drives the governor.</summary>
    FrameStats Present();

    void Resize(int width, int height);

    void Shutdown();
}

/// <summary>One visible object, already culled and sorted. Pooled — see <see cref="RenderFrame"/>.</summary>
public sealed class DrawCommand
{
    public int MeshHandle;
    public int MaterialHandle;
    public Matrix4x4 LocalToWorld;
    public Color32 Tint;

    public void Reset()
    {
        MeshHandle = 0;
        MaterialHandle = 0;
        LocalToWorld = Matrix4x4.Identity;
        Tint = Color32.White;
    }
}

/// <summary>
/// Everything a backend needs to draw one frame. Reset and refilled each frame; never allocated
/// per frame (ADR-001).
/// </summary>
public sealed class RenderFrame
{
    public int FrameIndex;
    public Matrix4x4 View = Matrix4x4.Identity;
    public Matrix4x4 Projection = Matrix4x4.Identity;
    public Vector3 CameraPosition;
    public int BackbufferWidth = 1280;
    public int BackbufferHeight = 720;
    public List<DrawCommand> Commands { get; } = new();

    public void Reset() => Commands.Clear();

    public Matrix4x4 ViewProjection => Projection * View;
}
