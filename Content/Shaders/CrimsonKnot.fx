// ============================================================================
// CrimsonKnot.fx — Crimson Knot Mark Sprite, Core Haze, Sparks & Arc Flicker
//
// Sampler bindings:
//   s0 (uImage0) : Straight-alpha Crimson Knot petal sprite texture (LinearClamp).
//
// Coordinate space:
//   UV (TEXCOORD0) in [0, 1]^2 sprite quad UV; radial haze and spark masks are
//   evaluated in centered [-1, 1]^2 space.
//
// Parameters:
//   uTime        : Elapsed seconds for breathing, spark drift, and arc ticks
//   uGlow        : Stack/resonance glow pulse [0..1]
//   uFlash       : Diagonal white-pink transition flash decay [0..1]
//   uAmbientGlow : Idle sinusoidal brightness modulation amplitude
//   uGlowColor   : Core haze & spark accent RGB
//   uCoreHaze    : Radial behind-flower haze opacity scalar
//
// Techniques:
//   - Technique1 (P0): ps_3_0 premultiplied alpha output
// ============================================================================

#include "ChrysosMath.fxh"

sampler2D uImage0 : register(s0);

float uTime;
float uGlow;
float uFlash;
float uAmbientGlow;
float3 uGlowColor;
float uCoreHaze;

struct KnotPixelInput
{
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};

float4 PS_CrimsonKnot(KnotPixelInput input) : COLOR0
{
    float4 texel = tex2D(uImage0, input.UV);
    float alpha = texel.a * input.Color.a;

    // Soft radial haze centered behind the core; never hugs petal edges or fills V-notches.
    float coreRadius = length((input.UV - 0.5) * 2.0);
    float hazeFalloff = 1.0 - smoothstep(0.05, 0.78, coreRadius);
    hazeFalloff *= hazeFalloff;
    float pulse = saturate(uGlow);
    float hazePulse = 0.90 + 0.10 * sin(uTime * 1.6) + pulse * 0.45;
    float hazeAlpha = saturate(hazeFalloff * uCoreHaze * hazePulse * input.Color.a);

    // Sparse drifting pin-sparks around the mark (soft dots, well inside quad bounds).
    float radialMask = 1.0 - smoothstep(0.55, 0.92, coreRadius);
    float sparkleTick = floor(uTime * 0.9);
    float2 sparkleUv = input.UV + float2(0.0, uTime * 0.04);
    float2 sparkleCellScale = float2(18.0, 21.0);
    float2 sparkleCell = floor(sparkleUv * sparkleCellScale);
    float sparkleHash = ChryHashCell(sparkleCell + float2(sparkleTick * 7.0, sparkleTick * 13.0));
    float2 sparklePoint = sparkleCell + float2(frac(sparkleHash * 17.0), frac(sparkleHash * 31.0));
    float sparkleDist = length(sparkleUv * sparkleCellScale - sparklePoint);
    float sparkle = (1.0 - smoothstep(0.04, 0.13, sparkleDist)) * step(0.992, sparkleHash) * radialMask;
    float sparkleAlpha = sparkle * 0.65 * input.Color.a;

    // Occasional razor-thin jagged lightning flicker arcing near the right/outer edge.
    float arcTick = floor(uTime * 6.0);
    float arcGate = step(0.96, ChryHashCell(float2(arcTick * 3.1, 11.7)));
    float arcY = floor(input.UV.y * 28.0);
    float arcJitter = (ChryHashCell(float2(arcY, arcTick)) - 0.5) * 0.055;
    float arcDist = abs(input.UV.x - (0.72 + arcJitter));
    float arcMask = (1.0 - smoothstep(0.004, 0.014, arcDist)) * radialMask * arcGate;
    float arcAlpha = arcMask * 0.75 * input.Color.a;

    if (alpha <= 0.002 && hazeAlpha <= 0.002 && sparkleAlpha <= 0.002 && arcAlpha <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Uploaded mod PNG/.rawimg texels carry straight RGB; premultiply by texel.a for AlphaBlend.
    // input.Color from Color.White * SpriteOpacity is already premultiplied by vertex alpha.
    float3 rgb = texel.rgb * input.Color.rgb * texel.a;
    float ambient = 1.0 + sin(uTime * 2.0) * uAmbientGlow;
    rgb *= ambient + pulse;

    // Sweep a narrow diagonal white-pink band across UV space as the transition timer decays.
    float flashPhase = 1.0 - saturate(uFlash);
    float bandCenter = flashPhase * 2.4 - 0.2;
    float bandDistance = abs(input.UV.x + input.UV.y - bandCenter);
    float flashBand = 1.0 - smoothstep(0.0, 0.085, bandDistance);
    float flash = saturate(uFlash) * flashBand;
    rgb = lerp(rgb, alpha * float3(1.0, 0.80, 0.90), flash);

    // Under-composite radial core haze behind the crisp flower, then overlay sparse sparks & arc.
    float3 hazeRgb = uGlowColor * hazeAlpha;
    float3 outRgb = rgb + hazeRgb * (1.0 - alpha);
    float outAlpha = alpha + hazeAlpha * (1.0 - alpha);

    float3 accentColor = lerp(uGlowColor, float3(1.0, 0.95, 1.0), 0.65);
    outRgb += accentColor * sparkleAlpha + float3(1.0, 0.92, 0.98) * arcAlpha;
    outAlpha = saturate(outAlpha + sparkleAlpha * 0.5 + arcAlpha * 0.7);
    return float4(outRgb, outAlpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_CrimsonKnot();
    }
}
