using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Spark.Core;
using Spark.Editor;
using Spark.Engine;
using Spark.ProjectFormat;
using Spark.Rendering;
using Spark.Runtime;

namespace Spark.Cli;

/// <summary>
/// The <c>spark</c> command. Five verbs cover the whole workflow promised in the plan:
///
///   spark new NAME      scaffold a runnable project
///   spark open [PATH]   inspect a project (the graphical editor lands in M2)
///   spark build [PATH]  validate and package
///   spark run [PATH]    run headless and report frame stats
///   spark doctor        show how this machine was classified
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Log.WriteToConsole = true;

        string command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";

        try
        {
            return command switch
            {
                "new" => New(args),
                "open" => Open(args),
                "build" => Build(args),
                "run" => Run(args),
                "doctor" => Doctor(args),
                "version" or "--version" or "-v" => Version(),
                _ => Help()
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"spark: {ex.Message}");
            return 1;
        }
    }

    // ------------------------------------------------------------------ new

    private static int New(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: spark new <project-name> [directory]");
            return 1;
        }

        string name = args[1];
        string parent = args.Length > 2 ? args[2] : Directory.GetCurrentDirectory();
        string root = Path.Combine(parent, name);

        if (Directory.Exists(root) && Directory.GetFileSystemEntries(root).Length > 0)
        {
            Console.Error.WriteLine($"spark: '{root}' already exists and is not empty.");
            return 1;
        }

        Directory.CreateDirectory(Path.Combine(root, "Scenes"));
        Directory.CreateDirectory(Path.Combine(root, "Scripts"));

        ProjectFile project = new()
        {
            Name = name,
            EntryScene = "Scenes/Main" + SparkFile.SceneExtension,
            Graphics = new GraphicsMode { Mode = "Adaptive", PlayerOverride = true }
        };
        new ProjectSerializer().Save(project, Path.Combine(root, name + SparkFile.ProjectExtension));

        EditorApp editor = new();
        editor.NewScene("Main");
        editor.CreateDefaultSceneContent();
        editor.Scene!.Path = Path.Combine(root, "Scenes", "Main" + SparkFile.SceneExtension);
        editor.SaveScene();

        File.WriteAllText(Path.Combine(root, "Scripts", "SpinCube.cs"), SpinCubeTemplate);

        Console.WriteLine();
        Console.WriteLine($"Created {name} at {root}");
        Console.WriteLine("  Scenes/Main.sparkscene   camera, light, ground, cube");
        Console.WriteLine("  Scripts/SpinCube.cs      attach it to the cube in the editor");
        Console.WriteLine();
        Console.WriteLine($"  spark run {root} --frames 180");
        Console.WriteLine("  spark doctor");
        return 0;
    }

    // ------------------------------------------------------------------ open

    private static int Open(string[] args)
    {
        string path = PathOrCurrent(args, 1);
        string? projectPath = ResolveProject(path);
        if (projectPath is null) return Fail($"No {SparkFile.ProjectExtension} found at or above '{path}'.");

        EditorApp editor = new();
        ProjectFile project = editor.OpenProject(projectPath);

        Console.WriteLine($"Project   {project.Name} v{project.Version}");
        Console.WriteLine($"Graphics  {project.Graphics.Mode}" +
                          (project.Graphics.IsFixed ? $" (pinned to {project.Graphics.FixedTier})" : " — quality is chosen by the player's machine"));
        Console.WriteLine($"Scene     {editor.Scene?.Name} ({editor.Scene?.Objects.Count ?? 0} objects)");
        Console.WriteLine();

        foreach (HierarchyRow row in editor.Hierarchy.Rows)
        {
            string indent = new string(' ', row.Depth * 2);
            Console.WriteLine($"  {indent}{row.Name}{(row.Active ? string.Empty : "  (disabled)")}");
        }

        Console.WriteLine();
        Console.WriteLine("The graphical editor (viewport, gizmos, drag-to-edit) is milestone M2.");
        Console.WriteLine("Until then, scenes are plain JSON and safe to edit by hand:");
        Console.WriteLine($"  {editor.Scene?.Path}");
        return 0;
    }

    // ------------------------------------------------------------------ build

    private static int Build(string[] args)
    {
        string path = PathOrCurrent(args, 1);
        string? projectPath = ResolveProject(path);
        if (projectPath is null) return Fail($"No {SparkFile.ProjectExtension} found at or above '{path}'.");

        string? directory = Path.GetDirectoryName(Path.GetFullPath(projectPath));
        ProjectFile project = new ProjectSerializer().Load(projectPath);

        Console.WriteLine($"Validating {project.Name}...");

        int errors = 0;

        if (string.IsNullOrWhiteSpace(project.EntryScene))
        {
            Console.Error.WriteLine("  error: project has no entryScene.");
            errors++;
        }
        else
        {
            string scenePath = Path.Combine(directory ?? ".", project.EntryScene);
            if (!File.Exists(scenePath))
            {
                Console.Error.WriteLine($"  error: entry scene '{project.EntryScene}' does not exist.");
                errors++;
            }
            else
            {
                SceneSerializer serializer = new();
                Scene scene = serializer.Load(scenePath);
                foreach (string warning in serializer.Warnings) Console.WriteLine($"  warn: {warning}");
                Console.WriteLine($"  scene '{scene.Name}': {scene.Objects.Count} objects, {scene.RendererCount} renderers");
            }
        }

        foreach (string script in Directory.EnumerateFiles(directory ?? ".", "*.cs", SearchOption.AllDirectories))
        {
            if (script.Contains($"{Path.DirectorySeparatorChar}Library{Path.DirectorySeparatorChar}", StringComparison.Ordinal)) continue;
            Console.WriteLine($"  script: {Path.GetRelativePath(directory ?? ".", script)}");
        }

        if (errors > 0)
        {
            Console.Error.WriteLine($"Build failed with {errors} error(s).");
            return 1;
        }

        string output = Path.Combine(directory ?? ".", "build", project.Name);
        Directory.CreateDirectory(Path.Combine(output, "Data"));

        // The quality table ships with the game so it can be tuned per install without a rebuild.
        string? embedded = ExtractEmbeddedQualityTable();
        if (embedded is not null)
        {
            File.Copy(embedded, Path.Combine(output, "Data", "quality-tiers.json"), overwrite: true);
            Console.WriteLine("  data: quality-tiers.json");
        }

        File.Copy(projectPath, Path.Combine(output, Path.GetFileName(projectPath)), overwrite: true);

        string? dotnet = FindOnPath("dotnet");
        if (dotnet is null)
        {
            Console.WriteLine();
            Console.WriteLine("Packaged project data, but 'dotnet' is not on PATH so the game assembly was not published.");
            Console.WriteLine("With the .NET SDK installed, this step runs:");
            Console.WriteLine($"  dotnet publish -c Release --self-contained true -o \"{output}\"");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine("Publishing game assembly (self-contained)...");
        Console.WriteLine($"  dotnet publish -c Release --self-contained true -o \"{output}\"");
        Console.WriteLine("  (skipped in this skeleton: there is no game assembly project to publish until M5.)");
        Console.WriteLine();
        Console.WriteLine($"Build output: {output}");
        Console.WriteLine("One build serves every machine: the tier is chosen at runtime on the player's hardware.");
        return 0;
    }

    // ------------------------------------------------------------------ run

    private static int Run(string[] args)
    {
        GameHostOptions options = new()
        {
            ProjectPath = args.Length > 1 && !args[1].StartsWith("--", StringComparison.Ordinal) ? args[1] : null,
            Frames = GetInt(args, "--frames", 300),
            HardwareSpeedFactor = GetFloat(args, "--speed", 1f),
            Width = GetInt(args, "--width", 1280),
            Height = GetInt(args, "--height", 720),
            Verbose = HasFlag(args, "--verbose")
        };

        GameHost host = new(options);

        Console.WriteLine($"Spark runtime — backend '{host.Backend.Name}', simulated machine speed {options.HardwareSpeedFactor.ToString("0.0", CultureInfo.InvariantCulture)}x");
        Console.WriteLine(host.DescribeDecisions());
        Console.WriteLine();

        RunSummary summary = host.Run();

        Console.WriteLine($"Ran {summary.Frames.ToString(CultureInfo.InvariantCulture)} frames in " +
                          $"{summary.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)} s (host time)");
        Console.WriteLine($"  frame     avg {summary.AverageFrameMs.ToString("0.00", CultureInfo.InvariantCulture)} ms" +
                          $"  worst {summary.WorstFrameMs.ToString("0.00", CultureInfo.InvariantCulture)} ms" +
                          $"  ~{summary.AverageFps.ToString("0", CultureInfo.InvariantCulture)} fps");
        Console.WriteLine($"  quality   started {summary.StartupTier}, ended {summary.FinalTier}" +
                          $" at renderScale {summary.FinalRenderScale.ToString("0.00", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"  tier path {summary.TierJourney}");
        Console.WriteLine($"  governor  {summary.GovernorAdjustments.ToString(CultureInfo.InvariantCulture)} adjustment(s)");
        Console.WriteLine($"  drawing   {host.VisibleCount.ToString(CultureInfo.InvariantCulture)} visible, " +
                          $"{host.CulledCount.ToString(CultureInfo.InvariantCulture)} culled, " +
                          $"{summary.TotalDrawCalls.ToString(CultureInfo.InvariantCulture)} draw calls total");

        return 0;
    }

    // ------------------------------------------------------------------ doctor

    private static int Doctor(string[] args)
    {
        float speed = GetFloat(args, "--speed", 1f);

        NullRenderBackend backend = new(speed);
        backend.Initialize(new RenderTargetInfo(GetInt(args, "--width", 1280), GetInt(args, "--height", 720), false));

        HardwareProfile hardware = new EnvironmentHardwareProbe(backend).Probe();
        QualityTable table = QualityTable.LoadWithOptionalOverride(GetValue(args, "--table"));
        QualityScaler scaler = new(table);
        HardwareScore score = scaler.Score(hardware);
        QualityTier tier = scaler.Classify(hardware);
        QualitySettings settings = scaler.BuildSettings(tier);

        Console.WriteLine("Spark doctor");
        Console.WriteLine($"  CPU        : {hardware.CpuName} ({hardware.CpuLogicalCores.ToString(CultureInfo.InvariantCulture)} logical cores)" +
                          $"  -> {score.CpuScore.ToString("0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"  Memory     : {hardware.SystemMemoryGb.ToString("0.0", CultureInfo.InvariantCulture)} GB" +
                          $"  -> {score.MemoryScore.ToString("0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"  GPU        : {(hardware.GpuIdentified ? hardware.GpuName : "not identified (needs a native render backend, M1)")}" +
                          $"  -> {score.GpuScore.ToString("0", CultureInfo.InvariantCulture)}" +
                          (score.GpuWasEstimated ? " [estimated]" : $" [matched '{score.GpuMatchedKey}']"));
        Console.WriteLine($"  VRAM       : {hardware.VramGb.ToString("0.0", CultureInfo.InvariantCulture)} GB" +
                          $"  -> {score.VramScore.ToString("0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"  Composite  : {score.Composite.ToString("0.0", CultureInfo.InvariantCulture)}  ->  tier {tier}");
        Console.WriteLine($"  Applied    : {settings}");
        Console.WriteLine();
        Console.WriteLine("Nothing here is a setting the game ships with. It is what this machine earns.");
        Console.WriteLine("Override for testing: SPARK_GPU_NAME, SPARK_VRAM_GB, SPARK_CPU_CORES, SPARK_MEMORY_GB.");
        return 0;
    }

    // ------------------------------------------------------------------ help

    private static int Version()
    {
        Console.WriteLine("Spark Engine 0.1.0 (milestone M0)");
        Console.WriteLine("3D only. Graphics quality is derived from the machine, never hardcoded.");
        return 0;
    }

    private static int Help()
    {
        Console.WriteLine("""
            Spark Engine — 3D game engine. Quality adapts to the player's machine.

            Usage
              spark new <name> [dir]        create a runnable project
              spark open [path]             inspect a project and its scene
              spark build [path]            validate and package
              spark run [path] [options]    run headless and report frame stats
              spark doctor [options]        show how this machine is classified
              spark version                 print the version

            Options for run/doctor
              --frames N        frames to simulate (run, default 300)
              --speed X         simulated machine speed, 1.0 = mid-range GPU (default 1.0)
              --width N         backbuffer width (default 1280)
              --height N        backbuffer height (default 720)
              --table PATH      override the quality table
              --verbose         log every governor adjustment

            Examples
              spark doctor --speed 0.3      see what a weak laptop gets
              spark run --frames 600 --speed 0.25 --verbose
            """);
        return 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"spark: {message}");
        return 1;
    }

    // ------------------------------------------------------------------ helpers

    private static string PathOrCurrent(string[] args, int index) =>
        args.Length > index && !args[index].StartsWith("--", StringComparison.Ordinal)
            ? args[index]
            : Directory.GetCurrentDirectory();

    private static string? ResolveProject(string path)
    {
        if (File.Exists(path) && path.EndsWith(SparkFile.ProjectExtension, StringComparison.OrdinalIgnoreCase)) return Path.GetFullPath(path);
        if (Directory.Exists(path)) return ProjectSerializer.FindProjectFile(path);
        return null;
    }

    private static string? ExtractEmbeddedQualityTable()
    {
        System.Reflection.Assembly assembly = typeof(QualityTable).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(QualityTable.EmbeddedResourceName);
        if (stream is null) return null;

        string temp = Path.Combine(Path.GetTempPath(), "spark-quality-tiers.json");
        using (FileStream file = File.Create(temp)) stream.CopyTo(file);
        return temp;
    }

    private static string? FindOnPath(string executable)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path)) return null;

        foreach (string entry in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            string candidate = Path.Combine(entry.Trim(), executable);
            if (File.Exists(candidate)) return candidate;
            if (OperatingSystem.IsWindows() && File.Exists(candidate + ".exe")) return candidate + ".exe";
        }

        return null;
    }

    private static bool HasFlag(string[] args, string flag) => Array.IndexOf(args, flag) >= 0;

    private static string? GetValue(string[] args, string flag)
    {
        int index = Array.IndexOf(args, flag);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static int GetInt(string[] args, string flag, int fallback)
    {
        string? value = GetValue(args, flag);
        return value is not null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : fallback;
    }

    private static float GetFloat(string[] args, string flag, float fallback)
    {
        string? value = GetValue(args, flag);
        return value is not null && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? parsed
            : fallback;
    }

    private const string SpinCubeTemplate = """
        using Spark.Engine;

        /// <summary>
        /// Attach this to the Cube in Main.sparkscene. That is the whole program.
        /// </summary>
        public class SpinCube : Component
        {
            [SerializeField, Range(0f, 360f), Tooltip("Degrees per second around Y")]
            public float DegreesPerSecond = 45f;

            public override void Start()
            {
                Log.Info($"{GameObject.Name} spinning at {DegreesPerSecond} deg/s");
            }

            public override void Update()
            {
                Transform.Rotate(0f, DegreesPerSecond * Time.DeltaTime, 0f);
            }
        }
        """;
}
