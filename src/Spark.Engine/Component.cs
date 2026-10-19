namespace Spark.Engine;

/// <summary>
/// The only base class a game developer derives from. Behaviour attached to a <see cref="GameObject"/>.
///
/// The lifecycle methods are <c>virtual</c> with empty bodies rather than name-based "magic messages"
/// (as in Unity), so a typo is a compile error instead of a method that silently never runs.
/// </summary>
public abstract class Component
{
    /// <summary>The GameObject this is attached to. Set by <see cref="GameObject.AddComponent{T}"/>.</summary>
    public GameObject GameObject { get; internal set; } = null!;

    /// <summary>Shortcut for <c>GameObject.Transform</c>.</summary>
    public Transform Transform => GameObject.Transform;

    /// <summary>When false the update methods are skipped, but the component stays in the scene.</summary>
    public bool Enabled { get; set; } = true;

    public Scene? Scene => GameObject.Scene;

    internal bool AwakeCalled;
    internal bool StartCalled;
    internal bool EnableNotified;

    /// <summary>Once, when the component is created — even if the GameObject is inactive.</summary>
    public virtual void Awake() { }

    /// <summary>Every time the GameObject becomes active.</summary>
    public virtual void OnEnable() { }

    /// <summary>Once, before the first <see cref="Update"/>, only if active.</summary>
    public virtual void Start() { }

    /// <summary>Fixed timestep. Physics and anything that must be deterministic.</summary>
    public virtual void FixedUpdate() { }

    /// <summary>Every frame. Gameplay.</summary>
    public virtual void Update() { }

    /// <summary>Every frame, after all <see cref="Update"/> calls. Camera follow, IK.</summary>
    public virtual void LateUpdate() { }

    /// <summary>When the GameObject is deactivated or this component is disabled.</summary>
    public virtual void OnDisable() { }

    /// <summary>When removed from the GameObject or the GameObject is destroyed.</summary>
    public virtual void OnDestroy() { }

    public override string ToString() => $"{GetType().Name} on '{GameObject?.Name}'";
}
