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

// - Constants -

const mat2 OCTAVE_ROTATION = mat2(0.8, -0.6, 0.6, 0.8);
const float LACUNARITY = 2.02;
const float GAIN = 0.5;

const float CLOUD_HEIGHT = 4500.0;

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

float sampleTerrainHeight(vec2 xz, float viewDist, float pixelScale)
{
    vec2 pos = xz * uTerrainScale;
    float elevation = 0.0;
    vec2 derivSum = vec2(0.0);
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
        float val = mix(0.5, noiseSample.x, lodFade);
        vec2 deriv = noiseSample.yz * lodFade;

        derivSum += deriv;
        elevation += amp * val / (1.0 + dot(derivSum, derivSum) * 0.5); // Flatten steep slopes & sharpen ridges
        
        amp *= GAIN;
        freq *= LACUNARITY;
        pos = OCTAVE_ROTATION * pos * LACUNARITY;
    }

    // Carve flat valleys and steep cliff walls
    float cliffy = smoothstep(0.25, 0.8, elevation);
    elevation = mix(elevation, cliffy, 0.1);
    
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

// - Sky & Clouds -

float sampleCloudDensity(vec2 xz)
{
    vec2 pos = xz * 0.00035;
    float density = 0.0;
    float amp = 0.5;

    for (int i = 0; i < 5; i++)
    {
        density += amp * noised(pos).x;
        amp *= 0.5;
        pos = OCTAVE_ROTATION * pos * 2.02;
    }

    return smoothstep(0.42, 0.78, density);
}

vec3 evalClearSky(vec3 rayDir, vec3 sunDir)
{
    vec3 horizonColor = vec3(0.45, 0.65, 0.88);
    vec3 zenithColor = vec3(0.06, 0.24, 0.62);
    
    vec3 skyColor = mix(zenithColor, horizonColor, pow(1.0 - max(rayDir.y, 0.0), 4.0));

    // Sun
    float rDotL = max(dot(rayDir, sunDir), 0.0);
    skyColor += vec3(1.0, 0.80, 0.55) * pow(rDotL, 10.0) * 0.30;
    skyColor += vec3(1.0, 0.95, 0.85) * smoothstep(0.9985, 0.9998, rDotL) * 1.8;

    return skyColor;
}

vec3 applyClouds(vec3 skyColor, vec3 rayOrigin, vec3 rayDir, vec3 sunDir, float maxDist)
{
    if (rayDir.y > 0.01 && rayOrigin.y < CLOUD_HEIGHT)
    {
        float cloudDist = (CLOUD_HEIGHT - rayOrigin.y) / rayDir.y;

        // Only draw if nothing is in front
        if (maxDist < 0.0 || cloudDist < maxDist)
        {
            vec2 cloudPos = rayOrigin.xz + rayDir.xz * cloudDist;
            float cloudCover = sampleCloudDensity(cloudPos);
            float rDotL = max(dot(rayDir, sunDir), 0.0);

            vec3 cloudShadowCol = vec3(0.32, 0.48, 0.72);
            vec3 cloudBrightCol = vec3(1.10, 1.05, 0.98) + vec3(0.35, 0.22, 0.10) * pow(rDotL, 6.0);
            vec3 cloudColor = mix(cloudShadowCol, cloudBrightCol, cloudCover);

            float horizonFade = smoothstep(0.01, 0.18, rayDir.y);
            skyColor = mix(skyColor, cloudColor, cloudCover * horizonFade * 0.85);
        }
    }
    return skyColor;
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
    vec3 rockCol = vec3(0.24, 0.15, 0.11);
    vec3 albedo = rockCol;
    
    // Direct sunlight
    float nDotL = max(dot(normal, sunDir), 0.0);
    vec3 shadowRayOrigin = pos + normal * 0.5 + sunDir * 0.3;
    float shadow  = nDotL > 0.0 ? calculateSoftShadow(shadowRayOrigin, sunDir, hitDist, pixelScale) : 0.0;
    
    // Hemisphere
    float skyFill = clamp(0.5 + 0.5 * normal.y, 0.0, 1.0);
    
    // Ground bounce
    float groundBounce = clamp(0.5 - 0.5 * normal.y, 0.0, 1.0);
    
    // Final shading
    vec3 sunRadiance = vec3(1.65, 1.35, 1.00);
    vec3 light = vec3(0.0);
    
    light += nDotL * shadow * sunRadiance;
    light += skyFill * vec3(0.18, 0.34, 0.62);
    light += groundBounce * vec3(0.12, 0.09, 0.07);
    
    return albedo * light;
}

vec3 acesToneMap(vec3 x)
{
    return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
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
    vec3 clearSky = evalClearSky(rayDir, sunDir);
    
    float hitDist = raymarch(rayOrigin, rayDir, uRenderDist, pixelScale);
    vec3 color;
    
    if (hitDist > 0.0)
    {
        vec3 hitPos = rayOrigin + rayDir * hitDist;
        vec3 normal = calculateNormal(hitPos, hitDist, pixelScale);
        color = shadeTerrain(hitPos, normal, sunDir, hitDist, pixelScale);

        // Atmospheric fog
        float fogDist = max(hitDist - 450.0, 0.0);
        float transmittance = exp(-fogDist * uFogDensity);

        float rDotL = max(dot(rayDir, sunDir), 0.0);
        vec3 fogColor = mix(vec3(0.18, 0.36, 0.68), vec3(0.55, 0.68, 0.85), pow(1.0 - max(rayDir.y, 0.0), 3.0));
        fogColor += vec3(0.45, 0.32, 0.18) * pow(rDotL, 8.0);

        color = mix(fogColor, color, transmittance);
    }
    else
    {
        color = applyClouds(clearSky, rayOrigin, rayDir, sunDir, hitDist);
    }

    // Tone mapping + Gamma correction
    color = acesToneMap(max(color, vec3(0.0)));
    color = pow(color, vec3(1.0 / 2.2));
    FragColor = vec4(color, 1.0);
}