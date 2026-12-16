namespace Atlas.Core.Configuration;

public sealed class CameraSettings
{
    public float Fov { get; set; } = 60.0f;
    public float MoveSpeed { get; set; } = 40.0f;
    public float BoostMultiplier { get; set; } = 4.0f;
    public float LookSensitivity { get; set; } = 0.12f;
    public float MaxRenderDistance { get; set; } = 20000.0f; // 2500 -> 20000
}
