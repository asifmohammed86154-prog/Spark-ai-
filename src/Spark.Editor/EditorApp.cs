using System;
using System.Collections.Generic;
using Spark.Core;
using Spark.Engine;
using Spark.ProjectFormat;

namespace Spark.Editor;

public enum EditorMode
{
    /// <summary>Normal editing. Changes persist.</summary>
    Edit = 0,

    /// <summary>The loop is running. Changes are temporary and reverted on exit.</summary>
    Play = 1,

    /// <summary>Frozen mid-frame; values can still be inspected and nudged.</summary>
    Paused = 2
}

/// <summary>
/// The editor. Same <see cref="Spark.Engine"/> as a shipped game, running in <see cref="EditorMode.Edit"/>.
///
/// Two rules keep it honest:
///   1. Every mutation goes through <see cref="Execute"/> as an undoable command.
///   2. Entering play mode snapshots the scene; leaving restores it. That single rule removes the
///      "I lost my edits when I pressed Play" footgun without any special-casing.
///
/// There is no window, no widget and no draw call anywhere in this class (ADR-007).
/// </summary>
public sealed class EditorApp
{
    private readonly ProjectSerializer _projects;
    private readonly SceneSerializer _scenes;
    private readonly Stack<IEditorCommand> _undo = new();
    private readonly Stack<IEditorCommand> _redo = new();

    private SceneFile? _playSnapshot;
    private EngineLoop? _playLoop;

    public EditorApp(ProjectSerializer? projects = null, SceneSerializer? scenes = null)
    {
        _projects = projects ?? new ProjectSerializer();
        _scenes = scenes ?? new SceneSerializer();
        Console = new ConsoleModel();
        Console.Attach();
    }

    public ProjectFile? Project { get; private set; }

    public string? ProjectDirectory { get; private set; }

    public Scene? Scene { get; private set; }

    public EditorMode Mode { get; private set; } = EditorMode.Edit;

    public GameObject? Selection { get; private set; }

    public HierarchyModel Hierarchy { get; } = new();

    public InspectorModel Inspector { get; } = new();

    public ViewportModel Viewport { get; } = new();

    public ConsoleModel Console { get; }

    public int UndoDepth => _undo.Count;

    public int RedoDepth => _redo.Count;

    // ------------------------------------------------------------ project & scene

    public ProjectFile OpenProject(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Project = _projects.Load(path);
        ProjectDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));

        if (!string.IsNullOrWhiteSpace(Project.EntryScene))
        {
            string scenePath = System.IO.Path.Combine(ProjectDirectory ?? ".", Project.EntryScene);
            if (System.IO.File.Exists(scenePath)) Scene = _scenes.Load(scenePath);
            else Log.Warn($"Entry scene '{Project.EntryScene}' not found; opened an empty scene.");
        }

        Scene ??= NewScene("Untitled");
        Refresh();
        return Project;
    }

    public Scene NewScene(string name)
    {
        Scene = new Scene(name);
        Selection = null;
        _undo.Clear();
        _redo.Clear();
        Refresh();
        return Scene;
    }

    /// <summary>
    /// Fills a new scene with a camera, a light, a ground plane and a cube — the "defaults that work"
    /// rule from the plan. A brand-new project is already a runnable game.
    /// </summary>
    public Scene CreateDefaultSceneContent()
    {
        Scene scene = Scene ?? NewScene("Untitled");

        GameObject camera = scene.CreateGameObject("Main Camera");
        camera.Tag = "MainCamera";
        camera.Transform.Position = new Vector3(0f, 1.6f, -5f);
        Camera cameraComponent = camera.AddComponent<Camera>();
        cameraComponent.Aspect = 16f / 9f;

        GameObject sun = scene.CreateGameObject("Directional Light");
        sun.Transform.RotationEuler = new Vector3(50f, -30f, 0f);
        sun.AddComponent<Light>();

        GameObject ground = scene.CreateGameObject("Ground");
        MeshRenderer groundRenderer = ground.AddComponent<MeshRenderer>();
        groundRenderer.Mesh = Mesh.CreateQuad(20f);
        groundRenderer.SharedMaterial = new Material { Name = "Ground", Handle = 2, Albedo = new Color32(90, 96, 108, 255) };
        ground.Transform.Scale = new Vector3(1f, 1f, 1f);

        GameObject cube = scene.CreateGameObject("Cube");
        cube.Transform.Position = new Vector3(0f, 0.5f, 0f);
        MeshRenderer cubeRenderer = cube.AddComponent<MeshRenderer>();
        cubeRenderer.Mesh = Mesh.CreateCube(1f);
        cubeRenderer.SharedMaterial = new Material { Name = "Cube", Handle = 3, Albedo = new Color32(226, 141, 62, 255) };

        Refresh();
        return scene;
    }

    public GameObject CreateGameObject(string name, Transform? parent = null)
    {
        Scene scene = Scene ?? throw new InvalidOperationException("No scene is open.");
        GameObject go = scene.CreateGameObject(name);
        if (parent is not null) go.Transform.SetParent(parent);
        Select(go);
        return go;
    }

    public void Select(GameObject? gameObject)
    {
        Selection = gameObject;
        Refresh();
    }

    // ------------------------------------------------------------ commands & undo

    public void Execute(IEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Mode == EditorMode.Play) Log.Warn("Editing during play mode is temporary and will be reverted on exit.");

        command.Do();
        _undo.Push(command);
        _redo.Clear();
        if (Scene is not null) Scene.IsDirty = true;
        Refresh();
    }

    public bool UndoLast()
    {
        if (_undo.Count == 0) return false;
        IEditorCommand command = _undo.Pop();
        command.Undo();
        _redo.Push(command);
        if (Scene is not null) Scene.IsDirty = true;
        Refresh();
        return true;
    }

    public bool RedoLast()
    {
        if (_redo.Count == 0) return false;
        IEditorCommand command = _redo.Pop();
        command.Do();
        _undo.Push(command);
        if (Scene is not null) Scene.IsDirty = true;
        Refresh();
        return true;
    }

    // ------------------------------------------------------------ play mode

    public void Play()
    {
        if (Mode != EditorMode.Edit) return;
        if (Scene is null) throw new InvalidOperationException("No scene is open.");

        // The snapshot is what makes play-mode edits safe to make.
        _playSnapshot = _scenes.ToFile(Scene);
        _playLoop = new EngineLoop(Scene);
        SceneManagerBridge.Manager ??= new SceneManager();
        SceneManagerBridge.Manager.Register(Scene);
        Mode = EditorMode.Play;
        Log.Info("Play mode: changes from here are temporary.");
    }

    public void Pause()
    {
        if (Mode == EditorMode.Play) Mode = EditorMode.Paused;
        else if (Mode == EditorMode.Paused) Mode = EditorMode.Play;
    }

    /// <summary>Advances exactly one frame. Bound to F7.</summary>
    public void StepFrame(float deltaSeconds = 1f / 60f)
    {
        if (_playLoop is null) return;
        _playLoop.Tick(deltaSeconds);
        Refresh();
    }

    public void Stop()
    {
        if (Mode == EditorMode.Edit) return;

        if (_playSnapshot is not null && Scene is not null)
        {
            // Restore the pre-play scene rather than trying to reverse whatever the game did.
            Scene restored = _scenes.FromFile(_playSnapshot);
            restored.Path = Scene.Path;
            Scene = restored;
            Selection = null;
        }

        _playSnapshot = null;
        _playLoop = null;
        Mode = EditorMode.Edit;
        Log.Info("Exited play mode; the scene was restored.");
        Refresh();
    }

    public EngineLoop? PlayLoop => _playLoop;

    // ------------------------------------------------------------ persistence

    public void SaveScene()
    {
        if (Scene is null) throw new InvalidOperationException("No scene is open.");
        if (string.IsNullOrWhiteSpace(Scene.Path))
        {
            if (ProjectDirectory is null) throw new InvalidOperationException("Open a project before saving.");
            Scene.Path = System.IO.Path.Combine(ProjectDirectory, "Scenes", Scene.Name + SparkFile.SceneExtension);
        }

        _scenes.Save(Scene, Scene.Path);
        Log.Info($"Saved {System.IO.Path.GetFileName(Scene.Path)}");
        Refresh();
    }

    public IReadOnlyList<string> LastLoadWarnings => _scenes.Warnings;

    /// <summary>Rebuilds every panel from the current scene and selection.</summary>
    public void Refresh()
    {
        Hierarchy.Rebuild(Scene, Selection?.Id);
        Inspector.Rebuild(Selection);
    }
}
