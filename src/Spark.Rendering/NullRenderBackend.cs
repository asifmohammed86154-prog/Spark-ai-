using System;

namespace Spark.Rendering;

/// <summary>
/// The reference render backend: it draws nothing, but it *costs* something.
///
/// NullRenderBackend models the frame cost of a scene so the rest of the engine — including the whole
/// adaptive-graphics loop — can be exercised with no GPU present. That is what lets CI run the engine,
/// lets <c>spark run</c> work on a headless box, and lets a test assert that the governor really does
/// scale a struggling machine down.
///
/// <see cref="HardwareSpeedFactor"/> simulates the machine: 1.0 is a comfortable mid-range GPU,
/// 0.3 is a tired laptop, 3.0 is a flagship. Lower = slower.
/// </summary>
public sealed class NullRenderBackend : IRenderBackend
{
    /// <summary>Milliseconds per megapixel of shaded output at <see cref="HardwareSpeedFactor"/> 1.0.</summary>
    public const float MsPerMegapixel = 3.0f;

    /// <summary>Triangles attributed to each draw call, so triangle counts are not always zero.</summary>
    public const int TrianglesPerDraw = 900;

    private readonly DeviceCapabilities _capabilities;

    private RenderTargetInfo _target = new(1280, 720, false);
    private int _frameIndex;
    private int _drawCalls;
    private int _triangles;
    private float _renderScale = 1f;
    private float _cpuMs;
    private FrameStats _lastFrame;
    private QualitySettings _lastSettings = new();

    public NullRenderBackend(float hardwareSpeedFactor = 1f, DeviceCapabilities? capabilities = null)
    {
        if (hardwareSpeedFactor <= 0f)
            throw new ArgumentOutOfRangeException(nameof(hardwareSpeedFactor), "Speed factor must be positive.");

        HardwareSpeedFactor = hardwareSpeedFactor;
        _capabilities = capabilities ?? new DeviceCapabilities(
            $"null-renderer (speed {hardwareSpeedFactor.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)})",
            0f, 4096, false, true);
    }

    /// <summary>Simulated machine speed. 1.0 = mid-range GPU. Change it to simulate a different PC.</summary>
    public float HardwareSpeedFactor { get; set; }

    public string Name => "null";

    public DeviceCapabilities QueryDeviceCapabilities() => _capabilities;

    public void Initialize(RenderTargetInfo target) => _target = target;

    public void Submit(RenderFrame frame, QualitySettings quality)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(quality);

        _frameIndex++;
        _drawCalls = frame.Commands.Count;
        _triangles = _drawCalls * TrianglesPerDraw;
        _renderScale = quality.RenderScale;
        _lastSettings = quality;
        _cpuMs = EstimateCpuMs(frame);
    }

    public FrameStats Present()
    {
        float gpuMs = EstimateGpuMs();
        _lastFrame = new FrameStats(_frameIndex, _cpuMs + gpuMs, _cpuMs, gpuMs, _drawCalls, _triangles, _renderScale);
        return _lastFrame;
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Render target dimensions must be positive.");
        _target = new RenderTargetInfo(width, height, _target.VSync);
    }

    public void Shutdown() { }

    public FrameStats LastFrame => _lastFrame;

    private float MegapixelsShaded =>
        _target.Width * _target.Height * _renderScale * _renderScale / 1_000_000f;

    private float EstimateCpuMs(RenderFrame frame)
    {
        // Culling, sorting and command building: cheap, and almost independent of quality.
        return (0.4f + frame.Commands.Count * 0.002f) / MathF.Max(0.25f, HardwareSpeedFactor);
    }

    private float EstimateGpuMs()
    {
        float pixels = MegapixelsShaded;

        float shading = pixels * MsPerMegapixel;
        float shadows = _lastSettings.ShadowsEnabled ? _lastSettings.ShadowResolution / 1024f * 1.2f : 0f;
        float msaa = _lastSettings.AntiAliasing * 0.12f * pixels;
        float post = _lastSettings.PostProcessing ? 0.9f + pixels * 0.4f : 0f;
        float lights = _lastSettings.MaxVisibleLights * 0.05f * pixels;
        float particles = _lastSettings.ParticleBudget / 1000f * 0.06f;
        float draws = _drawCalls * 0.004f;

        return (shading + shadows + msaa + post + lights + particles + draws) / MathF.Max(0.05f, HardwareSpeedFactor);
    }
}
