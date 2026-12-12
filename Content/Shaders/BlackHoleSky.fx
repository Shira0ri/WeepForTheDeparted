sampler2D uImage0 : register(s0);

float uTime;
float2 uResolution;
float2 uCenter;
float uOpacity;
float2 uRippleCenter;
float uRippleRadius;
float uRippleActive;
float uFallbackGrade;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;

// Temporary Cross-Rift Purple Domain Resonance + fast wave mask
float uPurpleResonance;
float2 uResWaveCenter;
float uResWaveRadius;
float uResWaveActive;

// Authored shape/palette values are supplied by NihilityDomainVisualTuning.
float4 uHorizonShape;
float4 uRingGlow;
float4 uOuterRing;
float4 uDiskShape;
float3 uCrimson;
float uAccentShare;
float uDiskRedShare;
float2 uDiskOcclusion;

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    // Reflection line is directly at the middle (equator) of the black hole!
    float horizonY = uCenter.y;
    float2 uv = coords;
    bool isReflection = uv.y > horizonY;

    // Reflective floor below the horizon line with water ripples
    if (isReflection)
    {
        float depth = uv.y - horizonY;
        uv.y = horizonY - depth * 0.90;
        uv.x += sin(depth * 80.0 - uTime * 2.5) * 0.007 * depth * 8.0;
    }

    // Aspect-correct vector from black hole center
    float aspect = uResolution.x / uResolution.y;
    float2 delta = uv - uCenter;
    delta.x *= aspect;

    float dist = length(delta);
    float2 direction = delta / max(dist, 0.0001);

    // Balanced black hole with subtle upward lensing flare
    float radius = uHorizonShape.x;
    float edgeDist = dist - radius;
    float outsideCore = smoothstep(0.0, 0.006, edgeDist);

    // Upward gravitational lensing flare (lensing halo looping over the top, delta.y < 0)
    float upFactor = saturate(-delta.y / (dist + 0.0001));
    float topFlare = upFactor * upFactor * uHorizonShape.w;

    // Dynamic noise texture along the photon ring
    // Cartesian directional noise avoids the polar texture seam at the left rim.
    float2 polarUV = direction * 0.38 + float2(uTime * 0.032, dist * 1.55 - uTime * 0.060);
    float noise = tex2D(uImage0, polarUV).r;

    // Intense, crisp white photon ring around the entire horizon
    float ringSharpness = uHorizonShape.y - topFlare * 12.0;
    float innerRim = exp(-max(edgeDist, 0.0) * ringSharpness) * (uRingGlow.x + topFlare * uRingGlow.y);

    // Soft atmospheric bloom
    float wideBloom = exp(-max(edgeDist, 0.0) * uHorizonShape.z) * (uRingGlow.z + 0.24 * noise + topFlare * 0.36);

    // Secondary gravitational lensing outer ring
    float outerDist = dist - (radius + uOuterRing.x + topFlare * uOuterRing.y);
    float outerRing = exp(-(outerDist * outerDist) / uOuterRing.z) * (uRingGlow.w + topFlare * uOuterRing.w);

    // Lensed accretion disk arc looping around the equator
    float2 disk = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                         -delta.x * uDiskShape.y + delta.y * uDiskShape.x);
    float diskDist = length(float2(disk.x, disk.y * uDiskShape.z));
    float swirl = tex2D(uImage0, float2(disk.x * 1.60 + uTime * 0.22, diskDist * 2.35 - uTime * 0.18)).r;
    // Back bands disappear behind the void; the tilted near side crosses in front.
    float frontMask = saturate((disk.y + 0.015) * 22.0);
    float diskVisibility = lerp(outsideCore, 1.0, frontMask * uDiskShape.w);
    float accretionArc = (exp(-abs(diskDist - radius * 1.42) * 19.0) * (0.54 + 0.66 * swirl)
                        + exp(-abs(diskDist - radius * 1.88) * 13.5) * (0.28 + 0.42 * noise) * 0.62) * diskVisibility;
    float glareX = abs(disk.x) / max(radius * 2.95, 0.001);
    float glare = exp(-abs(disk.y) * 64.8) * saturate((1.02 - glareX) * 2.15) * diskVisibility;
    // Disk tint is independent of the restrained scenery accents. At full share,
    // both bands and their equatorial glare are crimson; photon-ring light stays white.
    float redWisp = smoothstep(1.0 - uAccentShare, 1.0, swirl) * accretionArc;
    float redDisk = lerp(redWisp, accretionArc + glare, saturate(uDiskRedShare));
    float diskLight = accretionArc + glare;
    float diskCoverage = smoothstep(uDiskOcclusion.x, uDiskOcclusion.y, diskLight);
    float blackHoleGlow = (innerRim + wideBloom + outerRing) * outsideCore;

    // Background Spiral Galaxy dust wisps
    float2 gDelta = uv - float2(0.28, 0.28);
    gDelta.x *= aspect;
    float gDist = length(gDelta);
    float galaxy = exp(-gDist * 3.2) * 0.14 * outsideCore;

    // Secondary distant dwarf nebula
    float2 nDelta = uv - float2(0.85, 0.20);
    nDelta.x *= aspect;
    float nDist = length(nDelta);
    float nebula = exp(-nDist * 4.5) * 0.08 * outsideCore;

    // Composite total background lighting (stars are rendered persistently via DomainStarSystem to eliminate grid popping)
    float totalLight = blackHoleGlow + galaxy + nebula;
    float horizonSeam = isReflection ? exp(-abs(coords.y - horizonY) * 70.0) * 0.40 : 0.0;

    // Dark reflective water floor adjustments
    if (isReflection)
    {
        totalLight *= 0.60;
        totalLight += horizonSeam;
    }

    float3 baseVoid = uFallbackGrade > 0.5 ? float3(0.040, 0.028, 0.037) : float3(0.012, 0.012, 0.016);
    // Resolve the distant sky and photon-ring layers before the foreground disk.
    float reflectionDim = isReflection ? 0.60 : 1.0;
    float accentLight = nebula * uAccentShare * reflectionDim;
    float whiteLight = max(totalLight - accentLight, 0.0);
    float3 finalColor = baseVoid * outsideCore
                      + float3(whiteLight, whiteLight, whiteLight)
                      + uCrimson * accentLight;
    finalColor = saturate(finalColor);

    // Temporary Purple Domain Resonance (Cross-Rift active inside Domain)
    float resMask = isReflection ? uPurpleResonance : 0.0;
    float resShock = 0.0;
    if (uResWaveActive > 0.5)
    {
        float2 resDelta = coords - uResWaveCenter;
        resDelta.x *= aspect;
        float resDist = length(resDelta);
        float resEdge = 1.0 - smoothstep(uResWaveRadius - 0.025, uResWaveRadius + 0.045, resDist);
        float resZeroFade = smoothstep(0.0, 0.08, uResWaveRadius);
        resShock = exp(-abs(resDist - uResWaveRadius) * 46.0) * 1.55 * resMask * resZeroFade;
        resMask = saturate(resMask * resEdge * resZeroFade);
    }

    // Pure recolor of existing Domain features into Octobolt violet-lavender (no added smoke/clouds)
    float3 colDeep   = float3(0.36, 0.06, 0.88);
    float3 colBright = float3(0.90, 0.28, 1.72);
    float3 colHot    = float3(1.22, 1.04, 1.42);
    float3 purpleBase = uFallbackGrade > 0.5 ? float3(0.032, 0.014, 0.056) : float3(0.012, 0.005, 0.024);

    float3 purpleSky = purpleBase
                     + colDeep * (wideBloom * 0.72 + (galaxy + nebula) * 1.15)
                     + colBright * (wideBloom * 0.42 + outerRing * 0.92)
                     + colHot * (innerRim * 1.00 + outerRing * 0.28);

    if (isReflection)
    {
        purpleSky *= 0.60;
        purpleSky += (colBright * 0.65 + colHot * 0.35) * horizonSeam;
    }

    purpleSky *= outsideCore;
    finalColor = lerp(finalColor, saturate(purpleSky), resMask);
    finalColor += float3(0.86, 0.52, 1.28) * resShock;

    // Soft disk edges transmit the background, but dense bands occlude even the
    // white-hot ring. Clamp the background first so HDR bloom cannot burn through.
    float whiteDisk = max(diskLight - redDisk, 0.0);
    float3 diskColor = (float3(whiteDisk, whiteDisk, whiteDisk) + uCrimson * redDisk) * reflectionDim;
    float3 purpleDisk = (colBright * accretionArc * 0.98 + colHot * glare) * reflectionDim;
    diskColor = lerp(diskColor, purpleDisk, resMask);
    finalColor = saturate(saturate(finalColor) * (1.0 - diskCoverage) + diskColor);

    float finalAlpha = uOpacity;

    // Expanding Reflection Wave Masking:
    // When the blade is drawn, the wave expands outward from the player's position.
    // Inside the wave: mundane tiles/walls are darkened and replaced by the domain background!
    // Ahead of the wave: transparent, showing normal world.
    // At the wave boundary: brilliant glowing water reflection shockwave!
    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);

        // Wave edge: 1.0 inside the wave, 0.0 ahead of the wave
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        float shockwave = exp(-abs(rDist - uRippleRadius) * 50.0) * 1.8;

        finalAlpha = saturate(finalAlpha * waveEdge + shockwave * 0.9);
        finalColor = (finalColor * waveEdge + float3(1.0, 0.94, 0.98) * shockwave);
    }

    if (uAudienceActive > 0.5)
    {
        float2 audienceDelta = coords - uAudienceCenter;
        audienceDelta.x *= aspect;
        finalAlpha *= 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius, length(audienceDelta));
    }
    return float4(finalColor * finalAlpha, finalAlpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
