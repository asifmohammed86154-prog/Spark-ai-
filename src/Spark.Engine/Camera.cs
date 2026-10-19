using Spark.Core;
using Spark.Rendering;

namespace Spark.Engine;

/// <summary>Renders a scene. Every project starts with one, tagged <c>MainCamera</c>.</summary>
public sealed class Camera : Component
{
    /// <summary>Vertical field of view in degrees.</summary>
    [SerializeField, Range(1f, 179f)]
    public float FieldOfView = 60f;

    [SerializeField, Range(0.001f, 10f)]
    public float NearClipPlane = 0.1f;

    [SerializeField, Range(1f, 20000f)]
    public float FarClipPlane = 1000f;

    [SerializeField]
    public Color32 BackgroundColor = new(24, 26, 32, 255);

    /// <summary>Width / height of the render target. Set by the host when the window resizes.</summary>
    public float Aspect { get; set; } = 16f / 9f;

    public bool IsMainCamera => string.Equals(GameObject.Tag, "MainCamera", System.StringComparison.Ordinal);

    public Matrix4x4 ProjectionMatrix =>
        Matrix4x4.CreatePerspective(FieldOfView, Aspect <= 0f ? 1f : Aspect, NearClipPlane, FarClipPlane);

    public Matrix4x4 WorldToCameraMatrix =>
        Matrix4x4.CreateView(Transform.WorldPosition, Transform.WorldRotation);

    public Matrix4x4 ViewProjectionMatrix => ProjectionMatrix * WorldToCameraMatrix;

    /// <summary>The first enabled camera in the active scene, or null.</summary>
    public static Camera? Main => SceneManagerBridge.ActiveScene?.MainCamera;
}

/// <summary>
/// Bridge so engine components can reach the ambient scene without a static using cycle.
/// Set once by the host at startup.
/// </summary>
public static class SceneManagerBridge
{
    public static SceneManager? Manager { get; set; }

    public static Scene? ActiveScene => Manager?.ActiveScene;
}
