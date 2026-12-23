sampler2D uImage0 : register(s0);
sampler2D uBreakMask : register(s1);
sampler2D uCapillary : register(s2);
sampler2D uWake : register(s3);
float uWakeActive;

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
// Active foot/slash/unsheath water impulses: xy = screen UV, z = radius (screen heights), w = amplitude.
float4 uFootRipple0;
float4 uFootRipple1;
float4 uFootRipple2;
float4 uFootRipple3;

float2 EvalFootRipple(float2 coords, float aspect, float4 impulse)
{
    if (impulse.w <= 0.001)
        return float2(0.0, 0.0);
    float2 d = coords - impulse.xy;
    d.x *= aspect;
    // Squash vertically to match perspective horizontal water plane
    d.y *= 2.4;
    float dist = length(d);
    float ringDist = dist - impulse.z;
    float env = exp(-abs(ringDist) * 32.0) * impulse.w;
    float wave = sin(ringDist * 95.0) * env;
    float dirX = d.x / max(dist, 0.001);
    return float2(wave * dirX, abs(wave));
}

float2 EvalFootRipples(float2 coords, float aspect)
{
    return EvalFootRipple(coords, aspect, uFootRipple0)
         + EvalFootRipple(coords, aspect, uFootRipple1)
         + EvalFootRipple(coords, aspect, uFootRipple2)
         + EvalFootRipple(coords, aspect, uFootRipple3);
}

// Both water composites use identical screen-space field coordinates and optical response.
// Logarithmic depth compresses capillary rows near the horizon; their spacing widens below.
float4 WaterField(float2 uv, float depth)
{
    float rows = log2(1.0 + depth * 28.0) * 5.0;
    float3 cap = tex2D(uCapillary, float2(uv.x * 3.0 + uTime * 0.015, rows - uTime * 0.04)).rgb;
    float4 wake = tex2D(uWake, uv) * uWakeActive;
    return float4((cap.rg - 0.5) * (1.5 + cap.b), 0.0, 0.0) + float4(wake.rg * 5.0, wake.b, wake.a);
}

// Slopes refract horizontally; wake shear is intentionally identical in both passes.
float2 WaterOffset(float4 field, float depth)
{
    return float2(field.x * 0.009, field.y * 0.0015) * saturate(depth * 14.0);
}

float WaterAbsorption(float depth)
{
    return 0.70 * pow(saturate(1.0 - depth), 4.0);
}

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
    return uv;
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
    float aspect = uResolution.x / uResolution.y;
    float2 footRipple = EvalFootRipples(coords, aspect) * waterFade;
    float waterRidge = pow(saturate(0.5 + 0.5 * fineWave), uWaterSurface.w)
                     * fineResolved * waterFade + footRipple.y * 0.45;
    if (isReflection)
    {
        uv.y = horizonY - waterDepth * uWaterSurface.x + footRipple.y * 0.004;
        uv.x += waterDepth * (sin(broadPhase) * uWaterUndulation.z
                           + fineWave * uWaterRipple.z * waterFade)
              + footRipple.x * 0.012;
    }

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

    // 3D curved-ray march with Rodrigues pitch tilt and midpoint sampling.
    float3 tiltAxis = float3(1.0, 0.0, 0.0);
    float pitch = 0.08;
    float3 p = Rotate3D(float3(rayXY, -5.2), tiltAxis, pitch);
    float3 dir = Rotate3D(float3(0.0, 0.0, 1.0), tiltAxis, pitch);
    // Fixed midpoint sampling avoids per-pixel temporal salt-and-pepper jitter.
    p += dir * 0.17;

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
        // Keplerian orbital shear: inner plasma advances faster than outer plasma.
        float2 polar = float2(azim * 0.15915494 - t * (0.08 + 0.20 / max(radial, 0.5)),
                              radial * 0.35 + q.y * 0.2);
        float2 plasma = tex2Dlod(uImage0, float4(polar, 0.0, 0.0)).rg;
        density *= smoothstep(0.22, 0.72, density + plasma.g * 0.65 - 0.38);
        float doppler = 0.60 + 0.65 * saturate(-q.x / max(radial, 0.01) * 0.5 + 0.5);
        // Three saturated temperature stops; only the innermost plasma reaches hot scarlet.
        float heat = saturate((3.1 - radial) / 1.8);
        float3 blackbody = lerp(float3(0.18, 0.012, 0.008), float3(1.0, 0.035, 0.025), smoothstep(0.0, 0.65, heat));
        blackbody = lerp(blackbody, float3(1.8, 0.24, 0.10), smoothstep(0.78, 1.0, heat));
        blackbody = lerp(blackbody, blackbody * float3(0.75, 0.65, 1.25), resMask);
        emission += blackbody * density * doppler * (0.55 + plasma.r) * 0.16;
    }

    float outsideCore = 1.0 - captured;
    float atmoHaze = exp(-length(float2(d2.x * 0.42, d2.y * 1.05)) / (R * 1.55)) * 0.32 * outsideCore;
    float3 hdr = baseVoid * outsideCore + emission + colDeep * atmoHaze;

    if (isReflection)
    {
        hdr *= 0.58;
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
    // Approaching and receding limbs beam asymmetrically; blue-channel polar ink
    // modulates the circumference without interrupting the geometric horizon.
    float angle = atan2(d.y, d.x) * 0.15915494 + 0.5;
    float crackle = tex2D(uImage0, float2(angle - uTime * 0.018, 0.37)).b;
    float approaching = smoothstep(-0.45, 0.55, -d.x / R);
    float photonWeight = lerp(0.045, 1.35, approaching) * lerp(0.55, 1.0, crackle);
    float3 ringColor = lerp(float3(0.22, 0.005, 0.012), colCore, approaching);
    float3 hdr = (ringColor * photonCore + colSilver * photonHalo) * photonWeight * outsideCore;
    if (isReflection)
        hdr *= 0.58;

    // Horizon haze is broad and low contrast. A broken vertical reflection column
    // is confined beneath the source rather than producing a full-screen flat line.
    float depth = max(coords.y - horizonY, 0.0);
    float mist = exp(-abs(coords.y - horizonY) * 16.0) * 0.075;
    float columnNoise = tex2D(uImage0, float2(coords.x * 2.0, depth * 7.0 - uTime * 0.04)).b;
    float column = exp(-abs(coords.x - uCenter.x) * 13.0 - depth * 4.0)
                 * smoothstep(0.38, 0.78, columnNoise) * step(horizonY, coords.y);
    hdr += colSilver * (mist + column * 0.18);

    float mask = uOpacity;
    float shockwave = 0.0;
    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);
        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        float breakQuiet = 1.0 - step(0.001, uBreakParams.w);
        shockwave = exp(-abs(rDist - uRippleRadius) * 50.0) * 1.8 * breakQuiet;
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
    // Premultiplied black alpha absorbs the underlying raymarch around the shadow;
    // the narrow emissive ring remains additive within the same composite.
    float corona = exp(-max(edgeDist, 0.0) / (R * 0.17)) * outsideCore * 0.48;
    corona *= mask * DomainSplit(coords, uResolution).x;
    float alpha = saturate(max(max(max(col.r, col.g), col.b), corona));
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
    // Aspect-correct vector from the lifted black hole center.
    float aspect = uResolution.x / uResolution.y;
    float2 footRipple = EvalFootRipples(coords, aspect) * waterFade;
    float waterRidge = pow(saturate(0.5 + 0.5 * fineWave), uWaterSurface.w)
                     * fineResolved * waterFade + footRipple.y * 0.45;
    if (isReflection)
    {
        uv.y = horizonY - waterDepth * uWaterSurface.x + footRipple.y * 0.004;
        uv.x += waterDepth * (sin(broadPhase) * uWaterUndulation.z
                           + fineWave * uWaterRipple.z * waterFade)
              + footRipple.x * 0.012;
    }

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

    // The upper semicircle has a continuous angle through the apex; the linear
    // term extends its tangent smoothly into the horizontal disk shoulders.
    float archAngle = atan2(max(-d.y, 0.0), -d.x);
    float arcCoord = archAngle * 1.45 + (d.x / R) * 0.60;
    float normalCoord = omegaSdf / R;
    float warp = tex2D(uImage0, float2(arcCoord * 0.20 + t * 0.08, normalCoord * 0.35 + 0.17)).g - 0.5;
    float warpedNormal = normalCoord + warp * 0.16;
    // More frequency across the curve than along it makes filaments tangential.
    float flowSlow = tex2D(uImage0, float2(arcCoord * 0.30 + t * 0.12, warpedNormal * 2.2)).r;
    float flowFast = tex2D(uImage0, float2(arcCoord * 0.43 + t * 0.21, warpedNormal * 3.1 + 0.37)).r;
    float coreFlow = tex2D(uImage0, float2(arcCoord * 0.25 + t * 0.10, warp * 0.22 + 0.61)).r;
    float tipFade = smoothstep(-3.6, -1.9, d.x / R);
    float width = lerp(0.006, 0.013, coreFlow) * lerp(0.45, 1.0, tipFade);
    // A smooth asymmetric Gaussian puts the hot ridge just inside the grazing edge.
    // The outer side has a wider shoulder, without a derivative break at the ridge.
    float coreOffset = normalCoord + 0.003;
    float outerSide = smoothstep(-0.012, 0.012, coreOffset);
    float coreWidth = width * lerp(0.65, 1.65, outerSide);
    float coreRatio = coreOffset / max(coreWidth, 0.0001);
    float archCore = exp(-coreRatio * coreRatio) * (1.35 + 1.1 * coreFlow) * tipFade * upperVis;

    // One Cauchy body with a continuously blended exponential tail avoids shell borders.
    float bloomDistance = omegaDist / (R * 0.10);
    float bloom = 1.0 / (1.0 + bloomDistance * bloomDistance);
    float tail = exp(-omegaDist / (R * 0.40));
    float opticalBloom = (bloom * 1.05 + tail * 0.30) * (0.72 + 0.20 * flowSlow + 0.16 * flowFast) * upperVis;
    float gapAtten = lerp(0.28, 1.0, smoothstep(R * 0.98, R * 1.42, dist));
    hdr += (colCore * archCore + colGlow * (archCore * 0.35 + opticalBloom)
          + colDeep * opticalBloom * 0.38) * outsideCore * gapAtten;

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

    // 4) Silky velocity-sheared accretion disk (LEFT -> RIGHT)
    float frontMask = smoothstep(-R * 0.05, R * 0.14, d.y);
    float diskVis = lerp(outsideCore, 1.0, frontMask);

    float invR = 1.0 / max(R, 0.0001);
    float shearX = d.x * invR * 0.32 - t * 0.14;
    float shearY = d.y * invR;
    // Low-frequency 2D warp bends both texture octaves instead of imposing parallel sine rows.
    float diskWarp = tex2D(uImage0, float2(shearX * 0.43, shearY * 0.55 + t * 0.04)).g - 0.5;
    float warpedShear = shearY + diskWarp * 0.18;
    float streakA = tex2D(uImage0, float2(shearX, warpedShear * 2.5)).r;
    float streakB = tex2D(uImage0, float2(shearX * 1.6 - t * 0.08, warpedShear * 4.1 + 0.41)).r;
    float fineThread = saturate(streakA * 0.58 + streakB * 0.42);
    float darkLanes = lerp(0.18, 1.0, smoothstep(0.24, 0.68, streakB));

    float3 diskEnvExp = exp(float3(
        -abs(d.y - R * 0.07) / (R * 0.24),
        -abs(d.y - R * 0.01) / (R * 0.020),
        -abs(d.y - R * 0.02) / (R * 0.025)));
    float beneathFade = 1.0 - 0.58 * smoothstep(R * 0.18, R * 0.65, d.y) * smoothstep(R * 1.4, 0.0, abs(d.x));
    float wispySheet = diskEnvExp.x * smoothstep(R * 4.2, R * 0.9, abs(d.x)) * beneathFade
                     * (0.26 + 0.68 * streakA + 0.48 * fineThread) * darkLanes * diskVis;
    float fastStreak = pow(saturate(0.5 + 0.5 * sin(d.x * invR * 6.5 - t * 3.2 + streakA * 3.0)), 4.0)
                     * diskEnvExp.z * smoothstep(R * 2.3, R * 0.2, abs(d.x)) * frontMask;
    float frontCore = (diskEnvExp.y * smoothstep(R * 3.4, R * 0.6, abs(d.x)) * (1.05 + 0.45 * streakA) + fastStreak * 0.95) * diskVis;

    float2 shL = d - float2(-R * 1.65, R * 0.01);
    float2 shR = d - float2( R * 1.65, R * 0.01);
    float shSpot = exp(-length(shL * float2(0.70, 2.5)) / (R * 0.18)) * 1.10
                 + exp(-length(shR * float2(0.70, 2.5)) / (R * 0.18)) * 0.55;

    float whiteStream = saturate(fineThread * 0.48 + smoothstep(0.58, 0.84, streakA) * 0.36);
    float3 wispyCol = lerp(colDeep * 1.15 + colGlow * 0.95, colCore * 0.95, whiteStream * 0.42);
    float3 diskHdr = wispyCol * (wispySheet * 1.12)
                   + colGlow * (frontCore * 1.30 + shSpot * 1.15)
                   + colCore * (frontCore * 1.05 + shSpot * 0.30 + fastStreak * 0.95);

    float diskOcclude = smoothstep(0.06, 0.55, wispySheet + frontCore * 0.7) * frontMask;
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
        hdr += float3(0.62, 0.62, 0.62) * horizonSeam;
        float reflectedHighlight = max(hdr.r, max(hdr.g, hdr.b));
        hdr *= 1.0 + waterRidge * uWaterSurface.z * saturate(reflectedHighlight * 1.25);
    }

    hdr += float3(0.86, 0.52, 1.28) * resShock;
    float3 finalColor = HdrToDisplay(hdr);
    float ign = frac(52.9829189 * frac(dot(coords * uResolution, float2(0.06711056, 0.00583715))));
    finalColor = saturate(finalColor + (ign - 0.5) * (1.5 / 255.0));
    float finalAlpha = uOpacity;

    // Expanding Reflection Wave Masking (when the blade is drawn / Domain opens or closes).
    if (uRippleActive > 0.5)
    {
        float2 rDelta = coords - uRippleCenter;
        rDelta.x *= aspect;
        float rDist = length(rDelta);

        float waveEdge = 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04, rDist);
        float breakQuiet = 1.0 - step(0.001, uBreakParams.w);
        float shockwave = exp(-abs(rDist - uRippleRadius) * 50.0) * 1.8 * breakQuiet;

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
    float depth = max(coords.y - uHorizonY, 0.0);
    float4 field = WaterField(coords, depth);
    float2 warped = saturate(coords + WaterOffset(field, depth));
    // Three unconditional source taps make crest-only red/cyan separation and vertical
    // anisotropic highlight smear without a texture read inside a dynamic branch.
    float crest = saturate(field.z * length(field.xy) * 0.4);
    float split = crest * 0.003;
    float4 ray = tex2D(uImage0, warped);
    float4 upper = tex2D(uImage0, saturate(warped + float2(split, 0.006)));
    float4 lower = tex2D(uImage0, saturate(warped - float2(split, 0.006)));
    ray.rgb = lerp(ray.rgb, max(ray.rgb, (upper.rgb + lower.rgb) * 0.5), 0.4);
    ray.r = lerp(ray.r, upper.r, crest);
    ray.gb = lerp(ray.gb, lower.gb, crest);
    float ridge = saturate(field.z * (0.3 + length(field.xy))) * 0.22;
    ray.rgb = ray.rgb * WaterAbsorption(depth) * float3(0.87, 0.93, 1.0)
            * (1.0 - saturate(field.w)) + float3(1.0, 0.82, 0.86) * ridge * ray.a;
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
    float3 seamColor = HdrToDisplay(float3(0.62, 0.62, 0.62)) * seamAlpha;
    float3 finalColor = water.rgb * (1.0 - seamAlpha) + seamColor;
    float finalAlpha = water.a * (1.0 - seamAlpha) + seamAlpha;
    // The source is already display-mapped and premultiplied; scale noise by coverage.
    float ign = frac(52.9829189 * frac(dot(coords * uResolution, float2(0.06711056, 0.00583715))));
    finalColor = saturate(finalColor + (ign - 0.5) * (1.5 / 255.0) * finalAlpha);
    return float4(finalColor, finalAlpha) * DomainSplit(coords, uResolution).x;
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
