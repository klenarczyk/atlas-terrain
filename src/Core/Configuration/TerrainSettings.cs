namespace Atlas.Core.Configuration;

public sealed class TerrainSettings
{
    public int Seed { get; set; } = 123;
    public float Scale { get; set; } = 0.0045f;
    public float MaxHeight { get; set; } = 120.0f;
    public int FbmOctaves { get; set; } = 7;
    public float DomainWarpStrength { get; set; } = 0.35f;
}