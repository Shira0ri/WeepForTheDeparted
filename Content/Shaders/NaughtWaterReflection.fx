// ============================================================================
// NaughtWaterReflection.fx — Nihility Domain Entity & Projectile Water Mirror
//
// Sampler bindings:
//   s0 (Source)     : Isolated entity/projectile capture RT (LinearClamp).
//   s2 (uCapillary) : Seamless capillary water-slope normal/height texture (LinearWrap).
//   s3 (uWake)      : Screen-space dynamic water wake impulse field RT (LinearClamp).
//
// Coordinate space:
//   uv (TEXCOORD0) in [0, 1]^2 screen UV; reflects below uSurfaceY with the exact
//   same wave phases, capillary optics, and foot impulses as BlackHoleSky.fx.
//
// Techniques:
//   - Technique1 (P0): ps_3_0 premultiplied alpha water mirror composite
// ============================================================================

#include "Include/WeepWater.fxh"

sampler2D Source : register(s0);
sampler2D uCapillary : register(s2);
sampler2D uWake : register(s3);
float uWakeActive;

float2 uResolution;
float uTime;
float uSurfaceY;
float uOpacity;
float uFade;
// Shared with BlackHoleSky.fx: mirror compression, depth fade, highlight radiance, ridge exponent.
float4 uWaterSurface;
// Shared with BlackHoleSky.fx: broad horizontal-wave frequency, angular speed, UV amplitude/depth.
float3 uWaterUndulation;
// Shared with BlackHoleSky.fx: fine-wave frequency, angular speed, UV amplitude/depth, lateral scale.
float4 uWaterRipple;
float uEdgeFade;
float uPurpleResonance;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uRippleActive;
float2 uRippleCenter;
float uRippleRadius;
float uCinematicLight;
float2 uLightCenter;
float4 uFootRipple0;
float4 uFootRipple1;
float4 uFootRipple2;
float4 uFootRipple3;

float DistanceInScreenHeights(float2 a, float2 b)
{
    float2 delta = a - b;
    delta.x *= uResolution.x / max(uResolution.y, 1.0);
    return length(delta);
}

float4 WaterReflection(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float depth = max(uv.y - uSurfaceY, 0.0);
    float waterFade = saturate(depth * uWaterSurface.y);
    float broadPhase = depth * uWaterUndulation.x - uTime * uWaterUndulation.y;
    float finePhase = depth * uWaterRipple.x - uTime * uWaterRipple.y
                    + sin(uv.x * uWaterRipple.w + uTime * uWaterUndulation.y);
    // Evaluate derivatives outside the reflection branch for ps_3_0 / MojoShader safety.
    float fineResolved = 1.0 - smoothstep(1.0, 3.0, fwidth(finePhase));
    float fineWave = sin(finePhase) * fineResolved;

    float4 field = WeepWaterField(uCapillary, uWake, uv, depth, uTime, uWakeActive);

    // Mirror only the isolated visible source with the same compression and dual-scale waves as BlackHoleSky.
    float safeResY = max(uResolution.y, 1.0);
    float aspect = uResolution.x / safeResY;
    float2 footRipple = WeepEvalFootRipples(
        uv, aspect, uFootRipple0, uFootRipple1, uFootRipple2, uFootRipple3) * waterFade;
    float2 sourceUV = float2(
        uv.x + depth * (sin(broadPhase) * uWaterUndulation.z
                      + fineWave * uWaterRipple.z * waterFade)
             + footRipple.x * 0.012,
        uSurfaceY - depth * uWaterSurface.x + footRipple.y * 0.004
    );
    sourceUV += WeepWaterOffset(field, depth);
    float2 edge = min(sourceUV, 1.0 - sourceUV);
    float coverage = saturate(min(edge.x, edge.y) / max(uEdgeFade, 1e-5));
    float attenuation = exp(-depth / max(uFade, 1e-5)) * (1.0 - saturate(depth));
    float breakup = lerp(1.0, 0.55 + 0.45 * sin(broadPhase * 2.3), saturate(depth * 2.0));
    float crest = saturate(field.z * length(field.xy) * 0.4);
    float split = crest * 0.003;
    float4 reflected = tex2D(Source, saturate(sourceUV));
    float4 upper = tex2D(Source, saturate(sourceUV + float2(split, 0.006)));
    float4 lower = tex2D(Source, saturate(sourceUV - float2(split, 0.006)));
    reflected.rgb = lerp(reflected.rgb, max(reflected.rgb, (upper.rgb + lower.rgb) * 0.5), 0.4);
    reflected.r = lerp(reflected.r, upper.r, crest);
    reflected.gb = lerp(reflected.gb, lower.gb, crest);
    float ridge = saturate(field.z * (0.3 + length(field.xy))) * 0.22;
    reflected.rgb = reflected.rgb * WeepWaterAbsorption(depth) * float3(0.87, 0.93, 1.0)
                  * (1.0 - saturate(field.w)) + float3(1.0, 0.82, 0.86) * ridge * reflected.a;
    reflected *= coverage * attenuation * breakup;

    // Cinematic rectangles are never captured. Their intensity instead produces
    // a narrow light spill on the water around the local player's contact line.
    float2 lightDelta = uv - uLightCenter;
    lightDelta.x *= aspect;
    float spill = exp(-abs(lightDelta.x) * 8.0 - depth * 18.0) * uCinematicLight;
    reflected.rgb += float3(1.0, 0.91, 0.95) * spill;

    float resonance = uPurpleResonance;
    float luminance = dot(reflected.rgb, float3(0.299, 0.587, 0.114));
    float3 violet = luminance * float3(0.90, 0.38, 1.32);
    reflected.rgb = lerp(reflected.rgb, violet, saturate(resonance));

    float mask = uOpacity;
    if (uRippleActive > 0.5)
        mask *= 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04,
                                DistanceInScreenHeights(uv, uRippleCenter));
    if (uAudienceActive > 0.5)
        mask *= 1.0 - smoothstep(uAudienceRadius - 2.0 / safeResY, uAudienceRadius,
                                DistanceInScreenHeights(uv, uAudienceCenter));

    // Keep premultiplied alpha, including zero-alpha additive Naught glows.
    return reflected * mask * color * step(uSurfaceY, uv.y);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 WaterReflection();
    }
}
