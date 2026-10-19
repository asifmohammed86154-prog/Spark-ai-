using System;
using Spark.Core;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>
/// Geometry. Handles are integers assigned when the mesh is uploaded to the backend; the managed side
/// keeps the source data so it can be re-uploaded after a device reset.
/// </summary>
public sealed class Mesh
{
    public string Name { get; set; } = "Mesh";

    /// <summary>Backend-side handle. 0 means "not uploaded".</summary>
    public int Handle { get; set; }

    public Vector3[] Vertices { get; set; } = Array.Empty<Vector3>();

    public int[] Triangles { get; set; } = Array.Empty<int>();

    public Spark.Core.Bounds Bounds { get; private set; }

    public int TriangleCount => Triangles.Length / 3;

    public void RecalculateBounds()
    {
        if (Vertices.Length == 0)
        {
            Bounds = default;
            return;
        }

        Vector3 min = Vertices[0];
        Vector3 max = Vertices[0];
        foreach (Vector3 v in Vertices)
        {
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        Bounds = Spark.Core.Bounds.Encapsulate(min, max);
    }

    /// <summary>A cube centred on the origin. The default shape of every new project.</summary>
    public static Mesh CreateCube(float size = 1f)
    {
        float h = size * 0.5f;

        Mesh mesh = new() { Name = "Cube" };
        mesh.Vertices = new[]
        {
            new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(-h, h, -h),
            new Vector3(-h, -h, h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h)
        };
        mesh.Triangles = new[]
        {
            0, 2, 1, 0, 3, 2,   // back
            4, 5, 6, 4, 6, 7,   // front
            0, 1, 5, 0, 5, 4,   // bottom
            3, 7, 6, 3, 6, 2,   // top
            0, 4, 7, 0, 7, 3,   // left
            1, 2, 6, 1, 6, 5    // right
        };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>A flat quad on the XZ plane, centred on the origin. Used for the default ground plane.</summary>
    public static Mesh CreateQuad(float size = 1f)
    {
        float h = size * 0.5f;

        Mesh mesh = new() { Name = "Quad" };
        mesh.Vertices = new[]
        {
            new Vector3(-h, 0f, -h), new Vector3(h, 0f, -h), new Vector3(h, 0f, h), new Vector3(-h, 0f, h)
        };
        mesh.Triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        return mesh;
    }
}

/// <summary>
/// Surface appearance. <see cref="RequiredFeatures"/> is how a material declares its cost to the
/// adaptive-graphics system: if the machine cannot afford the feature, the renderer substitutes the
/// cheaper path instead of the game shipping a separate low-spec build.
/// </summary>
public sealed class Material
{
    public string Name { get; set; } = "Material";

    public int Handle { get; set; }

    public Color32 Albedo { get; set; } = Color32.White;

    public float Metallic { get; set; }

    public float Smoothness { get; set; } = 0.5f;

    /// <summary>Features this material wants. <see cref="QualityFeature.None"/> means "draws anywhere, even on Minimal".</summary>
    public QualityFeature RequiredFeatures { get; set; } = QualityFeature.None;

    /// <summary>Shared by every renderer that does not override it. One instance, reused.</summary>
    public static Material Default { get; } = new() { Name = "Default", Handle = 1 };
}

/// <summary>
/// Draws a <see cref="Mesh"/> at the GameObject's transform.
/// The material property is called <see cref="SharedMaterial"/> (as in Unity) precisely so the type
/// name and the member name never collide.
/// </summary>
public sealed class MeshRenderer : Component
{
    public MeshRenderer()
    {
        SharedMaterial = Spark.Engine.Material.Default;
    }

    public Mesh? Mesh { get; set; }

    public Material? SharedMaterial { get; set; }

    [SerializeField]
    public Color32 Tint = Color32.White;

    [SerializeField]
    public bool CastsShadows = true;

    [SerializeField]
    public bool ReceivesShadows = true;

    /// <summary>World-space bounds, used for culling and the viewport gizmo.</summary>
    public Spark.Core.Bounds WorldBounds
    {
        get
        {
            if (Mesh is null) return default;
            return new Spark.Core.Bounds(Transform.WorldPosition, Mesh.Bounds.Extents);
        }
    }
}
