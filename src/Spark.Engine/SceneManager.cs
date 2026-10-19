using System;
using System.Collections.Generic;

namespace Spark.Engine;

/// <summary>
/// Owns the loaded scenes and decides which one the engine ticks.
/// Spark One loads one scene at a time; additive loading is a v1.1 concern.
/// </summary>
public sealed class SceneManager
{
    private readonly Dictionary<string, Scene> _loaded = new(StringComparer.Ordinal);

    public Scene? ActiveScene { get; private set; }

    public IReadOnlyCollection<Scene> LoadedScenes => _loaded.Values;

    public int LoadedCount => _loaded.Count;

    public Scene CreateScene(string name)
    {
        Scene scene = new(name);
        _loaded[name] = scene;
        ActiveScene ??= scene;
        return scene;
    }

    public void Register(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        _loaded[scene.Name] = scene;
        ActiveScene ??= scene;
    }

    public bool LoadScene(string name)
    {
        if (!_loaded.TryGetValue(name, out Scene? scene)) return false;
        ActiveScene = scene;
        SceneChanged?.Invoke(scene);
        return true;
    }

    public Scene? Get(string name) => _loaded.TryGetValue(name, out Scene? scene) ? scene : null;

    public void UnloadAll()
    {
        _loaded.Clear();
        ActiveScene = null;
    }

    public event Action<Scene>? SceneChanged;
}
