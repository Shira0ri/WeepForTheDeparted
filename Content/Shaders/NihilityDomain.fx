// ============================================================================
// NihilityDomain.fx — Nihility Domain Scene Color Grade & Core Bloom Composite
//
// Sampler bindings:
//   s0 (uImage0)    : Terraria screen target (LinearClamp).
//   s1 (uBreakMask) : Screen-Break Finisher fracture mask RT (LinearClamp).
//   s2 (uInkWash)   : Tileable ink-grain noise texture (LinearWrap; B channel).
//   s3 (uBloomMap)  : Blurred HDR core bloom RT (BloomComposite pass only).
//
// Coordinate space:
//   coords (TEXCOORD0) in [0, 1]^2 screen UV; radial masks use aspect-corrected
//   screen-height units via uScreenSize.
//
// Parameters:
//   uOpacity / uFallbackGrade / uMaskAmbient : Domain grade blend & ambient dim
//   uSplitLine / uBreakParams                : Screen-Break fault projection & weights
//   uNegativeFlash / uAnomalyPulse           : Activation flash & slash chromatic shift
//   uRippleCenter / uRippleRadius / uRippleActive     : Expanding/contracting wave mask
//   uAudienceCenter / uAudienceRadius / uAudienceActive : MP audience boundary mask
//   uVoidCenter / uVoidRadius / uBloomIntensity       : Core bloom singularity exclusion
//
// Techniques:
//   - Technique1     (P0): Monochrome + selective crimson/violet domain grade
//   - BloomComposite (P0): Masked HDR core bloom composite outside event horizon
// ============================================================================

#include "Include/WeepDomainBreak.fxh"

sampler2D uImage0 : register(s0);
sampler2D uBreakMask : register(s1);
sampler2D uInkWash : register(s2);
sampler2D uBloomMap : register(s3);
float2 uVoidCenter;
float uVoidRadius;
float uBloomIntensity;

float uOpacity;
float4 uSplitLine;
float4 uBreakParams;
float uNegativeFlash;
float uAnomalyPulse;
float2 uScreenSize;
float2 uRippleCenter;
float uRippleRadius;
float uRippleActive;
float uFallbackGrade;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uMaskAmbient;

float4 PS_NihilityDomain(float2 coords : TEXCOORD0) : COLOR0
{
    float2 uv = coords;
    float safeW = max(uScreenSize.x, 1.0);
    float safeH = max(uScreenSize.y, 1.0);
    float aspect = safeW / safeH;
    float2 audienceDelta = coords - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audienceDistance = length(audienceDelta);
    float audience = uAudienceActive > 0.5
        ? 1.0 - smoothstep(uAudienceRadius - 2.0 / safeH, uAudienceRadius, audienceDistance) : 1.0;
    float3 original = tex2D(uImage0, coords).rgb;
    float pulse = uAnomalyPulse * audience;

    // Chromatic anomaly pulse during slashes (hoisted unconditional taps avoid branch derivatives).
    float shift = (pulse > 0.001) ? (3.5 / safeW) * pulse : 0.0;
    float shiftedR = tex2D(uImage0, saturate(uv + float2(shift, 0.0))).r;
    float shiftedB = tex2D(uImage0, saturate(uv - float2(shift, 0.0))).b;
    float3 src = (pulse > 0.001) ? float3(shiftedR, original.g, shiftedB) : original;

    // Luminance calculation
    float luma = dot(src, float3(0.299, 0.587, 0.114));

    // Clean high-contrast monochrome base
    float contrastLuma = saturate((luma - 0.42) * 1.48 + 0.40);
    bool fallbackGrade = uFallbackGrade > 0.5;
    if (fallbackGrade)
    {
        contrastLuma = saturate((luma - 0.40) * 1.36 + 0.39);
    }
    float3 mono = contrastLuma.xxx;

    // Selective color retention: keep pure Crimson and Void Violet vivid while suppressing mundane brown wood/dirt!
    float greenRatio = src.g / max(src.r, 0.001);
    float redDominance = src.r - max(src.g * 1.55, src.b * 1.35);
    float redMask = smoothstep(0.08, 0.28, redDominance);
    redMask *= saturate(1.0 - (greenRatio - 0.28) / 0.16);
    if (fallbackGrade)
    {
        redDominance = src.r - max(src.g * 1.20, src.b * 1.12);
        redMask = smoothstep(0.025, 0.17, redDominance) * (1.0 - smoothstep(0.30, 0.46, greenRatio));
    }

    // Void Violet (Acheron purple / scabbard aura / Octobolt rift): high R and B, low G
    float violetDominance = min(src.r, src.b) - src.g * 1.5;
    float violetMask = smoothstep(0.06, 0.22, violetDominance);

    float preserveMask = saturate(redMask * 1.2 + violetMask);

    // Boosted crimson vibrancy
    float3 redBoostedSrc = src;
    if (fallbackGrade)
    {
        redBoostedSrc.r = lerp(src.r, saturate(1.28 * src.r + 0.07), redMask);
        redBoostedSrc.gb = src.gb * (1.0 - 0.08 * redMask);
    }
    else if (redMask > 0.05)
    {
        redBoostedSrc.r = saturate(src.r * 1.35 + 0.10);
        redBoostedSrc.gb = src.gb * 0.82;
    }

    // Authored violet pixels survive the grade; resonance recolors only isolated water layers.
    float3 boostedSrc = redBoostedSrc;
    // Neutral slate preserves only a slight cool cast; highlights remain incandescent white.
    float3 mutedColor = mono * float3(0.94, 0.96, 1.0);
    mutedColor = lerp(mutedColor, src, smoothstep(0.84, 0.98, min(src.r, min(src.g, src.b))));

    float3 domainGraded = lerp(mutedColor, boostedSrc, preserveMask * 0.98);

    // Sample blue-channel ink grain without branching: the radial envelope confines the
    // wash to the edges, while the tiled grain breaks up the otherwise smooth oval.
    float ink = tex2D(uInkWash, coords * uScreenSize / 512.0).b;
    float2 centerOffset = (uv - 0.5) * 1.25;
    float vignetteStrength = fallbackGrade ? 0.16 : 0.28;
    float edge = saturate(dot(centerOffset, centerOffset));
    float vignette = saturate(1.0 - edge * vignetteStrength * lerp(0.75, 1.25, ink));
    domainGraded *= vignette;

    // Wave Masking: Tied directly to the expanding / contracting wave boundary!
    float waveMask = uOpacity;
    float shockwave = 0.0;

    if (uRippleActive > 0.5)
    {
        float2 rDelta = uv - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);

        // 1.0 inside the wave, 0.0 ahead of the wave; suppress white ring during Screen-Break Finisher
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        float breakQuiet = 1.0 - step(0.001, uBreakParams.w);
        shockwave = exp(-abs(rDist - uRippleRadius) * 55.0) * 1.6 * breakQuiet;

        waveMask = saturate(uOpacity * waveEdge);
    }

    float2 split = WeepDomainSplit(uBreakMask, coords, uScreenSize, uSplitLine, uBreakParams);
    waveMask *= split.x;
    // Ahead of wave: 100% normal bright vanilla world (src).
    // Inside wave: 100% graded domain world (domainGraded).
    float3 finalColor = lerp(src, domainGraded * (1.0 - uMaskAmbient), waveMask);

    // Brilliant glowing reflection shockwave line at the wave boundary!
    finalColor += float3(1.0, 0.92, 0.96) * (shockwave * uOpacity);

    // Clamp HDR shockwave overshoot before negative-flash inversion.
    finalColor = saturate(finalColor);

    // Negative flash on activation
    finalColor = lerp(finalColor, 1.0 - finalColor, uNegativeFlash * 0.88);

    finalColor = lerp(original, finalColor, split.x);
    finalColor += (float3(0.85, 0.04, 0.10) + float3(0.65, 0.55, 0.55)) * split.y * waveMask;
    return float4(lerp(original, finalColor, audience), 1.0);
}

// The scene is already graded by Filters.Scene. Add only the blurred hot cores;
// distance uses screen-height units exactly as the sky's event horizon does.
// The exclusion reaches zero throughout the singularity, and the split, reveal,
// and audience masks prevent bloom from painting across domain boundaries.
float4 PS_CoreBloom(float2 coords : TEXCOORD0) : COLOR0
{
    float3 scene = tex2D(uImage0, coords).rgb;
    float3 bloom = tex2D(uBloomMap, coords).rgb;
    float4 breakMask = WeepBreakSample(uBreakMask, coords, uScreenSize, uSplitLine);
    float split = 1.0 - saturate(max(breakMask.r * uBreakParams.x, breakMask.g * uBreakParams.y))
        * step(0.001, uBreakParams.w);
    float safeH = max(uScreenSize.y, 1.0);
    float aspect = uScreenSize.x / safeH;
    float2 voidDelta = coords - uVoidCenter;
    voidDelta.x *= aspect;
    float outsideVoid = smoothstep(uVoidRadius, uVoidRadius + max(uVoidRadius * 0.08, 1e-4), length(voidDelta));
    float2 rippleDelta = coords - uRippleCenter;
    rippleDelta.x *= aspect;
    float wave = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, length(rippleDelta));
    wave = lerp(1.0, wave, step(0.5, uRippleActive));
    float2 audienceDelta = coords - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audience = 1.0 - smoothstep(uAudienceRadius - 2.0 / safeH, uAudienceRadius, length(audienceDelta));
    audience = lerp(1.0, audience, step(0.5, uAudienceActive));
    return float4(scene + bloom * (uBloomIntensity * uOpacity * outsideVoid * split * wave * audience), 1.0);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_NihilityDomain();
    }
}

technique BloomComposite
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_CoreBloom();
    }
}
