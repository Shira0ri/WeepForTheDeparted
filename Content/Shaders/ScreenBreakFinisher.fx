sampler2D uCracks : register(s0);
sampler2D uVoronoi : register(s1);
sampler2D uSmoke : register(s2);

float2 uFocal;
float2 uScreenSize;
float uPhase;
float uProgress;
float uTime;
float uSoften;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;

float4 PS_ScreenBreak(float2 uv : TEXCOORD0) : COLOR0
{
    // UV distances use screen height as the unit so circles stay circular on wide displays.
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 radial = uv - uFocal;
    radial.x *= aspect;
    float distanceFromFocus = length(radial);
    float angle = atan2(radial.y, radial.x);
    float2 audienceDelta = uv - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audience = lerp(1.0, 1.0 - smoothstep(uAudienceRadius - 2.0 / max(uScreenSize.y, 1.0),
        uAudienceRadius, length(audienceDelta)), saturate(uAudienceActive));

    // The baked Voronoi field supplies plate boundaries; its local gradients
    // approximate a tilted reflective surface without a separate normal map.
    float plate = tex2D(uVoronoi, uv).r;
    float crack = tex2D(uCracks, uv).r;
    float smoke = tex2D(uSmoke, uv + float2(uTime * 0.003, 0.0)).r;
    float rim = saturate(length(float2(ddx(plate), ddy(plate))) * 8.0);
    float specular = saturate(0.4 + ddx(plate) * 3.0 - ddy(plate) * 3.0);
    float build = saturate(uProgress * 2.0 + 0.2);
    // Dark crack borders, not bright cell interiors, form the glowing fissures.
    float web = smoothstep(0.76, 0.96, 1.0 - crack) * build * (0.5 + 0.5 * saturate(1.0 - distanceFromFocus));
    float3 glass = float3(0.035, 0.027, 0.035) + specular * 0.025 + rim * float3(0.10, 0.07, 0.08);
    glass += web * float3(0.85, 0.10, 0.19) + pow(web, 5.0) * float3(0.65, 0.45, 0.48);

    // Cubic collapse contracts the ring toward the focal point. Seven narrow
    // angular lobes produce the radial spokes and sharpen as the ring converges.
    float collapse = saturate((uProgress - 0.78) / 0.12);
    float cubic = collapse * collapse * collapse;
    float ringRadius = (1.0 - cubic) * 0.65;
    float ring = exp(-abs(distanceFromFocus - ringRadius) * 160.0) * step(0.78, uProgress);
    float spokes = pow(abs(cos(angle * 3.5)), 32.0) * saturate(1.0 - distanceFromFocus / max(ringRadius, 0.01));
    float singularity = exp(-distanceFromFocus * 45.0) * cubic;
    glass += float3(1.0, 0.72, 0.80) * (ring + spokes * collapse + singularity);

    // A perturbed radial boundary makes the first impact a jagged black blot.
    float tendrils = abs(sin(angle * 11.0 + crack * 4.0)) * 0.14;
    float blot = 1.0 - step(0.20 + tendrils, distanceFromFocus);
    float3 impact1 = lerp(float3(0.78, 0.0, 0.08), float3(0.0, 0.0, 0.0), blot);

    // Hard thresholding produces a 1-bit woodcut; the softened setting blends
    // its extremes toward middle grey to reduce contrast without removing motion.
    float burst = sin(angle * 37.0 + crack * 5.0 + distanceFromFocus * 12.0);
    float ink = step(0.0, burst + (uProgress - 0.935) * 4.0);
    float3 impact2 = lerp(ink.xxx, lerp(0.5, ink, 0.68).xxx, step(0.5, uSoften));

    // The pale smoky washout sweeps in after the outward shard blast, peaks in a
    // brief rose-white flash (omitted when softened), then fades cleanly to clear.
    float3 haze = lerp(float3(0.68, 0.62, 0.66), float3(0.88, 0.78, 0.82), smoke);
    float hazeIn = smoothstep(0.16, 0.52, uProgress);
    float hazeOut = 1.0 - smoothstep(0.68, 1.0, uProgress);
    float hazeAlpha = hazeIn * hazeOut * 0.84;
    float peak = smoothstep(0.46, 0.62, uProgress) * (1.0 - smoothstep(0.68, 0.90, uProgress))
        * 0.90 * (1.0 - step(0.5, uSoften));
    float3 aftermath = lerp(haze, float3(1.0, 0.94, 0.96), peak);

    // Only fissures and collapse geometry cover the live scene before impact;
    // leave plate interiors transparent so the arena and boss remain crisp.
    float impactMask = step(0.90, uProgress);
    float glassAlpha = saturate(web * 0.78
        + (ring + spokes * collapse + singularity) * 0.95);
    float impactAlpha = lerp(1.0, 0.70, step(0.5, uSoften));
    float sheathAlpha = lerp(glassAlpha, impactAlpha, impactMask);
    float aftermathAlpha = saturate(max(hazeAlpha, peak));

    float3 color = glass;
    color = lerp(color, impact1, impactMask * (1.0 - step(0.935, uProgress)));
    color = lerp(color, impact2, step(0.935, uProgress));
    color = lerp(color, aftermath, step(0.5, uPhase));
    float alpha = lerp(sheathAlpha, aftermathAlpha, step(0.5, uPhase)) * audience;
    return float4(saturate(color) * alpha, alpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_ScreenBreak();
    }
}
