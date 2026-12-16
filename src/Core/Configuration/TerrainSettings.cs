namespace Atlas.Core.Configuration;

public sealed class TerrainSettings
{
    public int Seed { get; set; } = 123;
    public float Scale { get; set; } = 0.0045f; // 0.0045 -> 0.0005
    public float MaxHeight { get; set; } = 120.0f; // 120 -> 450.0
    public int FbmOctaves { get; set; } = 10;
}