using System;
using System.Collections.Generic;
using System.IO;
using Spark.Core;
using Spark.Editor;
using Spark.Engine;
using Spark.ProjectFormat;
using Spark.Rendering;
using Spark.Runtime;

namespace Spark.Tests;

/// <summary>
/// Spark's test suite. A hand-rolled runner with no NuGet dependencies, so it runs from a clean clone
/// with nothing but the .NET SDK.
///
///   dotnet run --project tests/Spark.Tests
///
/// Exit code 0 means every test passed.
/// </summary>
public static class Program
{
    private static int _passed;
    private static readonly List<string> _failures = new();

    public static int Main()
    {
        Log.WriteToConsole = false;

        Console.WriteLine("Spark engine tests");
        Console.WriteLine("------------------");

        // Core math
        Test("math: euler angles survive a quaternion round trip", MathEulerRoundTrip);
        Test("math: look rotation points forward where it is told", MathLookRotation);
        Test("math: TRS matrix transforms a point correctly", MathTrsTransform);
        Test("math: cross and dot products", MathVectorAlgebra);

        // Adaptive graphics — the subsystem the whole engine exists for
        Test("quality: embedded table loads and validates", QualityTableLoads);
        Test("quality: table rejects tiers that go backwards", QualityTableRejectsRegression);
        Test("quality: a flagship is classified Ultra", ScalerFlagshipIsUltra);
        Test("quality: a weak machine is classified Minimal", ScalerWeakIsMinimal);
        Test("quality: an old iGPU lands on Low", ScalerOldIgpuIsLow);
        Test("quality: an unknown GPU is scored conservatively", ScalerUnknownGpuIsCapped);
        Test("quality: a software rasterizer cannot score high", ScalerSoftwareRasterizer);
        Test("quality: gpu database prefers the longest match", GpuDatabaseLongestMatch);

        Test("governor: sustained overshoot pulls the ladder down", GovernorScalesDown);
        Test("governor: sustained headroom climbs out of a low tier", GovernorRaisesTier);
        Test("governor: Fixed mode observes but never changes", GovernorFixedMode);
        Test("governor: never drops below the hard floor", GovernorHardFloor);
        Test("governor: a stable machine is left alone", GovernorHysteresis);

        Test("backend: lowering render scale makes a frame cheaper", BackendRenderScaleCost);
        Test("backend: more draw calls cost more", BackendDrawCallCost);

        // Engine
        Test("engine: lifecycle runs Awake, OnEnable, Start, Update, LateUpdate", EngineLifecycleOrder);
        Test("engine: fixed timestep runs the right number of steps", EngineFixedSteps);
        Test("engine: a disabled component is skipped", EngineDisabledComponent);
        Test("engine: an inactive object stops updating", EngineInactiveObject);
        Test("engine: a throwing component is disabled, not fatal", EngineThrowingComponent);
        Test("engine: culling respects the tier's draw distance", EngineCulling);
        Test("engine: parenting rejects a cycle", EngineParentCycle);

        // Persistence
        Test("scene: save then load round-trips objects and values", SerializerRoundTrip);
        Test("scene: an unknown component is a warning, not a crash", SerializerUnknownComponent);
        Test("project: project file round-trips", ProjectRoundTrip);

        // Editor
        Test("editor: undo and redo restore the scene", EditorUndoRedo);
        Test("editor: play-mode edits are reverted on exit", EditorPlayModeReverts);
        Test("editor: inspector exposes serialised fields with ranges", EditorInspectorFields);

        // End to end
        Test("host: a struggling machine is scaled down at runtime", HostSlowMachineScalesDown);
        Test("host: a comfortable machine keeps Ultra", HostFastMachineKeepsUltra);

        Console.WriteLine();
        Console.WriteLine($"{_passed} passed, {_failures.Count} failed");

        foreach (string failure in _failures) Console.WriteLine($"  FAIL {failure}");

        return _failures.Count == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ core math

    private static void MathEulerRoundTrip()
    {
        Vector3 original = new(30f, 45f, 60f);
        Vector3 back = Quaternion.Euler(original).ToEulerAngles();

        AssertNear(original.X, back.X, 0.001f, "x");
        AssertNear(original.Y, back.Y, 0.001f, "y");
        AssertNear(original.Z, back.Z, 0.001f, "z");
    }

    private static void MathLookRotation()
    {
        Quaternion rotation = Quaternion.LookRotation(new Vector3(1f, 0f, 0f), Vector3.Up);
        Vector3 forward = rotation.Rotate(Vector3.Forward);

        AssertNear(1f, forward.X, 0.001f, "forward.x");
        AssertNear(0f, forward.Y, 0.001f, "forward.y");
        AssertNear(0f, forward.Z, 0.001f, "forward.z");
    }

    private static void MathTrsTransform()
    {
        Matrix4x4 trs = Matrix4x4.CreateTRS(new Vector3(1f, 2f, 3f), Quaternion.Identity, new Vector3(2f, 2f, 2f));
        Vector3 result = trs.TransformPoint(new Vector3(1f, 0f, 0f));

        AssertNear(3f, result.X, 0.0001f, "x");
        AssertNear(2f, result.Y, 0.0001f, "y");
        AssertNear(3f, result.Z, 0.0001f, "z");
    }

    private static void MathVectorAlgebra()
    {
        Vector3 a = new(1f, 0f, 0f);
        Vector3 b = new(0f, 0f, 1f);

        AssertNear(0f, Vector3.Dot(a, b), 0.0001f, "dot of perpendiculars");
        Vector3 cross = Vector3.Cross(a, b);
        AssertNear(0f, cross.X, 0.0001f, "cross.x");
        AssertNear(-1f, cross.Y, 0.0001f, "cross.y");
        AssertNear(1f, new Vector3(3f, 4f, 0f).Magnitude, 0.0001f, "magnitude");
    }

    // ------------------------------------------------------------------ quality classification

    private static void QualityTableLoads()
    {
        QualityTable table = QualityTable.LoadEmbedded();

        Assert(table.Tiers.Count == 5, $"expected 5 tiers, got {table.Tiers.Count}");
        Assert(table.Tiers[0].Name == QualityTier.Minimal, "first tier must be Minimal");
        Assert(table.Tiers[4].Name == QualityTier.Ultra, "last tier must be Ultra");
        Assert(table.GpuDatabase.Count > 20, $"gpu database looks too small: {table.GpuDatabase.Count}");
        Assert(table.Classification.Thresholds[^1].MinScore == 0f, "lowest threshold must be 0");
    }

    private static void QualityTableRejectsRegression()
    {
        QualityTable table = QualityTable.LoadEmbedded();

        // Make a stronger tier render at lower resolution than a weaker one and demand a refusal.
        table.Tiers[4].RenderScale = 0.9f;  // legal value, but below High's 1.0

        bool threw = false;
        try { table.Validate("synthetic"); }
        catch (InvalidDataException) { threw = true; }

        Assert(threw, "a tier that regresses on renderScale must fail validation");
    }

    private static void ScalerFlagshipIsUltra()
    {
        QualityScaler scaler = new(QualityTable.LoadEmbedded());
        HardwareScore score = scaler.Score(Flagship());

        Assert(score.GpuScore >= 99f, $"flagship gpu score was {score.GpuScore}");
        Assert(!score.GpuWasEstimated, "an RTX 4090 should be in the database, not estimated");
        Assert(scaler.Classify(Flagship()) == QualityTier.Ultra, $"flagship classified as {scaler.Classify(Flagship())}");
    }

    private static void ScalerWeakIsMinimal()
    {
        QualityScaler scaler = new(QualityTable.LoadEmbedded());
        HardwareProfile weak = new() { CpuLogicalCores = 2, SystemMemoryGb = 2f, GpuName = string.Empty, VramGb = 0f };

        Assert(scaler.Score(weak).Composite < 25f, $"composite {scaler.Score(weak).Composite} should be below the Low threshold");
        Assert(scaler.Classify(weak) == QualityTier.Minimal, $"weak machine classified as {scaler.Classify(weak)}");
    }

    private static void ScalerOldIgpuIsLow()
    {
        QualityScaler scaler = new(QualityTable.LoadEmbedded());
        HardwareProfile old = new()
        {
            CpuLogicalCores = 4,
            SystemMemoryGb = 8f,
            GpuName = "Intel(R) UHD Graphics 630",
            VramGb = 2f
        };

        QualityTier tier = scaler.Classify(old);
        Assert(tier == QualityTier.Low, $"an Intel UHD 630 rig classified as {tier}, expected Low");
    }

    private static void ScalerUnknownGpuIsCapped()
    {
        QualityScaler scaler = new(QualityTable.LoadEmbedded());
        HardwareProfile mystery = new()
        {
            CpuLogicalCores = 16,
            SystemMemoryGb = 32f,
            GpuName = "Some Unreleased GPU 9000",
            VramGb = 0f
        };

        HardwareScore score = scaler.Score(mystery);

        Assert(score.GpuWasEstimated, "an unknown card must be marked estimated");
        Assert(score.GpuScore <= QualityScaler.UnknownGpuScoreCap + 0.001f,
            $"unknown gpu score {score.GpuScore} exceeded the cap {QualityScaler.UnknownGpuScoreCap}");
        Assert(scaler.Classify(mystery) < QualityTier.Ultra, "an unknown GPU must never start on Ultra");
    }

    private static void ScalerSoftwareRasterizer()
    {
        QualityScaler scaler = new(QualityTable.LoadEmbedded());
        HardwareProfile software = new()
        {
            CpuLogicalCores = 2,
            SystemMemoryGb = 2f,
            GpuName = "NVIDIA GeForce RTX 4090",
            VramGb = 0f,
            IsSoftwareRasterizer = true
        };

        HardwareScore score = scaler.Score(software);
        Assert(score.GpuScore <= 8f, $"software rasterizer scored {score.GpuScore}; it cannot afford anything");
        Assert(scaler.Classify(software) == QualityTier.Minimal, "software rendering must land on Minimal");
    }

    private static void GpuDatabaseLongestMatch()
    {
        QualityTable table = QualityTable.LoadEmbedded();

        Assert(table.Gpus.TryGetScore("NVIDIA GeForce RTX 4090 24GB", out int best), "should match RTX 4090");
        Assert(best == 100, $"RTX 4090 scored {best}");
        Assert(table.Gpus.MatchedKey("NVIDIA GeForce RTX 4090") == "RTX 4090", "longest key should win");

        Assert(!table.Gpus.TryGetScore("Completely Unknown Card", out _), "unknown card must not match");
    }

    // ------------------------------------------------------------------ governor

    private static void GovernorScalesDown()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);
        FrameGovernor governor = new(table, scaler.BuildSettings(QualityTier.High));

        float before = governor.Current.RenderScale;

        // 40 ms frames against a 60 fps budget: the governor must react within a few frames.
        GovernorAction third = GovernorAction.None;
        for (int i = 0; i < 3; i++) third = governor.Update(40f);

        Assert(third == GovernorAction.ScaledDown, $"third overshoot frame returned {third}");
        Assert(governor.Current.RenderScale < before, "render scale should have dropped");

        for (int i = 0; i < 300; i++) governor.Update(40f);

        Assert(governor.Current.RenderScale <= table.Governor.RenderScaleFloor + 0.001f,
            $"after sustained load render scale was {governor.Current.RenderScale}");
        Assert(governor.Tier < QualityTier.High, $"after sustained load tier was {governor.Tier}");
        Assert(governor.AdjustmentsMade > 20, $"expected many adjustments, got {governor.AdjustmentsMade}");
    }

    private static void GovernorRaisesTier()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);
        FrameGovernor governor = new(table, scaler.BuildSettings(QualityTier.Low));

        GovernorAction last = GovernorAction.None;
        for (int i = 0; i < table.Governor.HeadroomSamplesRequired; i++) last = governor.Update(5f);

        Assert(last == GovernorAction.TierRaised, $"expected a tier raise, got {last}");
        Assert(governor.Tier == QualityTier.Medium, $"tier after raise was {governor.Tier}");
    }

    private static void GovernorFixedMode()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);
        FrameGovernor governor = new(table, scaler.BuildSettings(QualityTier.Ultra), enabled: false);

        float scale = governor.Current.RenderScale;
        for (int i = 0; i < 200; i++) Assert(governor.Update(200f) == GovernorAction.None, "Fixed mode must not act");

        Assert(governor.Current.RenderScale == scale, "Fixed mode changed the render scale");
        Assert(governor.Tier == QualityTier.Ultra, "Fixed mode changed the tier");
    }

    private static void GovernorHardFloor()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);
        FrameGovernor governor = new(table, scaler.BuildSettings(QualityTier.Minimal));

        for (int i = 0; i < 3000; i++) governor.Update(5000f);

        Assert(governor.Current.RenderScale >= table.Governor.RenderScaleHardFloor - 0.001f,
            $"render scale {governor.Current.RenderScale} went below the hard floor");
        Assert(governor.Tier == QualityTier.Minimal, "there is no tier below Minimal");
    }

    private static void GovernorHysteresis()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);
        QualitySettings settings = scaler.BuildSettings(QualityTier.High);
        FrameGovernor governor = new(table, settings);

        // Exactly on budget, inside the hysteresis band: nothing may change.
        float budget = 1000f / settings.TargetFrameRate;
        for (int i = 0; i < 600; i++) governor.Update(budget);

        Assert(governor.AdjustmentsMade == 0, $"a machine on budget was adjusted {governor.AdjustmentsMade} times");
        Assert(governor.Current.RenderScale == settings.RenderScale, "render scale drifted while on budget");
    }

    // ------------------------------------------------------------------ backend

    private static void BackendRenderScaleCost()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);

        float full = MeasureFrameMs(scaler.BuildSettings(QualityTier.High), 1.0f, 10);
        float half = MeasureFrameMs(scaler.BuildSettings(QualityTier.High), 0.5f, 10);

        Assert(half < full, $"render scale 0.5 cost {half} ms, more than full resolution at {full} ms");
    }

    private static void BackendDrawCallCost()
    {
        QualitySettings settings = new QualityScaler(QualityTable.LoadEmbedded()).BuildSettings(QualityTier.Medium);

        float few = MeasureFrameMs(settings, 1f, 1);
        float many = MeasureFrameMs(settings, 1f, 500);

        Assert(many > few, $"500 draws cost {many} ms, less than 1 draw at {few} ms");
    }

    private static float MeasureFrameMs(QualitySettings settings, float renderScale, int drawCalls)
    {
        settings.RenderScale = renderScale;

        NullRenderBackend backend = new(1f);
        backend.Initialize(new RenderTargetInfo(1280, 720, false));

        RenderFrame frame = new();
        for (int i = 0; i < drawCalls; i++) frame.Commands.Add(new DrawCommand());

        backend.Submit(frame, settings);
        return backend.Present().FrameMs;
    }

    // ------------------------------------------------------------------ engine

    private static void EngineLifecycleOrder()
    {
        Scene scene = new("Test");
        GameObject go = scene.CreateGameObject("Subject");
        Recorder recorder = go.AddComponent<Recorder>();
        EngineLoop loop = new(scene) { FixedDeltaTime = 0.02f };

        loop.Tick(1f / 60f);

        Assert(recorder.Calls.Count == 5, $"expected 5 calls on the first frame, got {recorder.Calls.Count}: {string.Join(",", recorder.Calls)}");
        Assert(recorder.Calls[0] == "Awake", "Awake must come first");
        Assert(recorder.Calls[1] == "OnEnable", "OnEnable must follow Awake");
        Assert(recorder.Calls[2] == "Start", "Start must follow OnEnable");
        Assert(recorder.Calls[3] == "Update", "Update must follow Start");
        Assert(recorder.Calls[4] == "LateUpdate", "LateUpdate must be last");

        // A second frame must not repeat Awake/OnEnable/Start.
        recorder.Calls.Clear();
        loop.Tick(1f / 60f);
        Assert(!recorder.Calls.Contains("Awake"), "Awake ran twice");
        Assert(!recorder.Calls.Contains("Start"), "Start ran twice");
    }

    private static void EngineFixedSteps()
    {
        Scene scene = new("Test");
        GameObject go = scene.CreateGameObject("Subject");
        Recorder recorder = go.AddComponent<Recorder>();
        // 0.25 s is exactly representable, so these counts cannot be decided by float rounding.
        EngineLoop loop = new(scene) { FixedDeltaTime = 0.25f, MaxCatchUpSteps = 5, MaxDeltaSeconds = 100f };

        loop.Tick(1.0f);

        Assert(Time.FixedStepsThisFrame == 4, $"1.0 s at 0.25 s per step should be 4 steps, got {Time.FixedStepsThisFrame}");
        Assert(recorder.Calls.Count >= 4, "FixedUpdate should have run at least 4 times");

        // A huge stall must not produce hundreds of steps.
        loop.Tick(10f);
        Assert(Time.FixedStepsThisFrame == 5, $"catch-up was not capped: {Time.FixedStepsThisFrame} steps");
        Assert(loop.DroppedBacklogs == 1, $"expected the backlog to be dropped once, got {loop.DroppedBacklogs}");
    }

    private static void EngineDisabledComponent()
    {
        Scene scene = new("Test");
        GameObject go = scene.CreateGameObject("Subject");
        Recorder recorder = go.AddComponent<Recorder>();
        recorder.Enabled = false;
        EngineLoop loop = new(scene);

        loop.Tick(1f / 60f);

        // Awake still runs for a disabled component, exactly as in Unity. The per-frame phases must not.
        Assert(recorder.Calls.Contains("Awake"), "Awake should run even when the component is disabled");
        Assert(!recorder.Calls.Contains("Update"), "a disabled component must not Update");
        Assert(!recorder.Calls.Contains("LateUpdate"), "a disabled component must not LateUpdate");
        Assert(!recorder.Calls.Contains("FixedUpdate"), "a disabled component must not FixedUpdate");
    }

    private static void EngineInactiveObject()
    {
        Scene scene = new("Test");
        GameObject parent = scene.CreateGameObject("Parent");
        GameObject child = scene.CreateGameObject("Child");
        child.Transform.SetParent(parent.Transform);

        Recorder recorder = child.AddComponent<Recorder>();
        EngineLoop loop = new(scene);

        loop.Tick(1f / 60f);
        int firstRun = recorder.Calls.Count;
        Assert(firstRun > 0, "an active child should update");

        parent.Active = false;
        Assert(!child.ActiveInHierarchy, "a child of an inactive parent must be inactive in hierarchy");

        loop.Tick(1f / 60f);   // OnDisable fires on the frame the parent goes inactive
        Assert(recorder.Calls.Contains("OnDisable"), "deactivating the parent should raise OnDisable");

        recorder.Calls.Clear();
        loop.Tick(1f / 60f);
        Assert(recorder.Calls.Count == 0, $"a child of an inactive parent still ran: {string.Join(",", recorder.Calls)}");
    }

    private static void EngineThrowingComponent()
    {
        Scene scene = new("Test");
        GameObject go = scene.CreateGameObject("Subject");
        Bomb bomb = go.AddComponent<Bomb>();
        EngineLoop loop = new(scene);

        loop.Tick(1f / 60f);
        Assert(!bomb.Enabled, "a throwing component must be disabled");
        Assert(Log.ErrorCount > 0, "a throwing component must be reported");

        loop.Tick(1f / 60f);
        Assert(bomb.UpdateCount == 1, $"a disabled component kept running: {bomb.UpdateCount} updates");
    }

    private static void EngineCulling()
    {
        QualityTable table = QualityTable.LoadEmbedded();
        QualityScaler scaler = new(table);

        Scene scene = BuildCrowdedScene(50);
        List<VisibleRenderer> output = new();

        int examinedNear = scene.CollectVisible(new Vector3(0f, 0.5f, 0f), 20f, output);
        int visibleNear = output.Count;
        output.Clear();

        int examinedFar = scene.CollectVisible(new Vector3(0f, 0.5f, 0f),
            scaler.BuildSettings(QualityTier.Ultra).DrawDistance, output);
        int visibleFar = output.Count;

        Assert(examinedNear == 50, $"should have examined 50 renderers, examined {examinedNear}");
        Assert(visibleNear < 50, "a 20 unit draw distance should cull something");
        Assert(visibleFar == 50, $"Ultra draw distance should see everything, saw {visibleFar} of {examinedFar}");
    }

    private static void EngineParentCycle()
    {
        Scene scene = new("Test");
        GameObject a = scene.CreateGameObject("A");
        GameObject b = scene.CreateGameObject("B");
        b.Transform.SetParent(a.Transform);

        bool threw = false;
        try { a.Transform.SetParent(b.Transform); }
        catch (InvalidOperationException) { threw = true; }

        Assert(threw, "parenting an ancestor under its descendant must be rejected");
    }

    // ------------------------------------------------------------------ persistence

    private static void SerializerRoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"spark-test-{Guid.NewGuid():N}.sparkscene");

        try
        {
            Scene original = new("RoundTrip");
            GameObject camera = original.CreateGameObject("Main Camera");
            camera.Tag = "MainCamera";
            camera.Transform.Position = new Vector3(0f, 1.5f, -5f);
            Camera cameraComponent = camera.AddComponent<Camera>();
            cameraComponent.FieldOfView = 75f;

            GameObject cube = original.CreateGameObject("Cube");
            cube.Transform.Position = new Vector3(1f, 2f, 3f);
            cube.Transform.RotationEuler = new Vector3(0f, 90f, 0f);
            cube.AddComponent<MeshRenderer>().Mesh = Mesh.CreateCube();

            SceneSerializer serializer = new();
            serializer.Save(original, path);
            Scene loaded = serializer.Load(path);

            Assert(loaded.Objects.Count == 2, $"expected 2 objects, got {loaded.Objects.Count}");
            Assert(loaded.FindByName("Cube") is not null, "cube did not survive the round trip");

            GameObject? loadedCube = loaded.FindByName("Cube");
            Assert(loadedCube is not null, "cube missing");
            AssertNear(1f, loadedCube!.Transform.Position.X, 0.0001f, "cube x");
            AssertNear(3f, loadedCube.Transform.Position.Z, 0.0001f, "cube z");
            AssertNear(90f, loadedCube.Transform.RotationEuler.Y, 0.001f, "cube rotation must round-trip exactly");

            Camera? loadedCamera = loaded.FindByName("Main Camera")?.GetComponent<Camera>();
            Assert(loadedCamera is not null, "camera component missing");
            AssertNear(75f, loadedCamera!.FieldOfView, 0.0001f, "field of view");

            MeshRenderer? loadedRenderer = loadedCube.GetComponent<MeshRenderer>();
            Assert(loadedRenderer?.Mesh?.Name == "Cube", $"mesh did not survive: {loadedRenderer?.Mesh?.Name}");
            Assert(serializer.Warnings.Count == 0, $"unexpected warnings: {string.Join("; ", serializer.Warnings)}");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void SerializerUnknownComponent()
    {
        SceneFile file = new()
        {
            Name = "Broken",
            Objects = new List<GameObjectFile>
            {
                new()
                {
                    Id = 1,
                    Name = "Thing",
                    Components = new List<ComponentFile> { new() { Type = "ScriptThatNoLongerExists" } }
                }
            }
        };

        SceneSerializer serializer = new();
        Scene scene = serializer.FromFile(file);

        Assert(scene.Objects.Count == 1, "the object must still load when one component is unknown");
        Assert(serializer.Warnings.Count == 1, $"expected exactly one warning, got {serializer.Warnings.Count}");
    }

    private static void ProjectRoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"spark-test-{Guid.NewGuid():N}.sparkproj");

        try
        {
            ProjectFile project = new()
            {
                Name = "RoundTrip",
                EntryScene = "Scenes/Main.sparkscene",
                Graphics = new GraphicsMode { Mode = "Fixed", FixedTier = "Medium", PlayerOverride = false }
            };

            ProjectSerializer serializer = new();
            serializer.Save(project, path);
            ProjectFile loaded = serializer.Load(path);

            Assert(loaded.Name == "RoundTrip", $"name was {loaded.Name}");
            Assert(loaded.Graphics.IsFixed, "Fixed mode did not survive");
            Assert(loaded.Graphics.FixedTier == "Medium", $"fixed tier was {loaded.Graphics.FixedTier}");
            Assert(!loaded.Graphics.PlayerOverride, "playerOverride should be false");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    // ------------------------------------------------------------------ editor

    private static void EditorUndoRedo()
    {
        EditorApp editor = new();
        editor.NewScene("Undo");
        editor.CreateDefaultSceneContent();

        GameObject cube = editor.Scene!.FindByName("Cube")!;
        editor.Select(cube);
        editor.Execute(new RenameCommand(cube, "Box"));

        Assert(cube.Name == "Box", $"rename did not apply: {cube.Name}");

        Assert(editor.UndoLast(), "undo reported nothing to undo");
        Assert(cube.Name == "Cube", $"undo did not restore the name: {cube.Name}");

        Assert(editor.RedoLast(), "redo reported nothing to redo");
        Assert(cube.Name == "Box", $"redo did not reapply: {cube.Name}");
    }

    private static void EditorPlayModeRevertsEdits()
    {
        EditorApp editor = new();
        editor.NewScene("PlayMode");
        editor.CreateDefaultSceneContent();

        GameObject cube = editor.Scene!.FindByName("Cube")!;
        Vector3 original = cube.Transform.Position;

        editor.Play();
        Assert(editor.Mode == EditorMode.Play, "editor did not enter play mode");

        editor.Execute(new SetTransformCommand(cube.Transform, position: new Vector3(99f, 99f, 99f)));
        editor.StepFrame();
        Assert(editor.Scene!.FindByName("Cube")!.Transform.Position.X == 99f, "play-mode edit did not apply");

        editor.Stop();
        Assert(editor.Mode == EditorMode.Edit, "editor did not leave play mode");

        GameObject restored = editor.Scene!.FindByName("Cube")!;
        AssertNear(original.X, restored.Transform.Position.X, 0.0001f, "play-mode edit was not reverted");
    }

    private static void EditorInspectorFields()
    {
        EditorApp editor = new();
        editor.NewScene("Inspector");
        editor.CreateDefaultSceneContent();

        GameObject cameraObject = editor.Scene!.FindByName("Main Camera")!;
        editor.Select(cameraObject);

        bool foundFov = false;
        foreach (InspectorField field in editor.Inspector.Fields)
        {
            if (field.Name != nameof(Camera.FieldOfView)) continue;
            foundFov = true;
            Assert(field.HasRange, "FieldOfView declares [Range] and must expose it");
            Assert(field.RangeMin == 1f && field.RangeMax == 179f, $"range was [{field.RangeMin}, {field.RangeMax}]");
            Assert(field.Tooltip.Length == 0, "no tooltip was declared on FieldOfView");
        }

        Assert(foundFov, "the inspector did not expose Camera.FieldOfView");
    }

    // ------------------------------------------------------------------ end to end

    private static void HostSlowMachineScalesDown()
    {
        Quality.Reset();

        GameHost host = new(new GameHostOptions
        {
            Scene = BuildCrowdedScene(400),
            Probe = new FixedHardwareProbe(Flagship()),
            Frames = 300,
            HardwareSpeedFactor = 0.5f
        });

        RunSummary summary = host.Run();

        Assert(summary.StartupTier == QualityTier.Ultra, $"a flagship should start on Ultra, started on {summary.StartupTier}");
        Assert(summary.GovernorAdjustments > 0, "a struggling machine was never adjusted");
        Assert(summary.FinalRenderScale < 1.0f, $"render scale stayed at {summary.FinalRenderScale} despite missing the budget");
        Assert(summary.AverageFrameMs > 0f, "no frame time was recorded");
    }

    private static void HostFastMachineKeepsUltra()
    {
        Quality.Reset();

        GameHost host = new(new GameHostOptions
        {
            Scene = BuildCrowdedScene(50),
            Probe = new FixedHardwareProbe(Flagship()),
            Frames = 300,
            HardwareSpeedFactor = 5f
        });

        RunSummary summary = host.Run();

        Assert(summary.StartupTier == QualityTier.Ultra, $"a flagship should start on Ultra, started on {summary.StartupTier}");
        Assert(summary.FinalTier == QualityTier.Ultra, $"a comfortable machine dropped to {summary.FinalTier}");
        Assert(summary.FinalRenderScale == 1.0f, $"render scale moved to {summary.FinalRenderScale} on a comfortable machine");
    }

    // ------------------------------------------------------------------ fixtures

    private static HardwareProfile Flagship() => new()
    {
        CpuName = "Test Flagship CPU",
        CpuLogicalCores = 16,
        SystemMemoryGb = 32f,
        GpuName = "NVIDIA GeForce RTX 4090",
        VramGb = 24f,
        OsDescription = "test"
    };

    private static Scene BuildCrowdedScene(int cubes)
    {
        Scene scene = new("Stress");

        GameObject camera = scene.CreateGameObject("Main Camera");
        camera.Tag = "MainCamera";
        camera.Transform.Position = new Vector3(0f, 1.5f, -5f);
        camera.AddComponent<Camera>();

        GameObject sun = scene.CreateGameObject("Sun");
        sun.Transform.RotationEuler = new Vector3(50f, -30f, 0f);
        sun.AddComponent<Light>();

        Mesh shared = Mesh.CreateCube();
        for (int i = 0; i < cubes; i++)
        {
            GameObject cube = scene.CreateGameObject($"Cube {i}");
            cube.Transform.Position = new Vector3((i % 20) * 5f, 0.5f, (i / 20) * 5f);
            cube.AddComponent<MeshRenderer>().Mesh = shared;
        }

        return scene;
    }

    // ------------------------------------------------------------------ harness

    private static void Test(string name, Action body)
    {
        Log.Reset();
        Quality.Reset();
        Time.Reset();

        try
        {
            body();
            _passed++;
            Console.WriteLine($"  ok   {name}");
        }
        catch (Exception ex)
        {
            string message = ex is AssertionException ? ex.Message : $"{ex.GetType().Name}: {ex.Message}";
            _failures.Add($"{name} — {message}");
            Console.WriteLine($"  FAIL {name} — {message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new AssertionException(message);
    }

    private static void AssertNear(float expected, float actual, float tolerance, string what)
    {
        if (MathF.Abs(expected - actual) > tolerance)
            throw new AssertionException($"{what}: expected {expected}, got {actual} (tolerance {tolerance})");
    }

    private sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    private sealed class Recorder : Component
    {
        public List<string> Calls { get; } = new();

        public override void Awake() => Calls.Add("Awake");
        public override void OnEnable() => Calls.Add("OnEnable");
        public override void Start() => Calls.Add("Start");
        public override void FixedUpdate() => Calls.Add("FixedUpdate");
        public override void Update() => Calls.Add("Update");
        public override void LateUpdate() => Calls.Add("LateUpdate");
    }

    private sealed class Bomb : Component
    {
        public int UpdateCount { get; private set; }

        public override void Update()
        {
            UpdateCount++;
            throw new InvalidOperationException("deliberate test failure");
        }
    }
}
