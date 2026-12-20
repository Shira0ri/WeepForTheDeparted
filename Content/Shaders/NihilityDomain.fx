sampler2D uImage0 : register(s0);
sampler2D uBreakMask : register(s1);

float uTime;
float uOpacity;
float4 uSplitLine;
float2 uSplitParams;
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

// Temporary Cross-Rift Purple Domain Resonance + fast wave mask
float uPurpleResonance;
float2 uResWaveCenter;
float uResWaveRadius;
float uResWaveActive;

// The line is in projected screen space; distances are measured in screen-height units.
// A piecewise-linear fault offsets each lip without temporal shimmer.
float4 BreakSample(float2 uv, float2 resolution)
{
    float2 delta = uv - uSplitLine.xy;
    float aspect = resolution.x / resolution.y;
    delta.x *= aspect;
    float2 dir = uSplitLine.zw;
    float2 local = float2(dot(delta, dir), dot(delta, float2(-dir.y, dir.x)));
    float2 maskUV = float2(local.x / aspect, local.y) + 0.5;
    float inside = step(0.0, maskUV.x) * step(maskUV.x, 1.0)
                 * step(0.0, maskUV.y) * step(maskUV.y, 1.0);
    float4 sampled = tex2D(uBreakMask, maskUV);
    return float4(sampled.rg * inside, lerp(float2(0.5, 0.5), sampled.ba, inside));
}
float2 DomainSplit(float2 uv, float2 resolution)
{
    if (uBreakParams.w <= 0.001)
        return float2(1.0, 0.0);
    float4 mask = BreakSample(uv, resolution);
    float tear = saturate(max(mask.r * uBreakParams.x, mask.g * uBreakParams.y));
    return float2(1.0 - tear, 0.0);
}
float2 RefractBreak(float2 uv, float2 resolution)
{
    if (uBreakParams.w <= 0.001)
        return uv;
    float4 mask = BreakSample(uv, resolution);
    float2 local = (mask.ba - 0.5) * (256.0 / 900.0);
    float2 dir = uSplitLine.zw;
    float2 displacement = float2(local.x * dir.x - local.y * dir.y,
                                 local.x * dir.y + local.y * dir.x);
    displacement.x *= resolution.y / resolution.x;
    return saturate(uv + displacement * uBreakParams.z);
}

float4 PS_NihilityDomain(float2 coords : TEXCOORD0) : COLOR0
{
    float2 uv = RefractBreak(coords, uScreenSize);
    float aspect = uScreenSize.x / uScreenSize.y;
    float2 audienceDelta = coords - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audienceDistance = length(audienceDelta);
    float audience = uAudienceActive > 0.5
        ? 1.0 - smoothstep(uAudienceRadius - 2.0 / uScreenSize.y, uAudienceRadius, audienceDistance) : 1.0;
    float3 original = tex2D(uImage0, coords).rgb;
    float pulse = uAnomalyPulse * audience;

    // Chromatic anomaly pulse during slashes
    float3 src;
    if (pulse > 0.001)
    {
        float shift = (3.5 / uScreenSize.x) * pulse;
        float r = tex2D(uImage0, uv + float2(shift, 0.0)).r;
        float g = tex2D(uImage0, uv).g;
        float b = tex2D(uImage0, uv - float2(shift, 0.0)).b;
        src = float3(r, g, b);
    }
    else
    {
        src = tex2D(uImage0, uv).rgb;
    }

    // Luminance calculation
    float luma = dot(src, float3(0.299, 0.587, 0.114));

    // Clean high-contrast monochrome base
    float contrastLuma = saturate((luma - 0.40) * 1.25 + 0.40);
    bool fallbackGrade = uFallbackGrade > 0.5;
    if (fallbackGrade)
    {
        float shadowWeight = (1.0 - luma) * (1.0 - luma);
        contrastLuma = saturate(luma + 0.24 * sqrt(saturate(luma)) * shadowWeight);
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
    float3 mutedColor = lerp(mono, src * 0.95, 0.42);

    float3 domainGraded = lerp(mutedColor, boostedSrc, preserveMask * 0.98);

    // Neutral domain vignette does not participate in water resonance.
    float2 centerOffset = (uv - 0.5) * 1.25;
    float vignetteStrength = fallbackGrade ? 0.16 : 0.28;
    float vignette = saturate(1.0 - dot(centerOffset, centerOffset) * vignetteStrength);
    domainGraded *= vignette;

    // Wave Masking: Tied directly to the expanding / contracting wave boundary!
    float waveMask = uOpacity;
    float shockwave = 0.0;

    if (uRippleActive > 0.5)
    {
        float2 rDelta = uv - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);

        // 1.0 inside the wave, 0.0 ahead of the wave
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        shockwave = exp(-abs(rDist - uRippleRadius) * 55.0) * 1.6;

        waveMask = saturate(uOpacity * waveEdge);
    }

    float2 split = DomainSplit(coords, uScreenSize);
    waveMask *= split.x;
    // Ahead of wave: 100% normal bright vanilla world (src).
    // Inside wave: 100% graded domain world (domainGraded).
    float3 finalColor = lerp(src, domainGraded * (1.0 - uMaskAmbient), waveMask);

    // Brilliant glowing reflection shockwave line at the wave boundary!
    finalColor += float3(1.0, 0.92, 0.96) * (shockwave * uOpacity);


    // Negative flash on activation
    finalColor = lerp(finalColor, 1.0 - finalColor, uNegativeFlash * 0.88);

    finalColor = lerp(original, finalColor, split.x);
    finalColor += (float3(0.85, 0.04, 0.10) + float3(0.65, 0.55, 0.55)) * split.y * waveMask;
    return float4(lerp(original, finalColor, audience), 1.0);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_NihilityDomain();
    }
}
