namespace Atlas.Core.Configuration;

public sealed class AtlasConfig
{
    public TerrainSettings Terrain { get; set; } = new();
    public AtmosphereSettings Atmosphere { get; set; } = new();
    public CameraSettings Camera { get; set; } = new();
}