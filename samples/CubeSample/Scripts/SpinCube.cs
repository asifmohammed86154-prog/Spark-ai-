using Spark.Engine;

/// <summary>
/// Attach this to the Cube in Sample.sparkscene. This is the entire program.
/// </summary>
public class SpinCube : Component
{
    [SerializeField, Range(0f, 360f), Tooltip("Degrees per second around Y")]
    public float DegreesPerSecond = 45f;

    [SerializeField, Range(0f, 4f)]
    public float BobHeight = 0.25f;

    private float _startedAt;

    public override void Start()
    {
        _startedAt = Time.Current;
        Log.Info($"{GameObject.Name} spinning at {DegreesPerSecond} deg/s");
    }

    public override void Update()
    {
        Transform.Rotate(0f, DegreesPerSecond * Time.DeltaTime, 0f);

        if (BobHeight > 0f)
        {
            float t = Time.Current - _startedAt;
            Vector3 position = Transform.Position;
            position.Y = 0.5f + Mathf.Sin(t * 2f) * BobHeight;
            Transform.Position = position;
        }
    }
}
