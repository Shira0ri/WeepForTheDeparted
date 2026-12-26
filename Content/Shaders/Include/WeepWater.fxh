// ============================================================================
// WeepWater.fxh — Shared Nihility Domain Water Field, Optics & Foot Ripples
//
// Consumers:
//   - WeepForTheDeparted/Content/Shaders/BlackHoleSky.fx
//   - WeepForTheDeparted/Content/Shaders/NaughtWaterReflection.fx
//
// Both water composites share identical screen-space field coordinates,
// logarithmic capillary depth compression, wake refraction, absorption, and
// perspective-squashed foot/slash/unsheath water impulses.
// Target: ps_3_0 (FNA3D / MojoShader safe).
// ============================================================================

#ifndef WEEP_WATER_FXH
#define WEEP_WATER_FXH

// Logarithmic depth compresses capillary rows near the horizon; spacing widens below.
float4 WeepWaterField(
    sampler2D capillaryTex,
    sampler2D wakeTex,
    float2 uv,
    float depth,
    float time,
    float wakeActive)
{
    float rows = log2(1.0 + depth * 28.0) * 5.0;
    float3 cap = tex2D(capillaryTex, float2(uv.x * 3.0 + time * 0.015, rows - time * 0.04)).rgb;
    float4 wake = tex2D(wakeTex, uv) * wakeActive;
    return float4((cap.rg - 0.5) * (1.5 + cap.b), 0.0, 0.0) + float4(wake.rg * 5.0, wake.b, wake.a);
}

// Slopes refract horizontally; wake shear is intentionally identical in both passes.
float2 WeepWaterOffset(float4 field, float depth)
{
    return float2(field.x * 0.009, field.y * 0.0015) * saturate(depth * 14.0);
}

// Depth-attenuated water absorption curve (pow base floored for GLSL/MojoShader safety).
float WeepWaterAbsorption(float depth)
{
    return 0.70 * pow(max(saturate(1.0 - depth), 1e-4), 4.0);
}

// Single expanding water impulse: xy = screen UV, z = radius (screen heights), w = amplitude.
float2 WeepEvalFootRipple(float2 coords, float aspect, float4 impulse)
{
    if (impulse.w <= 0.001)
        return float2(0.0, 0.0);
    float2 d = coords - impulse.xy;
    d.x *= aspect;
    // Squash vertically to match perspective horizontal water plane.
    d.y *= 2.4;
    float dist = length(d);
    float ringDist = dist - impulse.z;
    float env = exp(-abs(ringDist) * 32.0) * impulse.w;
    float wave = sin(ringDist * 95.0) * env;
    float dirX = d.x / max(dist, 0.001);
    return float2(wave * dirX, abs(wave));
}

// Sum of four concurrent foot/slash/unsheath water impulses.
float2 WeepEvalFootRipples(
    float2 coords,
    float aspect,
    float4 r0,
    float4 r1,
    float4 r2,
    float4 r3)
{
    return WeepEvalFootRipple(coords, aspect, r0)
         + WeepEvalFootRipple(coords, aspect, r1)
         + WeepEvalFootRipple(coords, aspect, r2)
         + WeepEvalFootRipple(coords, aspect, r3);
}

#endif // WEEP_WATER_FXH
