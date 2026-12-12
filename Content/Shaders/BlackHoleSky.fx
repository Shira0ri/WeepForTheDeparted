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
// Band falloff (inner/outer), then their emissive weights.
float4 uDiskBands;
// Orbital speed, radial drift, dark-channel floor, noise contrast threshold.
float4 uDiskFlow;
// Radial filament frequency/floor, equatorial falloff/weight.
float4 uDiskFilaments;
// Mirror compression, lateral ripple amplitude, frequency, speed.
float4 uWaterShape;
// Reflected radiance, depth extinction, waterline radiance, waterline falloff.
float4 uWaterLight;
// Vertical streak frequency, minimum transmission, horizontal scale, drift.
float4 uWaterDetail;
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

    // Sample outside the reflection branch so texture derivatives stay valid.
    // Stretched noise breaks reflected highlights into quiet horizontal fragments.
    float depth = max(coords.y - horizonY, 0.0);
    float waterNoise = tex2D(uImage0, float2(coords.x * uWaterDetail.z,
                            depth * uWaterDetail.x - uTime * uWaterDetail.w)).r;
    float waterTransmission = lerp(uWaterDetail.y, 1.0, smoothstep(0.25, 0.75, waterNoise));
    float reflectionDim = isReflection
        ? uWaterLight.x * exp(-depth * uWaterLight.y) * waterTransmission : 1.0;
    if (isReflection)
    {
        uv.y = horizonY - depth * uWaterShape.x;
        float ripplePhase = depth * uWaterShape.z - uTime * uWaterShape.w;
        float ripple = sin(ripplePhase) + sin(ripplePhase * 1.73 + coords.x * 12.0) * 0.35;
        uv.x += ripple * uWaterShape.y * saturate(depth * 4.0);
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
    // One screen-pixel boundary keeps a narrow rim luminous at different
    // resolutions; a fixed wide feather would erase its high-frequency core.
    float rimPixel = max(fwidth(dist), 1.0 / uResolution.y);
    float outsideCore = smoothstep(0.0, rimPixel, edgeDist);

    // Upward gravitational lensing flare (lensing halo looping over the top, delta.y < 0)
    float upFactor = saturate(-delta.y / (dist + 0.0001));
    float topFlare = upFactor * upFactor * uHorizonShape.w;

    // Dynamic noise texture along the photon ring
    // Cartesian directional noise avoids the polar texture seam at the left rim.
    float2 polarUV = direction * 0.38 + float2(uTime * 0.032, dist * 1.55 - uTime * 0.060);
    float noise = tex2D(uImage0, polarUV).r;

    // A narrow white photon rim carries the silhouette. The angular modulation
    // changes radiance, never the circular boundary or the black interior.
    float ringSharpness = uHorizonShape.y - topFlare * 12.0;
    float innerRim = exp(-max(edgeDist, 0.0) * ringSharpness)
                   * (uRingGlow.x + topFlare * uRingGlow.y) * lerp(0.88, 1.0, noise);

    // Keep atmospheric light close to the rim, subordinate to its white core.
    float wideBloom = exp(-max(edgeDist, 0.0) * uHorizonShape.z)
                    * uRingGlow.z * (0.72 + 0.28 * noise + topFlare);

    // Secondary gravitational lensing outer ring
    float outerDist = dist - (radius + uOuterRing.x + topFlare * uOuterRing.y);
    float outerRing = exp(-(outerDist * outerDist) / uOuterRing.z) * (uRingGlow.w + topFlare * uOuterRing.w);

    // Lensed accretion disk arc looping around the equator
    float2 disk = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                         -delta.x * uDiskShape.y + delta.y * uDiskShape.x);
    float2 diskPlane = float2(disk.x, disk.y * uDiskShape.z);
    float diskDist = length(diskPlane);
    // Rotating Cartesian direction is continuous across the entire orbit: no
    // atan2 seam and no detached moving color spots outside the accretion bands.
    float2 orbit = diskPlane / max(diskDist, 0.0001);
    float orbitSin = sin(uTime * uDiskFlow.x);
    float orbitCos = cos(uTime * uDiskFlow.x);
    float2 flowUV = float2(orbit.x * orbitCos - orbit.y * orbitSin,
                          orbit.x * orbitSin + orbit.y * orbitCos) * 0.38;
    flowUV += float2(diskDist * 1.60, -uTime * uDiskFlow.y);
    float swirl = tex2D(uImage0, flowUV).r;
    float channels = lerp(uDiskFlow.z, 1.0, smoothstep(1.0 - uDiskFlow.w, uDiskFlow.w, swirl));
    float filament = 0.5 + 0.5 * sin(diskDist * uDiskFilaments.x + swirl * 6.2831853 - uTime * uDiskFlow.y);
    float striations = lerp(uDiskFilaments.y, 1.0, filament * filament);
    // Back bands disappear behind the void; the tilted near side crosses in front.
    float frontMask = saturate((disk.y + 0.015) * 22.0);
    float diskVisibility = lerp(outsideCore, 1.0, frontMask * uDiskShape.w);
    float accretionArc = (exp(-abs(diskDist - radius * 1.42) * uDiskBands.x) * uDiskBands.z
                        + exp(-abs(diskDist - radius * 1.88) * uDiskBands.y) * uDiskBands.w)
                        * channels * striations * diskVisibility;
    float glareX = abs(disk.x) / max(radius * 2.95, 0.001);
    float glare = exp(-abs(disk.y) * uDiskFilaments.z) * saturate((1.02 - glareX) * 2.15)
                * uDiskFilaments.w * channels * diskVisibility;
    float diskLight = accretionArc + glare;
    // Crimson and pale material follow the SAME flowing density, instead of
    // washing every band pink or adding independent red flecks. Share endpoints
    // still give an all-white/all-crimson disk; the midpoint exposes the flow mask.
    float redFlow = smoothstep(1.0 - uDiskFlow.w, uDiskFlow.w, swirl);
    float redMix = saturate(uDiskRedShare) * 2.0;
    float redDisk = diskLight * lerp(redFlow * saturate(redMix), 1.0, saturate(redMix - 1.0));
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
    // The waterline is a faint broken glint OUTSIDE the void, not a gray bar
    // slicing through the event horizon. Attenuate radiance before saturation.
    float horizonSeam = isReflection
        ? exp(-depth * uWaterLight.w) * uWaterLight.z * waterTransmission * outsideCore : 0.0;
    float totalLight = (blackHoleGlow + galaxy + nebula) * reflectionDim + horizonSeam;

    float3 baseVoid = uFallbackGrade > 0.5 ? float3(0.040, 0.028, 0.037) : float3(0.012, 0.012, 0.016);
    // Resolve the distant sky and photon-ring layers before the foreground disk.
    float accentLight = nebula * uAccentShare * reflectionDim;
    float whiteLight = max(totalLight - accentLight, 0.0);
    float3 finalColor = baseVoid * outsideCore * (isReflection ? uWaterLight.x : 1.0)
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
        purpleSky *= reflectionDim;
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
