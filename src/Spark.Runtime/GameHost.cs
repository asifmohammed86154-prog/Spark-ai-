using System;
using System.Collections.Generic;
using System.Diagnostics;
using Spark.Core;
using Spark.Engine;
using Spark.ProjectFormat;
using Spark.Rendering;

namespace Spark.Runtime;

public sealed class GameHostOptions
{
    /// <summary>Directory or <c>*.sparkproj</c> to run. Null runs an in-memory default scene.</summary>
    public string? ProjectPath { get; init; }

    /// <summary>
    /// Scene to run, bypassing the project file. Tests use this to pin the workload exactly, so a
    /// governor assertion cannot be broken by someone editing the sample scene.
    /// </summary>
    public Spark.Engine.Scene? Scene { get; init; }

    public int Frames { get; init; } = 300;

    /// <summary>Seconds the host pretends each frame took. Real backends override this with measured time.</summary>
    public float SimulatedDeltaSeconds { get; init; } = 1f / 60f;

    public int Width { get; init; } = 1280;

    public int Height { get; init; } = 720;

    /// <summary>Simulated machine speed for <see cref="NullRenderBackend"/>. 1.0 = mid-range GPU.</summary>
    public float HardwareSpeedFactor { get; init; } = 1f;

    public IRenderBackend? Backend { get; init; }

    public IHardwareProbe? Probe { get; init; }

    /// <summary>Side-by-side override for the quality table. Null uses the embedded table.</summary>
    public string? QualityTableOverride { get; init; }

    public bool Verbose { get; init; }
}

/// <summary>What happened over a run. Printed by <c>spark run</c> and asserted on in tests.</summary>
public sealed record RunSummary(
    int Frames,
    float TotalSeconds,
    float AverageFrameMs,
    float WorstFrameMs,
    float AverageFps,
    QualityTier StartupTier,
    QualityTier FinalTier,
    float FinalRenderScale,
    int GovernorAdjustments,
    int TotalDrawCalls,
    string TierJourney);

/// <summary>
/// Boots and runs a Spark game. The startup sequence here *is* the adaptive-graphics pipeline:
///
///   probe → classify → apply → govern, every frame
///
/// A game built with Spark runs the exact same sequence on the player's machine, which is why one
/// build serves a 4K workstation and a ten-year-old laptop.
/// </summary>
public sealed class GameHost
{
    private readonly RenderPipeline _pipeline = new();
    private readonly ObjectPool<DrawCommand> _commandPool = new(static () => new DrawCommand(), maxSize: 4096);
    private readonly RenderFrame _frame = new();
    private readonly List<string> _tierJourney = new();

    public GameHost(GameHostOptions? options = null)
    {
        Options = options ?? new GameHostOptions();

        Table = QualityTable.LoadWithOptionalOverride(Options.QualityTableOverride);
        Scaler = new QualityScaler(Table);

        Backend = Options.Backend ?? new NullRenderBackend(Options.HardwareSpeedFactor);
        Backend.Initialize(new RenderTargetInfo(Options.Width, Options.Height, false));

        // Stage 1: what machine is this? The backend is asked first so a real GPU report wins.
        Hardware = Options.Probe?.Probe() ?? new EnvironmentHardwareProbe(Backend).Probe();

        // Stage 2 + 3: score it, pick a tier, materialise the settings.
        Score = Scaler.Score(Hardware);
        QualitySettings resolved = ResolveStartupSettings();

        StartupTier = resolved.Tier;
        Governor = new FrameGovernor(Table, resolved, enabled: !FixedMode);
        Quality.Initialize(Hardware, Score, resolved, FixedMode);
        _tierJourney.Add(resolved.Tier.ToString());

        Scene = LoadScene();
        SceneManagerBridge.Manager ??= new SceneManager();
        SceneManagerBridge.Manager.Register(Scene);
        Loop = new EngineLoop(Scene);
    }

    public GameHostOptions Options { get; }

    public QualityTable Table { get; }

    public QualityScaler Scaler { get; }

    public IRenderBackend Backend { get; }

    public HardwareProfile Hardware { get; }

    public HardwareScore Score { get; }

    public bool FixedMode { get; private set; }

    /// <summary>The tier the machine was classified as, before the governor adjusted anything.</summary>
    public QualityTier StartupTier { get; }

    public FrameGovernor Governor { get; }

    public Scene Scene { get; }

    public EngineLoop Loop { get; }

    public int VisibleCount => _pipeline.VisibleCount;

    public int CulledCount => _pipeline.CulledCount;

    private QualitySettings ResolveStartupSettings()
    {
        ProjectFile? project = TryLoadProject();
        FixedMode = project?.Graphics.IsFixed ?? false;

        if (FixedMode && project is not null &&
            Enum.TryParse<QualityTier>(project.Graphics.FixedTier, ignoreCase: true, out QualityTier pinned))
        {
            Log.Info($"Graphics mode is Fixed; pinning tier '{pinned}' (the governor will observe but not adjust).");
            return Scaler.BuildSettings(pinned);
        }

        QualityTier tier = Scaler.Classify(Hardware);
        return Scaler.BuildSettings(tier);
    }

    private ProjectFile? TryLoadProject()
    {
        if (string.IsNullOrWhiteSpace(Options.ProjectPath)) return null;

        try
        {
            string? projectPath = System.IO.File.Exists(Options.ProjectPath)
                ? Options.ProjectPath
                : ProjectSerializer.FindProjectFile(Options.ProjectPath);

            return projectPath is null ? null : new ProjectSerializer().Load(projectPath);
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not read project at '{Options.ProjectPath}': {ex.Message}");
            return null;
        }
    }

    private Scene LoadScene()
    {
        if (Options.Scene is not null) return Options.Scene;

        if (!string.IsNullOrWhiteSpace(Options.ProjectPath))
        {
            try
            {
                string? projectPath = System.IO.File.Exists(Options.ProjectPath)
                    ? Options.ProjectPath
                    : ProjectSerializer.FindProjectFile(Options.ProjectPath);

                if (projectPath is not null)
                {
                    ProjectFile project = new ProjectSerializer().Load(projectPath);
                    string? directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(projectPath));

                    if (!string.IsNullOrWhiteSpace(project.EntryScene))
                    {
                        string scenePath = System.IO.Path.Combine(directory ?? ".", project.EntryScene);
                        if (System.IO.File.Exists(scenePath))
                        {
                            SceneSerializer serializer = new();
                            Scene loaded = serializer.Load(scenePath);
                            foreach (string warning in serializer.Warnings) Log.Warn(warning);
                            return loaded;
                        }

                        Log.Warn($"Entry scene '{project.EntryScene}' not found.");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Falling back to an empty scene: {ex.Message}");
            }
        }

        return BuildFallbackScene();
    }

    /// <summary>A camera, a light and a cube, so <c>spark run</c> with no arguments still does something.</summary>
    private static Scene BuildFallbackScene()
    {
        Scene scene = new("Fallback");

        GameObject camera = scene.CreateGameObject("Main Camera");
        camera.Tag = "MainCamera";
        camera.Transform.Position = new Vector3(0f, 1.5f, -5f);
        camera.AddComponent<Camera>();

        GameObject sun = scene.CreateGameObject("Directional Light");
        sun.Transform.RotationEuler = new Vector3(50f, -30f, 0f);
        sun.AddComponent<Light>();

        GameObject cube = scene.CreateGameObject("Cube");
        cube.Transform.Position = new Vector3(0f, 0.5f, 0f);
        cube.AddComponent<MeshRenderer>().Mesh = Mesh.CreateCube();

        return scene;
    }

    /// <summary>Runs <see cref="GameHostOptions.Frames"/> frames and returns what happened.</summary>
    public RunSummary Run()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        float totalMs = 0f;
        float worstMs = 0f;
        int totalDrawCalls = 0;
        QualityTier lastTier = Governor.Tier;

        for (int i = 0; i < Options.Frames; i++)
        {
            Loop.Tick(Options.SimulatedDeltaSeconds);

            Camera? camera = Scene.MainCamera;
            Vector3 cameraPosition = camera?.Transform.WorldPosition ?? Vector3.Zero;

            int drawCalls = 0;
            if (camera is not null)
            {
                camera.Aspect = Options.Height > 0 ? Options.Width / (float)Options.Height : 16f / 9f;

                drawCalls = _pipeline.BuildFrame(
                    Scene,
                    camera.WorldToCameraMatrix,
                    camera.ProjectionMatrix,
                    cameraPosition,
                    Governor.Current,
                    Time.FrameCount,
                    new RenderTargetInfo(Options.Width, Options.Height, false),
                    _frame,
                    _commandPool);
            }

            Backend.Submit(_frame, Governor.Current);
            FrameStats stats = Backend.Present();
            RenderPipeline.Release(_frame, _commandPool);

            // Stage 4: the loop closes here.
            GovernorAction action = Governor.Update(stats.FrameMs);
            if (action is not GovernorAction.None and not GovernorAction.FloorReached and not GovernorAction.CeilingReached)
            {
                Quality.Publish(Governor.Current);
                if (Options.Verbose)
                {
                    Log.Info($"frame {Time.FrameCount}: {action} — {Governor.DescribeLastAction()} ({Governor.Current})");
                }
            }

            if (Governor.Tier != lastTier)
            {
                lastTier = Governor.Tier;
                _tierJourney.Add(lastTier.ToString());
            }

            totalMs += stats.FrameMs;
            if (stats.FrameMs > worstMs) worstMs = stats.FrameMs;
            totalDrawCalls += drawCalls;
        }

        stopwatch.Stop();
        int frames = Math.Max(1, Options.Frames);

        return new RunSummary(
            Options.Frames,
            (float)stopwatch.Elapsed.TotalSeconds,
            totalMs / frames,
            worstMs,
            totalMs > 0f ? 1000f / (totalMs / frames) : 0f,
            StartupTier,
            Governor.Tier,
            Governor.Current.RenderScale,
            Governor.AdjustmentsMade,
            totalDrawCalls,
            string.Join(" -> ", _tierJourney));
    }

    /// <summary>The decision chain, formatted for <c>spark doctor</c>.</summary>
    public string DescribeDecisions()
    {
        QualitySettings settings = Governor.Current;
        return string.Join(Environment.NewLine, new[]
        {
            $"  Machine    : {Hardware.Describe()}",
            $"  Scores     : {Score.Describe()}",
            $"  Composite  : {Score.Composite.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} -> tier {Scaler.Classify(Hardware)}",
            $"  Applied    : {settings}",
            $"  Governor   : {(FixedMode ? "observing only (Fixed mode)" : $"active, budget {Governor.TargetFrameMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} ms/frame")}",
            $"  Backend    : {Backend.Name}"
        });
    }
}
