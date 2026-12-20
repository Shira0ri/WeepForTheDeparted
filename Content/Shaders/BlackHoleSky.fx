sampler2D uImage0 : register(s0);
sampler2D uBreakMask : register(s1);

float uTime;
float2 uResolution;
float2 uCenter;
float uHorizonY;
float uOpacity;
float4 uSplitLine;
float2 uSplitParams;
float4 uBreakParams;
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

// Authored shape/palette values supplied by NihilityDomainVisualTuning.
float4 uHorizonShape;
float4 uDiskShape;
float3 uCrimson;
float uAccentShare;
float2 uDiskOcclusion;
// Mirror compression, depth fade rate, added highlight radiance, ridge exponent.
float4 uWaterSurface;
// Broad horizontal-wave frequency, angular speed, UV amplitude per unit depth.
float3 uWaterUndulation;
// Fine-wave frequency, angular speed, UV amplitude per depth, lateral phase scale.
float4 uWaterRipple;
// 0 = full background/over-tiles pass; >0 = foreground water pass over tiles below horizonY.
float uForegroundWaterAlpha;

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

// Polynomial smooth-min for seamless concave shoulder fillets on the Omega-arch.
float SMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

// Soft-shoulder HDR tone curve: keeps low-energy optical bloom lush and visible
// while letting incandescent cores (>2.0) burn cleanly to pure 1.0 white.
float3 HdrToDisplay(float3 hdr)
{
    return saturate(hdr / (1.0 + hdr * 0.42));
}

// Axis-angle rotation for 3D curved-ray accretion disk orientation.
float3 Rotate3D(float3 v, float3 axis, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

// Fractional-res 3D curved-ray raymarched black hole + volumetric 3D accretion torus + water reflection.
float4 RaymarchSkyPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float t = uTime * 0.3333;
    float horizonY = uHorizonY;
    float2 uv = RefractBreak(coords, uResolution);
    bool isReflection = uv.y > horizonY;

    float waterDepth = max(coords.y - horizonY, 0.0);
    float waterFade = saturate(waterDepth * uWaterSurface.y);
    float broadPhase = waterDepth * uWaterUndulation.x - uTime * uWaterUndulation.y;
    float finePhase = waterDepth * uWaterRipple.x - uTime * uWaterRipple.y
                    + sin(coords.x * uWaterRipple.w + uTime * uWaterUndulation.y);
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

    float aspect = uResolution.x / uResolution.y;
    float2 delta = uv - uCenter;
    delta.x *= aspect;
    float R = max(uHorizonShape.x, 0.001);

    // Roll into the authored disk plane (~8 deg tilt) before 3D pitch tilt.
    float2 d2 = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                      -delta.x * uDiskShape.y + delta.y * uDiskShape.x);
    float2 rayXY = d2 / R;

    float resMask = isReflection ? uPurpleResonance : 0.0;
    float3 colCore = lerp(float3(1.00, 0.91, 0.92), float3(0.96, 0.92, 1.00), resMask);
    float3 colGlow = lerp(uCrimson * 1.55 + float3(0.10, 0.04, 0.02), float3(0.68, 0.20, 1.50), resMask);
    float3 colDeep = lerp(uCrimson * 0.58 + float3(0.03, 0.01, 0.005), float3(0.24, 0.05, 0.68), resMask);
    float3 baseVoid = uFallbackGrade > 0.5 ? float3(0.022, 0.012, 0.016) : float3(0.006, 0.004, 0.005);

    // 3D curved-ray march with Rodrigues pitch tilt & ray-start jitter.
    float3 tiltAxis = float3(1.0, 0.0, 0.0);
    float pitch = 0.22;
    float3 p = Rotate3D(float3(rayXY, -5.2), tiltAxis, pitch);
    float3 dir = Rotate3D(float3(0.0, 0.0, 1.0), tiltAxis, pitch);
    float jitter = frac(sin(dot(float3(uv, t), float3(12.9898, 78.233, 51.9852))) * 43758.5453);
    p += dir * (jitter * 0.34);

    float captured = 0.0;
    float3 emission = 0.0;
    [loop] for (int i = 0; i < 20; i++)
    {
        float r = max(length(p), 0.001);
        captured = max(captured, 1.0 - smoothstep(0.92, 1.06, r));
        float3 pull = -p / r * min(1.38 / (r * r), 0.16) * (1.0 - captured);
        p += pull + dir * (0.42 * (1.0 - captured));

        // Flattened volumetric 3D accretion torus with swirling plasma filaments.
        float3 q = p / float3(1.0, 0.17, 1.0);
        float radial = length(q.xz);
        float torus = length(float2(radial - 2.25, q.y)) - 0.85;
        float density = saturate(-torus * 1.65) * (1.0 - captured);
        float azim = atan2(q.x, q.z);
        float n = tex2Dlod(uImage0, float4(azim * 0.32 - t * 0.22, radial * 0.35 + q.y * 0.2, 0.0, 0.0)).r;
        float doppler = 0.78 + 0.32 * saturate(-q.x / max(radial, 0.01) * 0.5 + 0.5);
        float coreHot = pow(saturate(density * (0.65 + 0.75 * n)), 2.2);
        emission += (colDeep * 0.55 + colGlow * (0.95 + 0.65 * n) + colCore * coreHot * 1.15)
                  * density * doppler * 0.16;
    }

    float outsideCore = 1.0 - captured;
    float atmoHaze = exp(-length(float2(d2.x * 0.42, d2.y * 1.05)) / (R * 1.55)) * 0.32 * outsideCore;
    float3 hdr = baseVoid * outsideCore + emission + colDeep * atmoHaze;

    if (isReflection)
    {
        hdr *= 0.58;
        hdr += float3(0.35, 0.015, 0.025) * waterRidge * saturate(uBreakParams.x + uBreakParams.y);
        float reflectedHighlight = max(hdr.r, max(hdr.g, hdr.b));
        hdr *= 1.0 + waterRidge * uWaterSurface.z * saturate(reflectedHighlight * 1.25);
    }

    float3 finalColor = HdrToDisplay(hdr);
    float finalAlpha = uOpacity;

    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, length(rDelta));
        finalAlpha *= waveEdge;
        finalColor *= waveEdge;
    }
    if (uAudienceActive > 0.5)
    {
        float2 audienceDelta = coords - uAudienceCenter;
        audienceDelta.x *= aspect;
        finalAlpha *= 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius, length(audienceDelta));
    }
    finalAlpha *= DomainSplit(coords, uResolution).x;
    return float4(finalColor * finalAlpha, finalAlpha);
}

// Full-resolution crisp 1px photon ring, waterline seam, and ripple shockwave accents.
float4 AccentsSkyPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float horizonY = uHorizonY;
    bool isReflection = coords.y > horizonY;
    float aspect = uResolution.x / uResolution.y;

    float2 uv = RefractBreak(coords, uResolution);
    if (isReflection)
        uv.y = horizonY - (coords.y - horizonY) * uWaterSurface.x;

    float2 delta = uv - uCenter;
    delta.x *= aspect;
    float dist = length(delta);
    float R = max(uHorizonShape.x, 0.001);
    float2 d = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                     -delta.x * uDiskShape.y + delta.y * uDiskShape.x);
    float edgeDist = dist - R;
    float outsideCore = smoothstep(-0.001, 0.0035, edgeDist);

    float3 colCore = float3(1.00, 0.91, 0.92);
    float3 colSilver = float3(0.98, 0.62, 0.66);

    // Razor-thin full-res 1px photon ring hugging the exact shadow perimeter.
    float photonDist = abs(edgeDist - R * 0.006);
    float photonCore = exp(-photonDist / (R * 0.0075)) * 1.95;
    float photonHalo = exp(-photonDist / (R * 0.032)) * 0.30;
    float photonWeight = lerp(0.50, 1.0, smoothstep(0.15, -0.35, d.y / R));
    float3 hdr = (colCore * photonCore + colSilver * photonHalo) * photonWeight * outsideCore;
    if (isReflection)
        hdr *= 0.58;

    // Crisp waterline seam gleam at horizonY.
    float horizonSeam = exp(-abs(coords.y - horizonY) * 85.0) * 0.48;
    hdr += colCore * horizonSeam;

    float mask = uOpacity;
    float shockwave = 0.0;
    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        shockwave = exp(-abs(rDist - uRippleRadius) * 50.0) * 1.8;
        mask *= waveEdge;
    }
    if (uAudienceActive > 0.5)
    {
        float2 audienceDelta = coords - uAudienceCenter;
        audienceDelta.x *= aspect;
        float aud = 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius, length(audienceDelta));
        mask *= aud;
        shockwave *= aud;
    }

    float3 col = HdrToDisplay(hdr) * mask + float3(1.0, 0.94, 0.98) * (shockwave * uOpacity);
    col *= DomainSplit(coords, uResolution).x;
    float alpha = saturate(max(max(col.r, col.g), col.b));
    return float4(col, alpha);
}

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    // Real-time seconds (NihilityDomainRender supplies Main.timeForVisualEffects * 0.05 = 3.0/sec).
    float t = uTime * 0.3333;

    // Waterline sits below the lifted 360-degree black hole so both the sweeping tilted
    // accretion disk and the delicate lower crescent reflect cleanly in the obsidian floor.
    float horizonY = uHorizonY;
    float2 uv = RefractBreak(coords, uResolution);
    bool isReflection = uv.y > horizonY;

    // Both wave scales vanish at the horizon, keeping the mirrored image joined.
    float waterDepth = max(coords.y - horizonY, 0.0);
    float waterFade = saturate(waterDepth * uWaterSurface.y);
    float broadPhase = waterDepth * uWaterUndulation.x - uTime * uWaterUndulation.y;
    float finePhase = waterDepth * uWaterRipple.x - uTime * uWaterRipple.y
                    + sin(coords.x * uWaterRipple.w + uTime * uWaterUndulation.y);
    // Evaluate derivatives outside the reflection branch for ps_3_0 / MojoShader safety.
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

    // Aspect-correct vector from the lifted black hole center.
    float aspect = uResolution.x / uResolution.y;
    float2 delta = uv - uCenter;
    delta.x *= aspect;

    float dist = length(delta);
    float R = uHorizonShape.x;

    // Subtle ~7.5-8 deg counterclockwise disk tilt (slopes gently upward left-to-right).
    float2 d = float2(delta.x * uDiskShape.x + delta.y * uDiskShape.y,
                     -delta.x * uDiskShape.y + delta.y * uDiskShape.x);

    // Pure black event horizon shadow.
    float edgeDist = dist - R;
    float outsideCore = smoothstep(-0.001, 0.0035, edgeDist);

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

    // Linear HDR palette: crimson-kissed incandescent core that burns pure white at peak HDR
    // while rolling naturally into vivid crimson (or electric-violet during resonance).
    float3 colCore = lerp(float3(1.00, 0.91, 0.92), float3(0.96, 0.92, 1.00), resMask);
    float3 colSilver = lerp(float3(0.98, 0.62, 0.66), float3(0.84, 0.68, 1.00), resMask);
    float3 colGlow = lerp(uCrimson * 1.55 + float3(0.10, 0.04, 0.02), float3(0.68, 0.20, 1.50), resMask);
    float3 colDeep = lerp(uCrimson * 0.58 + float3(0.03, 0.01, 0.005), float3(0.24, 0.05, 0.68), resMask);
    float3 baseVoidCrimson = uFallbackGrade > 0.5 ? float3(0.022, 0.012, 0.016) : float3(0.006, 0.004, 0.005);
    float3 baseVoidPurple = uFallbackGrade > 0.5 ? float3(0.020, 0.009, 0.036) : float3(0.005, 0.003, 0.010);
    float3 baseVoid = lerp(baseVoidCrimson, baseVoidPurple, resMask);

    float3 hdr = baseVoid * outsideCore;

    // 1) Razor-thin 1px inner photon ring hugging the exact shadow perimeter.
    float photonDist = abs(edgeDist - R * 0.006);
    float photonCore = exp(-photonDist / (R * 0.0075)) * 1.95;
    float photonHalo = exp(-photonDist / (R * 0.034)) * 0.34;
    float photonWeight = lerp(0.50, 1.0, smoothstep(0.15, -0.35, d.y / R));
    hdr += (colCore * photonCore + colSilver * photonHalo) * photonWeight * outsideCore;

    // 2) Continuous Omega-curve upper lensed arch (smin of semicircle + horizontal disk).
    //    Back half of disk bent over the top: flows RIGHT -> LEFT (opposite front disk).
    float archR = R * 1.38;
    float omegaSdf = SMin(dist - archR, -d.y - R * 0.02, R * 0.42);
    float omegaDist = abs(omegaSdf);
    float upperVis = smoothstep(R * 0.16, -R * 0.02, d.y) * smoothstep(R * 3.6, R * 1.5, abs(d.x));

    // Seam-free arc coordinate: 0 on left, PI/2 at top, PI on right.
    float archAngle = atan2(max(-d.y, 0.0), -d.x);
    float arcCoord = archAngle * 1.45 + (d.x / R) * 0.60;

    // Two-speed silky tangential light surges racing smoothly RIGHT -> LEFT along the arch.
    float flowSlow = tex2D(uImage0, float2(arcCoord * 0.65 + t * 0.36, omegaSdf / R * 0.45)).r;
    float flowFast = tex2D(uImage0, float2(arcCoord * 1.15 + t * 0.68, omegaSdf / R * 0.60 + 0.37)).r;
    float surgeWave = pow(saturate(0.5 + 0.5 * sin(arcCoord * 2.6 + t * 2.20 + flowSlow * 1.6)), 3.0);
    float microStreak = pow(saturate(0.5 + 0.5 * sin(arcCoord * 5.8 + t * 3.80 + flowFast * 1.8)), 4.0);

    // Sleek razor-thin companion hairline hugging closely outside the main arch (zero radial wobble).
    float companionDist = abs(omegaSdf - R * 0.038);
    float companionCore = exp(-companionDist / (R * 0.0075)) * (0.28 + 0.90 * flowFast + 0.80 * microStreak);

    // 3-lobe optical exponential bloom: white-hot core infused with rich crimson body & wide bloom.
    float coreMod = 0.78 + 0.44 * flowSlow + 0.72 * surgeWave;
    float haloMod = 0.62 + 0.55 * flowFast + 0.68 * surgeWave;
    float archCore = (exp(-omegaDist / (R * 0.012)) * 2.10 * coreMod + companionCore * 0.85) * upperVis;
    float archMid = exp(-omegaDist / (R * 0.036)) * (0.48 + 0.52 * surgeWave + 0.34 * microStreak) * upperVis;
    float archTight = exp(-omegaDist / (R * 0.092)) * 0.95 * haloMod * upperVis;
    float archWide = exp(-omegaDist / (R * 0.30)) * (0.32 + 0.20 * flowSlow) * upperVis;

    // Keep event horizon pitch-black; let soft bloom gently kiss the wide dark gap.
    float gapAtten = lerp(0.28, 1.0, smoothstep(R * 1.02, R * 1.24, dist));
    hdr += (colCore * archCore + colGlow * (archCore * 0.35 + archMid * 0.85 + archTight) + colSilver * (archMid * 0.40) + colDeep * archWide)
         * outsideCore * gapAtten;

    // 3) Lower lensed crescent arc + faint concentric inner hairline.
    //    Underside of far disk bent beneath shadow: also flows RIGHT -> LEFT (clockwise along bottom).
    float lowerR = R * 1.30;
    float lowerDist = abs(dist - lowerR);
    float bottomFocus = pow(saturate(d.y / max(dist, 0.0001)), 4.2);
    float lowerAngle = atan2(max(d.y, 0.0), -d.x);
    float lowerFlow = tex2D(uImage0, float2(lowerAngle * 0.36 + t * 0.24, lowerDist / R * 0.30 + 0.71)).r;
    float lowerSurge = pow(saturate(0.5 + 0.5 * sin(lowerAngle * 4.2 + t * 2.85 + lowerFlow * 2.0)), 3.0);
    float lowerMod = 0.55 + 0.55 * lowerFlow + 0.85 * lowerSurge;
    float lowerCore = exp(-lowerDist / (R * 0.012)) * 1.35 * lowerMod * bottomFocus;
    float lowerGlow = exp(-lowerDist / (R * 0.055)) * 0.62 * (0.62 + 0.58 * lowerSurge) * bottomFocus;
    float lowerHair = exp(-abs(dist - (lowerR - R * 0.055)) / (R * 0.006)) * 0.42 * lowerMod * bottomFocus;
    hdr += (colCore * (lowerCore + lowerHair) + colGlow * lowerGlow) * outsideCore;

    // 4) Silky velocity-sheared accretion disk: flows LEFT -> RIGHT across the front of the shadow.
    float frontMask = smoothstep(-R * 0.05, R * 0.14, d.y);
    float diskVis = lerp(outsideCore, 1.0, frontMask);

    // High-frequency horizontal velocity streaks (prevents large blotchy clouds from NoiseSoft01).
    float shearX = d.x / R * 0.38 - t * 0.14;
    float shearY = d.y / R * 8.5;
    float streakA = tex2D(uImage0, float2(shearX * 1.25, shearY + sin(d.x / R * 1.8) * 0.18)).r;
    float streakB = tex2D(uImage0, float2(shearX * 2.40 - t * 0.18, shearY * 1.85 + 0.41)).r;
    float fineThread = pow(saturate(0.5 + 0.5 * sin(d.y / R * 58.0 + streakA * 4.2)), 2.2);
    float darkLanes = lerp(0.18, 1.0, smoothstep(0.24, 0.68, streakB));

    float diskYEnv = exp(-abs(d.y - R * 0.07) / (R * 0.24));
    float diskXEnv = smoothstep(R * 4.2, R * 0.9, abs(d.x));
    // Open up slightly beneath the center so the lower shadow & bottom crescent remain crisp.
    float beneathFade = 1.0 - 0.58 * smoothstep(R * 0.18, R * 0.65, d.y) * smoothstep(R * 1.4, 0.0, abs(d.x));
    float wispySheet = diskYEnv * diskXEnv * beneathFade * (0.26 + 0.68 * streakA + 0.48 * fineThread) * darkLanes * diskVis;

    // Incandescent front-crossing band + fast foreground luminous streaks sweeping LEFT -> RIGHT.
    float frontBandY = exp(-abs(d.y - R * 0.01) / (R * 0.036));
    float frontBandX = smoothstep(R * 3.4, R * 0.6, abs(d.x));
    float fastStreak = pow(saturate(0.5 + 0.5 * sin(d.x / R * 6.5 - t * 3.2 + streakA * 3.0)), 4.0)
                     * exp(-abs(d.y - R * 0.02) / (R * 0.025))
                     * smoothstep(R * 2.3, R * 0.2, abs(d.x)) * frontMask;
    float frontCore = (frontBandY * frontBandX * (1.05 + 0.45 * streakA) + fastStreak * 0.95) * diskVis;

    // Luminous shoulder hotspots where the Omega fillets merge into the horizontal disk.
    float2 shL = d - float2(-R * 1.65, R * 0.01);
    float2 shR = d - float2( R * 1.65, R * 0.01);
    float shSpot = (exp(-length(shL * float2(0.55, 2.2)) / (R * 0.28))
                  + exp(-length(shR * float2(0.55, 2.2)) / (R * 0.28))) * 1.35;

    // Rich crimson plasma body laced with razor-thin white-hot threads & crimson-infused front core.
    float whiteStream = saturate(fineThread * 0.48 + smoothstep(0.58, 0.84, streakA) * 0.36);
    float3 wispyCol = lerp(colDeep * 1.15 + colGlow * 0.95, colCore * 0.95, whiteStream * 0.42);
    float3 diskHdr = wispyCol * (wispySheet * 1.12)
                   + colGlow * (frontCore * 1.30 + shSpot * 1.15)
                   + colCore * (frontCore * 1.05 + shSpot * 0.72 + fastStreak * 0.95);

    // Only occlude background/void behind the front disk — NEVER cut a dark notch out of the
    // arch's own optical bloom at the left/right shoulders!
    float diskOcclude = smoothstep(uDiskOcclusion.x * 2.4, uDiskOcclusion.y * 1.8, wispySheet + frontCore * 0.7) * frontMask;
    float shadowOcclude = diskOcclude * (1.0 - outsideCore * 0.92);
    hdr = hdr * (1.0 - shadowOcclude * 0.85) + diskHdr;

    // Soft ambient atmospheric haze radiating from disk & shoulders (pitch-black inside shadow).
    float atmoHaze = exp(-length(float2(d.x * 0.42, d.y * 1.05)) / (R * 1.45)) * 0.34 * outsideCore;
    hdr += colDeep * atmoHaze;

    // Distant background spiral galaxy & dwarf nebula wisps (stars rendered via DomainStarSystem).
    float2 gDelta = uv - float2(0.22, 0.22);
    gDelta.x *= aspect;
    float galaxy = exp(-length(gDelta) * 3.4) * 0.07 * outsideCore;
    float2 nDelta = uv - float2(0.88, 0.16);
    nDelta.x *= aspect;
    float nebula = exp(-length(nDelta) * 4.8) * 0.05 * outsideCore;
    hdr += colSilver * galaxy + lerp(colSilver, colGlow, uAccentShare) * nebula;

    // Obsidian water reflection attenuation, crisp horizon seam & highlight-scaled ripples.
    if (isReflection)
    {
        hdr *= 0.58;
        float horizonSeam = exp(-abs(coords.y - horizonY) * 85.0) * 0.42;
        hdr += colCore * horizonSeam;
        float reflectedHighlight = max(hdr.r, max(hdr.g, hdr.b));
        hdr *= 1.0 + waterRidge * uWaterSurface.z * saturate(reflectedHighlight * 1.25);
    }

    hdr += float3(0.86, 0.52, 1.28) * resShock;
    float3 finalColor = HdrToDisplay(hdr);
    float finalAlpha = uOpacity;

    // Expanding Reflection Wave Masking (when the blade is drawn / Domain opens or closes).
    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);

        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        float shockwave = exp(-abs(rDist - uRippleRadius) * 50.0) * 1.8;

        finalAlpha = saturate(finalAlpha * waveEdge + shockwave * 0.9);
        finalColor = saturate(finalColor * waveEdge + float3(1.0, 0.94, 0.98) * shockwave);
    }

    if (uAudienceActive > 0.5)
    {
        float2 audienceDelta = coords - uAudienceCenter;
        audienceDelta.x *= aspect;
        finalAlpha *= 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius, length(audienceDelta));
    }

    if (uForegroundWaterAlpha > 0.0)
    {
        // Foreground water plane over tiles: translucent obsidian mirror below horizonY,
        // crisp glowing waterline seam at horizonY, and transparent above it.
        float seamGlow = exp(-abs(coords.y - horizonY) * 85.0) * 0.42;
        if (isReflection)
        {
            finalAlpha *= saturate(uForegroundWaterAlpha + seamGlow);
        }
        else
        {
            finalColor = HdrToDisplay(colCore * seamGlow);
            finalAlpha *= seamGlow;
        }
    }

    finalAlpha *= DomainSplit(coords, uResolution).x;
    return float4(finalColor * finalAlpha, finalAlpha);
}

// The raymarch target already contains the reflection and its opacity/masks.
// Composite its premultiplied pixels below the horizon; draw the seam at full resolution.
float4 ForegroundWaterPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 ray = tex2D(uImage0, coords);
    float below = step(uHorizonY, coords.y);
    float seamGlow = exp(-abs(coords.y - uHorizonY) * 85.0) * 0.42;
    float aspect = uResolution.x / uResolution.y;
    float2 rippleDelta = coords - uRippleCenter;
    rippleDelta.x *= aspect;
    float ripple = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, length(rippleDelta));
    float2 audienceDelta = coords - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audience = 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius, length(audienceDelta));
    float mask = uOpacity * lerp(1.0, ripple, step(0.5, uRippleActive))
                          * lerp(1.0, audience, step(0.5, uAudienceActive));
    float seamAlpha = seamGlow * mask;
    float waterWeight = below * saturate(uForegroundWaterAlpha + seamGlow);
    float4 water = ray * waterWeight;
    float3 seamColor = HdrToDisplay(float3(1.0, 0.91, 0.92)) * seamAlpha;
    return float4(water.rgb * (1.0 - seamAlpha) + seamColor,
                  water.a * (1.0 - seamAlpha) + seamAlpha) * DomainSplit(coords, uResolution).x;
}

technique ForegroundWaterTech
{
    pass P0
    {
        PixelShader = compile ps_3_0 ForegroundWaterPS();
    }
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

technique RaymarchTech
{
    pass P0
    {
        PixelShader = compile ps_3_0 RaymarchSkyPS();
    }
}

technique AccentsTech
{
    pass P0
    {
        PixelShader = compile ps_3_0 AccentsSkyPS();
    }
}
