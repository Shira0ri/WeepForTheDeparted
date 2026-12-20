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

    // A tiny side-dependent displacement makes the sampled plate lighting lean
    // across the cleave without resampling or blurring the underlying live scene.
    float side = sign(radial.y + radial.x * 0.2401);
    float web = smoothstep(0.20, 0.52, uProgress);
    float2 plateUV = uv + float2(side * 0.002 * web, 0.0);
    float plate = tex2D(uVoronoi, plateUV).r;
    float crack = tex2D(uCracks, uv).r;
    float smoke = tex2D(uSmoke, uv + float2(uTime * 0.003, 0.0)).r;
    float tilt = saturate(0.5 + ddx(plate) * 3.0 - ddy(plate) * 3.0);
    float3 glass = lerp(float3(0.12, 0.12, 0.13), float3(0.76, 0.77, 0.79), tilt);

    // Cubic collapse contracts the ring and angular spokes to the focal point.
    float collapse = saturate((uProgress - 0.78) / 0.12);
    float cubic = collapse * collapse * collapse;
    float ringRadius = (1.0 - cubic) * 0.65;
    float ring = exp(-abs(distanceFromFocus - ringRadius) * 160.0) * step(0.78, uProgress);
    float spokes = pow(abs(cos(angle * 3.5)), 32.0) * saturate(1.0 - distanceFromFocus / max(ringRadius, 0.01));
    float singularity = exp(-distanceFromFocus * 45.0) * cubic;
    glass += float3(1.0, 0.78, 0.84) * (ring + spokes * collapse + singularity);
    float glassAlpha = saturate(web * 0.055 + (ring + spokes * collapse + singularity) * 0.95);

    // Six discrete visual slots: three evolving vermilion/black starburst/tear
    // frames, then a black core on white, a hollow black ring, and a B&W splatter blast.
    float frame = min(floor(saturate((uProgress - 0.90) / 0.10) * 6.0), 5.0);
    float jagged = 0.08 * abs(sin(angle * 11.0 + crack * 4.0 + frame * 1.7));
    float star = pow(abs(cos(angle * 5.5 + frame * 0.25)), 12.0) * (0.42 + frame * 0.14);
    float tearStreak = step(2.0, frame) * abs(sin(radial.y * 28.0 + crack * 6.0)) * 0.35;
    float tear = 1.0 - step(0.08 + jagged + star + tearStreak, distanceFromFocus);
    float3 vermilion = float3(0.902, 0.0, 0.0);
    float3 impact = lerp(vermilion, 0.0, tear);
    float core = 1.0 - step(0.19 + jagged, distanceFromFocus);
    float inner = 1.0 - step(0.11 + jagged * 0.55, distanceFromFocus);
    float3 inverseCore = (1.0 - core).xxx;
    float3 hollowRing = (1.0 - core + inner).xxx;
    float splatter = step(0.0, sin(angle * 37.0 + crack * 5.0 + distanceFromFocus * 12.0));
    splatter = lerp(1.0, splatter, 1.0 - smoothstep(0.30, 0.95, distanceFromFocus));
    impact = lerp(impact, inverseCore, step(3.0, frame));
    impact = lerp(impact, hollowRing, step(4.0, frame));
    impact = lerp(impact, splatter.xxx, step(5.0, frame));
    impact = lerp(impact, lerp(0.5, impact, 0.68), saturate(uSoften));

    // Ash-grey fog composites over the shards and fades without a white flash.
    float3 haze = lerp(float3(0.722, 0.710, 0.710), float3(0.769, 0.769, 0.769), smoke);
    float hazeIn = smoothstep(0.16, 0.52, uProgress);
    float hazeOut = 1.0 - smoothstep(0.68, 1.0, uProgress);
    float hazeAlpha = hazeIn * hazeOut * 0.84;
    float impactMask = step(0.90, uProgress);
    float sheathAlpha = lerp(glassAlpha, lerp(1.0, 0.70, saturate(uSoften)), impactMask);
    float3 color = lerp(glass, impact, impactMask);
    color = lerp(color, haze, step(0.5, uPhase));
    float alpha = lerp(sheathAlpha, hazeAlpha, step(0.5, uPhase)) * audience;
    return float4(saturate(color) * alpha, alpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_ScreenBreak();
    }
}
