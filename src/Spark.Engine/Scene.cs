using System;
using System.Collections.Generic;
using Spark.Core;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>
/// A flat collection of GameObjects. Hierarchy lives in <see cref="Transform"/>, not here — which is
/// what makes the scene file a plain list that diffs and merges cleanly.
/// </summary>
public sealed class Scene : IRenderableSource
{
    private readonly List<GameObject> _objects = new();
    private readonly List<MeshRenderer> _renderers = new();
    private readonly List<Camera> _cameras = new();
    private readonly List<Light> _lights = new();

    public Scene(string name = "Untitled") => Name = name;

    public string Name { get; set; }

    /// <summary>File this scene was loaded from, or empty for a scene that has never been saved.</summary>
    public string Path { get; set; } = string.Empty;

    public bool IsDirty { get; internal set; }

    /// <summary>Loaded/created objects, in creation order. Deterministic, so playback is reproducible.</summary>
    public IReadOnlyList<GameObject> Objects => _objects;

    public SceneObjectIdAllocator Ids { get; } = new();

    /// <summary>Seeded so gameplay randomness is reproducible and saveable.</summary>
    public Random Random { get; } = new(12345);

    public int RendererCount => _renderers.Count;
    public int CameraCount => _cameras.Count;
    public int LightCount => _lights.Count;

    public GameObject CreateGameObject(string name)
    {
        GameObject go = new(Ids.Next(), name);
        Add(go);
        return go;
    }

    public void Add(GameObject gameObject)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        if (gameObject.Scene is not null && !ReferenceEquals(gameObject.Scene, this))
            throw new InvalidOperationException($"'{gameObject.Name}' already belongs to scene '{gameObject.Scene.Name}'.");

        _objects.Add(gameObject);
        Ids.Reserve(gameObject.Id);
        gameObject.Scene = this;
        IsDirty = true;
        RebuildCaches();
    }

    public void Remove(GameObject gameObject)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        if (!_objects.Remove(gameObject)) return;

        gameObject.Transform.SetParent(null);
        gameObject.Scene = null;
        IsDirty = true;
        RebuildCaches();
    }

    public GameObject? FindById(SceneObjectId id)
    {
        foreach (GameObject go in _objects)
        {
            if (go.Id == id) return go;
        }
        return null;
    }

    public GameObject? FindByName(string name)
    {
        foreach (GameObject go in _objects)
        {
            if (string.Equals(go.Name, name, StringComparison.Ordinal)) return go;
        }
        return null;
    }

    public GameObject? FindByTag(string tag)
    {
        foreach (GameObject go in _objects)
        {
            if (string.Equals(go.Tag, tag, StringComparison.Ordinal)) return go;
        }
        return null;
    }

    /// <summary>Objects with no parent, in creation order.</summary>
    public IEnumerable<GameObject> RootObjects
    {
        get
        {
            foreach (GameObject go in _objects)
            {
                if (go.Transform.IsRoot) yield return go;
            }
        }
    }

    public Camera? MainCamera
    {
        get
        {
            foreach (Camera camera in _cameras)
            {
                if (camera.GameObject.ActiveInHierarchy && camera.Enabled) return camera;
            }
            return null;
        }
    }

    internal void NotifyComponentAdded(GameObject gameObject) { IsDirty = true; RebuildCaches(); }

    internal void NotifyComponentRemoved(GameObject gameObject) { IsDirty = true; RebuildCaches(); }

    internal void NotifyActiveStateChanged(GameObject gameObject) { IsDirty = true; }

    /// <summary>
    /// Appends every renderer that is active and within <paramref name="maxDistance"/> of the camera.
    /// Returns the number of renderers <em>examined</em>, so the pipeline can report how many it culled.
    /// </summary>
    public int CollectVisible(Vector3 cameraPosition, float maxDistance, List<VisibleRenderer> output)
    {
        ArgumentNullException.ThrowIfNull(output);

        float maxSqrDistance = maxDistance * maxDistance;
        int examined = 0;

        foreach (MeshRenderer renderer in _renderers)
        {
            examined++;

            if (!renderer.Enabled || !renderer.GameObject.ActiveInHierarchy) continue;
            if (renderer.Mesh is null) continue;

            Vector3 worldPosition = renderer.Transform.WorldPosition;
            float distanceSqr = Vector3.SqrDistance(cameraPosition, worldPosition);

            // Shrink the test by the object's own radius so big things do not pop out early.
            float radius = renderer.Mesh.Bounds.BoundingRadius;
            float effective = maxSqrDistance + radius * radius;
            if (distanceSqr > effective) continue;

            output.Add(new VisibleRenderer(
                renderer.Mesh.Handle,
                renderer.Material?.Handle ?? 0,
                renderer.Transform.LocalToWorldMatrix,
                renderer.Tint,
                worldPosition,
                radius));
        }

        return examined;
    }

    private void RebuildCaches()
    {
        _renderers.Clear();
        _cameras.Clear();
        _lights.Clear();

        foreach (GameObject go in _objects)
        {
            foreach (Component component in go.Components)
            {
                switch (component)
                {
                    case MeshRenderer renderer:
                        _renderers.Add(renderer);
                        break;
                    case Camera camera:
                        _cameras.Add(camera);
                        break;
                    case Light light:
                        _lights.Add(light);
                        break;
                }
            }
        }
    }
}
