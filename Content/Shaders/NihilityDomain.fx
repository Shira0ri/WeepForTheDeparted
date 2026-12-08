sampler2D uImage0 : register(s0);

float uTime;
float uOpacity;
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

float4 PS_NihilityDomain(float2 coords : TEXCOORD0) : COLOR0
{
    float2 uv = coords;
    float aspect = uScreenSize.x / uScreenSize.y;
    float2 audienceDelta = uv - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audienceDistance = length(audienceDelta);
    float audience = uAudienceActive > 0.5
        ? 1.0 - smoothstep(uAudienceRadius - 2.0 / uScreenSize.y, uAudienceRadius, audienceDistance) : 1.0;
    float3 original = tex2D(uImage0, uv).rgb;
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
        src = original;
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

    // Purple Resonance Wave mask (fast expand on rift open, fast contract on rift collapse)
    float resMask = uPurpleResonance;
    float resShock = 0.0;
    if (uResWaveActive > 0.5)
    {
        float2 resDelta = uv - uResWaveCenter;
        resDelta.x *= aspect;
        float resDist = length(resDelta);
        float resEdge = 1.0 - smoothstep(uResWaveRadius - 0.025, uResWaveRadius + 0.045, resDist);
        float resZeroFade = smoothstep(0.0, 0.08, uResWaveRadius);
        resShock = exp(-abs(resDist - uResWaveRadius) * 48.0) * 1.45 * uPurpleResonance * resZeroFade;
        resMask = saturate(uPurpleResonance * resEdge * resZeroFade);
    }

    // Preserve deep indigo-purple nebula & violet reflections during Purple Resonance without leaking mundane blues
    float indigoDom = min(src.b - src.g * 1.35, (src.r - src.g) * 2.2);
    float resVioletMask = smoothstep(0.03, 0.14, indigoDom) * resMask;
    float totalVioletMask = max(violetMask, resVioletMask);
    preserveMask = saturate(redMask * 1.2 + totalVioletMask);

    // Subtle purple-violet shadow/midtone shift & boosted violet pop during Cross-Rift resonance
    float3 boostedSrc = redBoostedSrc;
    boostedSrc.rb = lerp(boostedSrc.rb, saturate(boostedSrc.rb * 1.18 + float2(0.04, 0.08)), totalVioletMask * resMask);

    float3 mutedColor = lerp(mono, src * 0.95, 0.42);
    float3 purpleMuted = mutedColor * float3(0.95, 0.83, 1.16) + float3(0.032, 0.006, 0.068) * (1.0 - luma * 0.65);
    mutedColor = lerp(mutedColor, purpleMuted, resMask * 0.72);

    float3 domainGraded = lerp(mutedColor, boostedSrc, preserveMask * 0.98);

    // Subtle dark vignette at screen edges (tinted slightly indigo during purple resonance)
    float2 centerOffset = (uv - 0.5) * 1.25;
    float vignetteStrength = fallbackGrade ? 0.16 : 0.28;
    float vignette = saturate(1.0 - dot(centerOffset, centerOffset) * vignetteStrength);
    domainGraded *= vignette;
    domainGraded += float3(0.045, 0.008, 0.095) * (1.0 - vignette) * resMask * 0.65;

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

    // Ahead of wave: 100% normal bright vanilla world (src).
    // Inside wave: 100% graded domain world (domainGraded).
    float3 finalColor = lerp(src, domainGraded * (1.0 - uMaskAmbient), waveMask);

    // Brilliant glowing reflection shockwave line at the wave boundary!
    finalColor += float3(1.0, 0.92, 0.96) * (shockwave * uOpacity);

    // Fast lavender-violet resonance wave crest inside the Domain
    finalColor += float3(0.84, 0.52, 1.24) * (resShock * waveMask * 0.68);

    // Negative flash on activation
    finalColor = lerp(finalColor, 1.0 - finalColor, uNegativeFlash * 0.88);

    return float4(lerp(original, finalColor, audience), 1.0);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_NihilityDomain();
    }
}
