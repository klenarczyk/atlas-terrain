#version 330 core

uniform vec2 uResolution;
uniform float uRenderDist;
uniform float uFov;

uniform vec3 uCamPos;
uniform vec3 uCamForward;
uniform vec3 uCamRight;
uniform vec3 uCamUp;

uniform int uSeed;
uniform int uOctaves;
uniform float uTerrainScale;
uniform float uMaxHeight;

uniform vec3 uSunDir;
uniform float uFogDensity;

out vec4 FragColor;

// - Noise & Hashing -

float hash(ivec2 gridCell)
{
    uint seed = uint(uSeed);
    uvec2 state = uvec2(gridCell);
    state = state * 1664525u + 1013904223u;

    state.x += state.y * 1664525u + seed;
    state.y += state.x * 1664525u + (seed ^ 0x9E3779B9u);

    state ^= (state >> 16u);
    state *= 2246822519u;
    state ^= (state >> 13u);

    return float(state.x & 0x00FFFFFFu) / float(0x01000000u);
}

// Returns vec3(noiseValue, dNoise/dx, dNoise/dz)
vec3 noised(vec2 xz)
{
    ivec2 cell = ivec2(floor(xz));
    vec2 f = fract(xz);

    // Quintic interpolation curve + derivative
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

    float a = hash(cell + ivec2(0, 0));
    float b = hash(cell + ivec2(1, 0));
    float c = hash(cell + ivec2(0, 1));
    float d = hash(cell + ivec2(1, 1));

    float k0 = a;
    float k1 = b - a;
    float k2 = c - a;
    float k3 = a - b - c + d;

    return vec3(
        k0 + k1 * u.x + k2 * u.y + k3 * u.x * u.y,
        du * (vec2(k1, k2) + k3 * u.yx)
    );
}

// - Terrain -

const mat2 OCTAVE_ROTATION = mat2(0.8, -0.6, 0.6, 0.8);
const float LACUNARITY = 2.02;
const float GAIN = 0.5;

float sampleTerrainHeight(vec2 xz, float viewDist, float pixelScale)
{
    vec2 pos = xz * uTerrainScale;
    float elevation = 0.0;
    float amp = 1.0;
    float freq = uTerrainScale;
    
    // World-space width of one pixel at distance viewDist
    float pixelFootprint = max(viewDist * pixelScale, 0.0001);

    for (int i = 0; i < uOctaves; i++)
    {
        // Stop once octave features become smaller than ~1.5 pixels (Nyquist limit)
        float nyquistRatio = freq * pixelFootprint;
        if (nyquistRatio > 0.65) break;

        float lodFade = 1.0 - smoothstep(0.35, 0.65, nyquistRatio);
        
        vec3 noiseSample = noised(pos);
        elevation += amp * mix(0.5, noiseSample.x, lodFade);
        
        amp *= GAIN;
        freq *= LACUNARITY;
        pos = OCTAVE_ROTATION * pos * LACUNARITY;
    }

    return pow(max(elevation, 0.0), 1.35) * uMaxHeight;
}

vec3 calculateNormal(vec3 pos, float hitDist, float pixelScale)
{
    vec2 eps = vec2(max(0.05, 0.0005 * hitDist), 0.0);
    
    float gradX = sampleTerrainHeight(pos.xz - eps.xy, hitDist, pixelScale) 
                - sampleTerrainHeight(pos.xz + eps.xy, hitDist, pixelScale);
    
    float gradZ = sampleTerrainHeight(pos.xz - eps.yx, hitDist, pixelScale) 
                - sampleTerrainHeight(pos.xz + eps.yx, hitDist, pixelScale);
    
    return normalize(vec3(gradX, 2.0 * eps.x, gradZ));
}

// - Raymarching & Soft shadows -

float raymarch(vec3 rayOrigin, vec3 rayDir, float maxDist, float pixelScale)
{
    float maxPossibleHeight = uMaxHeight * 2.5;
    if (rayOrigin.y > maxPossibleHeight && rayDir.y >= 0.0)
    {
        return -1.0;
    }
    
    float rayDist = 0.1;
    float stepSize = 0.0;

    for (int i = 0; i < 512; i++)
    {
        vec3 currPos = rayOrigin + rayDir * rayDist;
        float terrainHeight = sampleTerrainHeight(currPos.xz, rayDist, pixelScale);
        float heightAboveSurface = currPos.y - terrainHeight;

        if (heightAboveSurface < 0.002 * rayDist)
        {
            // Binary search refinement between (rayDist - stepSize) and rayDist
            float lo = rayDist - stepSize;
            float hi = rayDist;
            for (int j = 0; j < 5; j++)
            {
                float midDist = 0.5 * (lo + hi);
                vec3 midPos = rayOrigin + rayDir * midDist;
                if (midPos.y - sampleTerrainHeight(midPos.xz, midDist, pixelScale) > 0.0)
                    lo = midDist;
                else
                    hi = midDist;
            }
            return 0.5 * (lo + hi);
        }

        // Tighten step multiplier for steep peaks
        stepSize = max(0.05 + 0.001 * rayDist, heightAboveSurface * 0.45);
        rayDist += stepSize;
        
        if (rayDist > maxDist) break;
    }

    return -1.0;
}

float calculateSoftShadow(vec3 rayOrigin, vec3 sunDir, float cameraDist, float pixelScale)
{
    float shadowFactor = 1.0;
    float shadowDist = 0.5;
    
    for (int i = 0; i < 32; i++)
    {
        vec3 currPos = rayOrigin + sunDir * shadowDist;
        
        // Combine camera and ray distance for shadow LOD
        float heightAboveSurface = currPos.y - sampleTerrainHeight(currPos.xz, cameraDist + shadowDist, pixelScale);
        
        shadowFactor = min(shadowFactor, 12.0 * heightAboveSurface / shadowDist);
        if (shadowFactor < 0.001) return 0.0;
        
        shadowDist += clamp(heightAboveSurface * 0.5, 0.4, 25.0);
    }
    
    return clamp(shadowFactor, 0.0, 1.0);
}

// - Shading -

vec3 shadeTerrain(vec3 pos, vec3 normal, vec3 sunDir, float hitDist, float pixelScale)
{
    // Base material palette
    vec3 rockCol = vec3(0.89, 0.67, 0.61);
    vec3 albedo = rockCol;
    
    // Lighting
    float nDotL = max(dot(normal, sunDir), 0.0);
    vec3 shadowRayOrigin = pos + normal * 0.5 + sunDir * 0.3;
    float shadow  = nDotL > 0.0 ? calculateSoftShadow(shadowRayOrigin, sunDir, hitDist, pixelScale) : 0.0;
    
    vec3 sunRadiance = vec3(1.35, 1.15, 0.90);
    vec3 light = nDotL * shadow * sunRadiance;
    
    return albedo * light;
}

// - Main -

void main()
{
    vec2 uv = (gl_FragCoord.xy * 2.0 - uResolution) / uResolution.y;

    // Camera ray
    float focalLength = 1.0 / tan(radians(uFov) * 0.5);
    float pixelScale = 2.0 / (uResolution.y * focalLength);
    
    vec3 rayOrigin = uCamPos;
    vec3 rayDir = normalize(uCamForward * focalLength + uCamRight * uv.x + uCamUp * uv.y);

    // Sky background
    vec3 sunDir = normalize(uSunDir);
    vec3 horizonColor = vec3(0.6, 0.75, 0.9);
    vec3 zenithColor = vec3(0.2, 0.4, 0.7);
    vec3 skyColor = mix(horizonColor, zenithColor, clamp(rayDir.y, 0.0, 1.0));
    vec3 color = skyColor;
    
    float hitDist = raymarch(rayOrigin, rayDir, uRenderDist, pixelScale);
    
    if (hitDist > 0.0)
    {
        vec3 hitPos = rayOrigin + rayDir * hitDist;
        vec3 normal = calculateNormal(hitPos, hitDist, pixelScale);
        color = shadeTerrain(hitPos, normal, sunDir, hitDist, pixelScale);

        // Atmospheric fog
        vec3 extinctionCoeff = vec3(0.6, 1.0, 1.4) * uFogDensity;
        vec3 transmittance = exp(-hitDist * extinctionCoeff);

        color = mix(skyColor, color, transmittance);
    }
    
    // Gamma correction (assuming sRGB)
    color = pow(color, vec3(1.0 / 2.2));
    FragColor = vec4(color, 1.0);
}