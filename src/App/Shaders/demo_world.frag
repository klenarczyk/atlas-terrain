#version 330 core

uniform vec2 uResolution;
uniform vec3 uCamPos;
uniform vec3 uCamForward;
uniform vec3 uCamRight;
uniform vec3 uCamUp;
uniform float uFov;
uniform vec3 uSunDir;

out vec4 FragColor;

void main()
{
    // NDC
    vec2 uv = (gl_FragCoord.xy * 2.0 - uResolution) / uResolution.y;

    float focalLength = 1.0 / tan(radians(uFov) * 0.5);
    vec3 rayOrigin = uCamPos;
    vec3 rayDir = normalize(uCamForward * focalLength + uCamRight * uv.x + uCamUp * uv.y);

    // Sky + sun
    vec3 sunDir = normalize(uSunDir);
    float sunAmount = max(dot(rayDir, sunDir), 0.0);
    vec3 sky = mix(vec3(0.62, 0.76, 0.92), vec3(0.20, 0.38, 0.68), clamp(rayDir.y, 0.0, 1.0));
    sky += vec3(1.0, 0.85, 0.6) * pow(sunAmount, 16.0) * 0.3;
    sky += vec3(1.0, 0.95, 0.85) * smoothstep(0.9985, 0.9998, sunAmount) * 2.0;

    vec3 col = sky;

    // Ray-plane intersection
    if (rayDir.y < -0.0001 && rayOrigin.y > 0.0)
    {
        float t = -rayOrigin.y / rayDir.y;
        if (t > 0.0 && t < 3000.0)
        {
            vec3 hit = rayOrigin + rayDir * t;

            // 10-meter and 50-meter ground grid
            vec2 grid10 = abs(fract(hit.xz * 0.1 - 0.5) - 0.5) / fwidth(hit.xz * 0.1);
            float line10 = 1.0 - min(min(grid10.x, grid10.y), 1.0);

            vec2 grid50 = abs(fract(hit.xz * 0.02 - 0.5) - 0.5) / fwidth(hit.xz * 0.02);
            float line50 = 1.0 - min(min(grid50.x, grid50.y), 1.0);

            vec3 ground = vec3(0.16, 0.18, 0.20);
            ground = mix(ground, vec3(0.24, 0.27, 0.30), line10 * 0.5);
            ground = mix(ground, vec3(0.38, 0.42, 0.46), line50 * 0.8);

            // Horizon fog
            float fog = 1.0 - exp(-t * 0.0002);
            col = mix(ground, sky, clamp(fog, 0.0, 1.0));
        }
    }

    // Gamma correction
    col = pow(col, vec3(1.0 / 2.2));
    FragColor = vec4(col, 1.0);
}