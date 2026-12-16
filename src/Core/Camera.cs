using System.Numerics;
using Atlas.Core.Configuration;

namespace Atlas.Core;

public class Camera
{
    private readonly CameraSettings _settings;

    public Vector3 Position { get; set; } = new(0f, 250f, -25f);
    public float Yaw { get; set; } = 90f;
    public float Pitch { get; set; } = -12f;
    
    public Vector3 Forward { get; private set; }
    public Vector3 Right { get; private set; }
    public Vector3 Up { get; private set; }
    public float Fov => _settings.Fov;

    public Camera(CameraSettings settings)
    {
        _settings = settings;
        UpdateVectors();
    }

    public void Rotate(float deltaX, float deltaY)
    {
        Yaw = ((Yaw + deltaX * _settings.LookSensitivity) % 360f + 360f) % 360f;
        Pitch = Math.Clamp(Pitch - deltaY * _settings.LookSensitivity, -89f, 89f);
        UpdateVectors();
    }

    public void Move(Vector3 localInput, float deltaTime, bool boost)
    {
        if (localInput == Vector3.Zero) return;

        var speed = _settings.MoveSpeed * (boost ? _settings.BoostMultiplier : 1f);
        var dir = Vector3.Normalize(localInput);

        Position += (Forward * dir.Z + Right * dir.X + Vector3.UnitY * dir.Y) * speed * deltaTime;
    }

    private void UpdateVectors()
    {
        var yawRad = float.DegreesToRadians(Yaw);
        var pitchRad = float.DegreesToRadians(Pitch);

        Forward = Vector3.Normalize(new Vector3(
            MathF.Cos(yawRad) * MathF.Cos(pitchRad),
            MathF.Sin(pitchRad),
            MathF.Sin(yawRad) * MathF.Cos(pitchRad)
        ));

        Right = Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
        Up = Vector3.Normalize(Vector3.Cross(Right, Forward));
    }
}