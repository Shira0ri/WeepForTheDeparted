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
// Radial striation frequency, inner/outer added radiance, ridge exponent.
float4 uRingDetail;
// Angular drift, directional-noise scale, phase bend, moving highlight strength.
float4 uRingMotion;
float4 uDiskShape;
// Angular speed (radians per shader-time unit), radial shear exponent,
// minimum relative orbital radius, and continuous directional-noise scale.
float4 uDiskOrbit;
// Filament radial frequency, noise-phase bend, ridge exponent, added radiance.
float4 uDiskPlasma;
// Material transition half-width, white-hot filament contribution.
float2 uDiskMaterial;
float3 uCrimson;
float uAccentShare;
float uDiskRedShare;
float2 uDiskOcclusion;
// Mirror compression, depth fade rate, added highlight radiance, ridge exponent.
float4 uWaterSurface;
// Broad horizontal-wave frequency, angular speed, UV amplitude per unit depth.
float3 uWaterUndulation;
// Fine-wave frequency, angular speed, UV amplitude per depth, lateral phase scale.
float4 uWaterRipple;

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    // Reflection line is directly at the middle (equator) of the black hole!
    float horizonY = uCenter.y;
    float2 uv = coords;
    bool isReflection = uv.y > horizonY;

    // Both wave scales vanish at the horizon, keeping the mirrored image joined.
    // Slow, broad displacement carries the heavy water; fine waves bend across x
    // instead of producing mechanically straight, full-width scanlines.
    float waterDepth = max(coords.y - horizonY, 0.0);
    float waterFade = saturate(waterDepth * uWaterSurface.y);
    float broadPhase = waterDepth * uWaterUndulation.x - uTime * uWaterUndulation.y;
    float finePhase = waterDepth * uWaterRipple.x - uTime * uWaterRipple.y
                    + sin(coords.x * uWaterRipple.w + uTime * uWaterUndulation.y);
    // Evaluate derivatives outside the reflection branch. Fade only new detail
    // when its wavelength is unresolved; never fade the underlying reflection.
    float fineResolved = 1.0 - smoothstep(1.0, 3.0, fwidth(finePhase));
    float fineWave = sin(finePhase) * fineResolved;
    float waterRidge = pow(saturate(0.5 + 0.5 * fineWave), uWaterSurface.w)
                     * fineResolved * waterFade;
    if (isReflection)
    {
        uv.y = horizonY - waterDepth * uWaterSurface.x;
        uv.x += waterDepth * (sin(broadPhase) * uWaterUndulation.z
                           + fineWave * uWaterRipple.z * waterFade);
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

    // Fine detail rides inside the ORIGINAL ring envelopes. Only add radiance:
    // no narrowing, dimming, displaced edges, or changes to the broad bloom.
    // Rotated Cartesian direction carries highlights around both arcs without
    // a polar-coordinate seam or synchronized whole-ring brightness pulsing.
    float ringSin = sin(uTime * uRingMotion.x);
    float ringCos = cos(uTime * uRingMotion.x);
    float2 ringFlowUV = float2(direction.x * ringCos - direction.y * ringSin,
                              direction.x * ringSin + direction.y * ringCos) * uRingMotion.y;
    ringFlowUV += float2(dist * 1.55, 0.0);
    float ringFlow = tex2D(uImage0, ringFlowUV).r;
    float innerPhase = edgeDist * uRingDetail.x + ringFlow * uRingMotion.z;
    float outerPhase = outerDist * uRingDetail.x - ringFlow * uRingMotion.z;
    float innerStriation = pow(saturate(0.5 + 0.5 * sin(innerPhase)), uRingDetail.w);
    float outerStriation = pow(saturate(0.5 + 0.5 * sin(outerPhase)), uRingDetail.w);
    // Suppress only unresolved new detail, never the underlying ring light.
    innerStriation *= 1.0 - smoothstep(1.0, 3.0, fwidth(innerPhase));
    outerStriation *= 1.0 - smoothstep(1.0, 3.0, fwidth(outerPhase));
    float movingHighlight = ringFlow * ringFlow * uRingMotion.w;
    innerRim *= 1.0 + innerStriation * uRingDetail.y + movingHighlight;
    outerRing *= 1.0 + outerStriation * uRingDetail.z + movingHighlight;

    // Lensed accretion disk arc looping around the equator
    float2 disk = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                         -delta.x * uDiskShape.y + delta.y * uDiskShape.x);
    float2 diskPlane = float2(disk.x, disk.y * uDiskShape.z);
    float diskDist = length(diskPlane);
    // Advect material around elliptical orbits, with faster inner lanes. Using
    // Cartesian direction avoids the wrap seam of an atan2-based flow texture.
    float relativeRadius = max(diskDist / max(radius * 1.42, 0.0001), uDiskOrbit.z);
    float orbitPhase = uTime * uDiskOrbit.x * pow(relativeRadius, -uDiskOrbit.y);
    float2 orbit = diskPlane / max(diskDist, 0.0001);
    float orbitSin = sin(orbitPhase);
    float orbitCos = cos(orbitPhase);
    float2 flowUV = float2(orbit.x * orbitCos - orbit.y * orbitSin,
                          orbit.x * orbitSin + orbit.y * orbitCos) * uDiskOrbit.w;
    flowUV += float2(diskDist * 2.35, 0.0);
    float swirl = tex2D(uImage0, flowUV).r;
    // Fine luminous ridges sit INSIDE the original broad disk/glare envelopes.
    // Fade unresolved detail instead of letting compressed far-side lanes alias.
    float plasmaPhase = diskDist * uDiskPlasma.x + swirl * uDiskPlasma.y;
    float filament = pow(saturate(0.5 + 0.5 * sin(plasmaPhase)), uDiskPlasma.z);
    filament *= 1.0 - smoothstep(1.0, 3.0, fwidth(plasmaPhase));
    float plasmaGain = 1.0 + filament * uDiskPlasma.w;
    // Back bands disappear behind the void; the tilted near side crosses in front.
    float frontMask = saturate((disk.y + 0.015) * 22.0);
    float diskVisibility = lerp(outsideCore, 1.0, frontMask * uDiskShape.w);
    float accretionArc = (exp(-abs(diskDist - radius * 1.42) * 19.0) * (0.54 + 0.66 * swirl)
                        + exp(-abs(diskDist - radius * 1.88) * 13.5) * (0.28 + 0.42 * noise) * 0.62) * diskVisibility;
    float glareX = abs(disk.x) / max(radius * 2.95, 0.001);
    float glare = exp(-abs(disk.y) * 64.8) * saturate((1.02 - glareX) * 2.15) * diskVisibility;
    // Add detail without narrowing, dimming, or replacing either existing band
    // or the equatorial glare. Their tilt, visibility and occlusion stay intact.
    accretionArc *= plasmaGain;
    glare *= plasmaGain;
    float diskLight = accretionArc + glare;
    // Interweave crimson material with white-hot ridges using the SAME advected
    // density field. At half share, distinguish red/white streams rather than
    // tinting every pixel pink. The share endpoints remain all-white/all-crimson.
    float redFlow = smoothstep(0.5 - uDiskMaterial.x, 0.5 + uDiskMaterial.x, swirl);
    redFlow *= 1.0 - filament * uDiskMaterial.y;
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

    // Fine horizontal ridges redistribute the visible highlight emphasis without
    // cutting holes in the reflection or lowering its existing 0.60 radiance.
    // Dark water stays dark: the extra light is proportional to reflected light
    // squared, so no independent white lines appear inside the black silhouette.
    if (isReflection)
    {
        float reflectedHighlight = max(finalColor.r, max(finalColor.g, finalColor.b));
        finalColor = saturate(finalColor * (1.0 + waterRidge * uWaterSurface.z * reflectedHighlight));
    }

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
