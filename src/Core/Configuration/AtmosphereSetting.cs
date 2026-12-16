using System.Numerics;
using System.Text.Json.Serialization;

namespace Atlas.Core.Configuration;

public sealed class AtmosphereSettings  
{  
    public float SunAzimuth { get; set; } = 48.0f;
    public float SunElevation { get; set; } = 22.0f;
    public float FogDensity { get; set; } = 0.0001f;
  
    [JsonIgnore]  
    public Vector3 SunDirection  
    {
        get
        {
            var az = float.DegreesToRadians(SunAzimuth);
            var el = float.DegreesToRadians(SunElevation);
            return Vector3.Normalize(new Vector3(
                MathF.Cos(az) * MathF.Cos(el),
                MathF.Sin(el),
                MathF.Sin(az) * MathF.Cos(el)
            ));
        }
    }
}