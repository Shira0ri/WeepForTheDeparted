// ============================================================================
// OctoboltRift.fx
// Boss-scale shattered reality cross-rift shaders for the Octobolt Finale:
//   - ImpactShatterTech      (T1-T6):   Bold B&W/violet X-cut impact + speed-lines
//   - MiniDomainPortalTech   (T5-T120): 100% opaque parallax window into the dark
//                                       purple-accented Nihility Domain (pitch-black
//                                       sky, large crisp black hole + photon ring,
//                                       twinkling stars, falling rain, rippling water)
//   - PortalShardSkyTech     (T5-T120): 100% opaque detached shard Domain windows
//                                       sharing the exact same parallax cosmos
//   - PortalShardCrystalTech (T5-T120): Over-NPC dark-ink reality bevel + razor
//                                       white-violet crack lip (always) & faceted
//                                       crystal glass interior (Domain only)
//   - CrossRiftOverlayTech   (T5-T120): Sharp ink-black reality depth bevel, razor
//                                       white-violet tear lip & shockwave
//   - VignetteTech           (T1-T5):   Subtle caster-only dark edge vignette
//
// 100% branchless ps_3_0 / vs_3_0 (FNA3D / MojoShader safe, < 512 slots/pass).
// Strict premultiplied alpha output for BlendState.AlphaBlend:
//   Out.RGB = Src.RGB + Dst.RGB * (1 - Src.A).
//   Inside portal/shard windows outside Domain, Src.A == 1.0 -> 100% opaque hole.
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uProgress;
float uSeed;
float uOpacity;
float uTilt;
float4 uPhase;      // x = openEnv (0..1.06), y = collapseT (0..1), z = shockProg (0..1), w = domainBlend (0..1)
float2 uParallax;   // Camera-relative normalized parallax shift (camCenter - riftCenter) / visualHalf

float3 uColHot;     // Blazing white-lavender HDR highlight
float3 uColBright;  // Electric-violet HDR accent
float3 uColDeep;    // Deep indigo-violet HDR accent
float3 uColAbyss;   // Deep abyssal violet-black

texture uNoiseTex;
sampler noiseSamp = sampler_state
{
    texture = <uNoiseTex>;
    magfilter = LINEAR;
    minfilter = LINEAR;
    mipfilter = LINEAR;
    AddressU = wrap;
    AddressV = wrap;
};

struct VSInput
{
    float4 Position : POSITION0;
    float2 TexCoords : TEXCOORD0;
    float4 Color : COLOR0;
};

struct PSInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexCoords : TEXCOORD0;
};

PSInput VertexShaderFunction(VSInput v)
{
    PSInput o;
    o.Position = mul(v.Position, transformMatrix);
    o.Color = v.Color;
    o.TexCoords = v.TexCoords;
    return o;
}

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float SmoothMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / max(k, 0.0001));
    return lerp(b, a, h) - k * h * (1.0 - h);
}

// Porter-Duff premultiplied Over helper: composites top (premul rgb + a) over bottom (premul rgb + a)
float4 PremulOver(float4 top, float4 bot)
{
    float invA = 1.0 - saturate(top.a);
    return float4(top.rgb + bot.rgb * invA, saturate(top.a + bot.a * invA));
}

// Evaluates one jagged shattered-glass X-tear arm tapering to a razor needle tip.
// Uses static deterministic angular notches (asymmetric across top/bottom & +/- ends)
// so glass fracture edges stay razor-crisp rather than crawling with scrolling noise.
// Tweak baseWidth / taper exponent to adjust arm fullness vs needle sharpness.
float EvalShatteredBladeArm(float2 q, float lenPos, float lenNeg, float baseWidth, float seedOff, float openScale, float pinchCollapse)
{
    float sideX = step(0.0, q.x);
    float sideY = step(0.0, q.y);
    float armLen = lerp(lenNeg, lenPos, sideX) * openScale;
    float ax = abs(q.x);
    float t = saturate(ax / max(armLen, 0.001));
    float omt = 1.0 - t;

    // Broad shattering glass blade taper so arms show generous Domain sky/water before narrowing to tips
    float coreW = baseWidth * omt * (0.76 + 0.24 * omt);
    float ph = seedOff + sideX * 0.37 + sideY * 0.61;
    float saw = abs(frac(t * 4.2 + ph) - 0.5) * 2.0 - 0.5;
    float notch = saw * (baseWidth * 0.22) * omt * saturate((t - 0.08) * 6.5);
    float halfW = max(0.0, (coreW + notch) * openScale * pinchCollapse);

    float beyondTip = max(0.0, ax - armLen);
    float bodySdf = abs(q.y) - halfW;
    float tipSdf = length(float2(beyondTip, abs(q.y)));
    return lerp(bodySdf, tipSdf, step(armLen, ax));
}

// Shared shattered X-tear SDF: wide fractured central cavity (~0.48 radius) + bold jagged X-blades.
// Negative inside the tear opening, 0 on the fracture lip, positive outside in Terraria's world.
float EvalShatteredCrossSdf(float2 p, float openScale, float pinchCollapse)
{
    // Dominant sweeping diagonal (+35.5 deg) & sharper counter-diagonal (-52.7 deg)
    float2 qA = float2(p.x * 0.813878 + p.y * 0.581035, -p.x * 0.581035 + p.y * 0.813878);
    float2 qB = float2(p.x * 0.605820 - p.y * 0.795601,  p.x * 0.795601 + p.y * 0.605820);

    float sdfA = EvalShatteredBladeArm(qA, 0.98, 0.91, 0.335, uSeed * 1.7, openScale, pinchCollapse);
    float sdfB = EvalShatteredBladeArm(qB, 0.89, 0.93, 0.290, uSeed * 2.9 + 0.43, openScale, pinchCollapse);

    float kWaist = 0.048 * openScale * pinchCollapse;
    float crossSdf = SmoothMin(sdfA, sdfB, kWaist);

    // Wide angular shattered-glass central cavity (~0.48 radius) framing the full black hole & water floor.
    // Algebraic Chebyshev harmonics + abs() ridge kinks yield crisp crystalline fracture planes without atan2.
    float pLen = length(p);
    float2 u1 = p / max(pLen, 0.0001);
    float2 u2 = float2(u1.x * u1.x - u1.y * u1.y, 2.0 * u1.x * u1.y);
    float2 u4 = float2(u2.x * u2.x - u2.y * u2.y, 2.0 * u2.x * u2.y);
    float sin5 = u4.y * u1.x + u4.x * u1.y;
    float cos5 = u4.x * u1.x - u4.y * u1.y;
    float seedMix = frac(uSeed * 3.7) * 2.0 - 1.0;
    float f4 = abs(u4.x * 0.90 + u4.y * 0.43) - 0.5;
    float f5 = abs(sin5 * seedMix + cos5 * (1.0 - abs(seedMix))) - 0.5;
    float facet = 1.0 + 0.085 * f4 + 0.052 * f5;
    float cavityR = 0.475 * facet * openScale * lerp(0.18, 1.0, pinchCollapse);
    float cavitySdf = pLen - cavityR;

    return SmoothMin(crossSdf, cavitySdf, kWaist * 0.72);
}

// Evaluates the Nihility Domain seen through the torn portal & shards, visually aligned
// with BlackHoleSky.fx while keeping the full 360-deg event horizon above the waterline:
//   - Two-plane camera parallax (deep cosmos/black-hole shifts 1.0x uParallax; rain shifts 0.50x uParallax)
//   - Crisp white photon ring + outer lensing arc with fwidth-AA'd striations & orbital highlight drift,
//     plus only a faint violet tint in the soft outer bloom
// ----------------------------------------------------------------------------
// Shared Domain Window Evaluator (100% branchless, pixel-aligned between portal & shards)
//   - Unified Gargantua-inspired silhouette matching BlackHoleSky.fx:
//     * Pure black shadow + razor-thin 1px inner photon ring + clean dark gap
//     * Continuous smin Omega-curve upper lensed arch + sleek companion hairline (RIGHT -> LEFT)
//     * Delicate lower lensed crescent + faint inner hairline (RIGHT -> LEFT)
//     * Silky velocity-sheared accretion disk (LEFT -> RIGHT) with dark absorption lanes,
//       incandescent front-crossing band, fast foreground streaks & shoulder hotspots
//     * 3-lobe optical bloom + ACES-style HDR rolloff (bold stark white + electric violet)
//   - Clean Domain-style obsidian mirror water floor with white horizon seam & highlight-scaled ripples
//   - Gravitationally sheared pinpoint twinkling stars & falling rain needles
// ----------------------------------------------------------------------------
float SMinRift(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

float3 HdrToDisplayRift(float3 hdr)
{
    return saturate(hdr / (1.0 + hdr * 0.42));
}

float3 EvalDomainWindow(float2 pWorld, float orbScale)
{
    // Parallax shift: camera moving right shifts distant Domain content rightward inside the window
    float2 pSky = pWorld - uParallax;
    float2 pRain = pWorld - uParallax * 0.50;

    // Water reflection floor sits cleanly below the lifted 360-deg black hole & lower crescent
    float horizonY = 0.19;
    float isWater = step(horizonY, pSky.y);
    float waterDepth = max(pSky.y - horizonY, 0.0);

    // Domain-style water undulation + fine fwidth-AA'd ridges (derivatives evaluated outside branch)
    float waterFade = saturate(waterDepth * 8.0);
    float broadPhase = waterDepth * 24.0 - uTime * 0.32;
    float finePhase = waterDepth * 240.0 - uTime * 0.60 + sin(pSky.x * 18.0 + uTime * 0.32);
    float fineResolved = 1.0 - smoothstep(1.0, 3.0, fwidth(finePhase));
    float fineWave = sin(finePhase) * fineResolved;
    float waterRidge = pow(max(saturate(0.5 + 0.5 * fineWave), 1e-4), 3.0) * fineResolved * waterFade;
    float rippleX = waterDepth * (sin(broadPhase) * 0.018 + fineWave * 0.0027 * waterFade);

    // Mirror Y across horizonY below the waterline so black hole, accretion disk & stars reflect cleanly
    float2 samplePos = float2(
        pSky.x + rippleX * isWater,
        lerp(pSky.y, horizonY - waterDepth * 0.90, isWater));

    // Lifted circular event horizon anchored cleanly above the waterline
    float2 bhDelta = samplePos - float2(0.0, -0.145);
    float dist = length(bhDelta);
    float2 bhDir = bhDelta / max(dist, 0.0001);

    float clampedOrbScale = max(orbScale, 0.14);
    float R = 0.175 * clampedOrbScale;
    float invR = 1.0 / max(R, 0.0001);
    float edgeDist = dist - R;
    float outsideCore = smoothstep(-0.001, 0.0035, edgeDist);

    // Subtle ~7.5-8 deg tilt matching preview & BlackHoleSky.fx orientation
    float2 d = float2(bhDelta.x * 0.990216 + bhDelta.y * 0.139543,
                     -bhDelta.x * 0.139543 + bhDelta.y * 0.990216);

    // Linear HDR palette: violet-kissed incandescent core framed by electric-violet optical bloom
    float3 colCore   = float3(0.96, 0.92, 1.00);
    float3 colSilver = float3(0.84, 0.68, 1.00);
    float3 colGlow   = float3(0.68, 0.20, 1.50);
    float3 colDeep   = float3(0.24, 0.05, 0.68);
    float3 hdr       = float3(0.005, 0.003, 0.010) * outsideCore;

    // 1) Razor-thin 1px inner photon ring hugging the exact shadow perimeter
    float photonDist = abs(edgeDist - R * 0.006);
    float2 photonExp = exp(float2(-photonDist / (R * 0.0075), -photonDist / (R * 0.034)));
    float photonWeight = lerp(0.50, 1.0, 1.0 - smoothstep(-0.35, 0.15, d.y * invR));
    hdr += (colCore * (photonExp.x * 1.95) + colSilver * (photonExp.y * 0.34)) * photonWeight * outsideCore;

    // 2) Continuous Omega-curve upper lensed arch (RIGHT -> LEFT, opposite front disk)
    float omegaSdf = SMinRift(dist - R * 1.38, -d.y - R * 0.02, R * 0.42);
    float omegaDist = abs(omegaSdf);
    float upperVis = (1.0 - smoothstep(-R * 0.02, R * 0.16, d.y)) * (1.0 - smoothstep(R * 1.5, R * 3.6, abs(d.x)));

    float2 archVec = float2(-d.x, max(-d.y, 0.0));
    float archAngle = dot(archVec, archVec) > 1e-10 ? atan2(archVec.y, archVec.x) : 0.0;
    float arcCoord = archAngle * 1.45 + (d.x * invR) * 0.60;
    float flowSlow = tex2D(noiseSamp, float2(arcCoord * 0.65 + uTime * 0.36 + uSeed, omegaSdf * invR * 0.45)).r;
    float flowFast = tex2D(noiseSamp, float2(arcCoord * 1.15 + uTime * 0.68 + uSeed, omegaSdf * invR * 0.60 + 0.37)).r;
    float surgeWave = pow(max(saturate(0.5 + 0.5 * sin(arcCoord * 2.6 + uTime * 2.20 + flowSlow * 1.6)), 1e-4), 3.0);
    float microStreak = pow(max(saturate(0.5 + 0.5 * sin(arcCoord * 5.8 + uTime * 3.80 + flowFast * 1.8)), 1e-4), 4.0);

    float companionCore = exp(-abs(omegaSdf - R * 0.038) / (R * 0.0075)) * (0.28 + 0.90 * flowFast + 0.80 * microStreak);
    float4 archExp = exp(-omegaDist / (R * float4(0.012, 0.036, 0.092, 0.30)));
    float archCore  = (archExp.x * 2.10 * (0.78 + 0.44 * flowSlow + 0.72 * surgeWave) + companionCore * 0.85) * upperVis;
    float archMid   = archExp.y * (0.48 + 0.52 * surgeWave + 0.34 * microStreak) * upperVis;
    float archTight = archExp.z * 0.95 * (0.62 + 0.55 * flowFast + 0.68 * surgeWave) * upperVis;
    float archWide  = archExp.w * (0.32 + 0.20 * flowSlow) * upperVis;

    float gapAtten = lerp(0.28, 1.0, smoothstep(R * 1.02, R * 1.24, dist));
    hdr += (colCore * archCore + colGlow * (archCore * 0.35 + archMid * 0.85 + archTight) + colSilver * (archMid * 0.40) + colDeep * archWide)
         * outsideCore * gapAtten;

    // 3) Lower lensed crescent arc + faint inner hairline (also RIGHT -> LEFT)
    float lowerR = R * 1.30;
    float lowerDist = abs(dist - lowerR);
    float bottomFocus = pow(max(saturate(d.y / max(dist, 0.0001)), 1e-4), 4.2);
    float2 lowerVec = float2(-d.x, max(d.y, 0.0));
    float lowerAngle = dot(lowerVec, lowerVec) > 1e-10 ? atan2(lowerVec.y, lowerVec.x) : 0.0;
    float lowerFlow = tex2D(noiseSamp, float2(lowerAngle * 0.36 + uTime * 0.24 + uSeed, lowerDist * invR * 0.30 + 0.71)).r;
    float lowerSurge = pow(max(saturate(0.5 + 0.5 * sin(lowerAngle * 4.2 + uTime * 2.85 + lowerFlow * 2.0)), 1e-4), 3.0);
    float lowerMod = 0.55 + 0.55 * lowerFlow + 0.85 * lowerSurge;
    float3 lowerExp = exp(float3(-lowerDist / (R * 0.012), -lowerDist / (R * 0.055), -abs(dist - (lowerR - R * 0.055)) / (R * 0.006)));
    hdr += (colCore * ((lowerExp.x * 1.35 + lowerExp.z * 0.42) * lowerMod)
          + colGlow * (lowerExp.y * 0.62 * (0.62 + 0.58 * lowerSurge))) * bottomFocus * outsideCore;

    // 4) Silky velocity-sheared accretion disk (LEFT -> RIGHT)
    float frontMask = smoothstep(-R * 0.05, R * 0.14, d.y);
    float diskVis = lerp(outsideCore, 1.0, frontMask);

    float shearX = d.x * invR * 0.38 - uTime * 0.14 + uSeed;
    float shearY = d.y * invR * 8.5;
    float streakA = tex2D(noiseSamp, float2(shearX * 1.25, shearY + sin(d.x * invR * 1.8) * 0.18)).r;
    float streakB = tex2D(noiseSamp, float2(shearX * 2.40 - uTime * 0.18, shearY * 1.85 + 0.41)).r;
    float fineThread = pow(max(saturate(0.5 + 0.5 * sin(d.y * invR * 58.0 + streakA * 4.2)), 1e-4), 2.2);
    float darkLanes = lerp(0.18, 1.0, smoothstep(0.24, 0.68, streakB));

    float3 diskEnvExp = exp(float3(
        -abs(d.y - R * 0.07) / (R * 0.24),
        -abs(d.y - R * 0.01) / (R * 0.036),
        -abs(d.y - R * 0.02) / (R * 0.025)));
    float beneathFade = 1.0 - 0.58 * smoothstep(R * 0.18, R * 0.65, d.y) * (1.0 - smoothstep(0.0, R * 1.4, abs(d.x)));
    float wispySheet = diskEnvExp.x * (1.0 - smoothstep(R * 0.9, R * 4.2, abs(d.x))) * beneathFade
                     * (0.26 + 0.68 * streakA + 0.48 * fineThread) * darkLanes * diskVis;
    float fastStreak = pow(max(saturate(0.5 + 0.5 * sin(d.x * invR * 6.5 - uTime * 3.2 + streakA * 3.0)), 1e-4), 4.0)
                     * diskEnvExp.z * (1.0 - smoothstep(R * 0.2, R * 2.3, abs(d.x))) * frontMask;
    float frontCore = (diskEnvExp.y * (1.0 - smoothstep(R * 0.6, R * 3.4, abs(d.x))) * (1.05 + 0.45 * streakA) + fastStreak * 0.95) * diskVis;

    float2 shL = d - float2(-R * 1.65, R * 0.01);
    float2 shR = d - float2( R * 1.65, R * 0.01);
    float shSpot = (exp(-length(shL * float2(0.55, 2.2)) / (R * 0.28))
                  + exp(-length(shR * float2(0.55, 2.2)) / (R * 0.28))) * 1.35;

    float whiteStream = saturate(fineThread * 0.48 + smoothstep(0.58, 0.84, streakA) * 0.36);
    float3 wispyCol = lerp(colDeep * 1.15 + colGlow * 0.95, colCore * 0.95, whiteStream * 0.42);
    float3 diskHdr = wispyCol * (wispySheet * 1.12)
                   + colGlow * (frontCore * 1.30 + shSpot * 1.15)
                   + colCore * (frontCore * 1.05 + shSpot * 0.72 + fastStreak * 0.95);

    float diskOcclude = smoothstep(0.06, 0.55, wispySheet + frontCore * 0.7) * frontMask;
    float shadowOcclude = diskOcclude * (1.0 - outsideCore * 0.92);
    hdr = hdr * (1.0 - shadowOcclude * 0.85) + diskHdr;

    // Soft ambient indigo-violet atmospheric haze
    float atmoHaze = exp(-length(float2(d.x * 0.42, d.y * 1.05)) / (R * 1.45)) * 0.34 * outsideCore;
    hdr += colDeep * atmoHaze;

    // Two-scale jittered pinpoint twinkling stars with tangential gravitational shearing near lensing shell
    float lensShell = smoothstep(R * 1.38, R * 1.75, dist) * (1.0 - smoothstep(R * 2.15, R * 3.20, dist));
    float2 bhTang = float2(-bhDir.y, bhDir.x);
    float sStr = lerp(1.0, 0.22, lensShell);
    float sPin = lerp(1.0, 3.4, lensShell);

    float4 sAB = samplePos.xyxy * float4(11.5, 11.5, 23.0, 23.0) + float4(uSeed * 13.7, -uSeed * 9.3, -uSeed * 7.1, uSeed * 19.3);
    float4 cellAB = floor(sAB);
    float4 pHash = frac(cellAB * float4(123.34, 456.21, 123.34, 456.21));
    float2 dHash = float2(dot(pHash.xy, pHash.xy + 45.32), dot(pHash.zw, pHash.zw + 45.32));
    pHash += dHash.xxyy;
    float2 hMain = frac(pHash.xz * pHash.yw);
    float2 hAux = frac((pHash.xz + pHash.yw) * pHash.xz);
    float4 jitAB = float4(hAux.x, frac(hMain.x * 17.37), hAux.y, frac(hMain.y * 19.73)) * 0.56 + 0.22;
    float4 dStar = frac(sAB) - jitAB;
    dStar.xy = float2(dot(dStar.xy, bhTang) * sStr, dot(dStar.xy, bhDir) * sPin);
    dStar.zw = float2(dot(dStar.zw, bhTang) * sStr, dot(dStar.zw, bhDir) * sPin);
    dStar.xz *= lerp(float2(1.0, 1.0), float2(0.46, 0.50), isWater);
    float2 dSq = float2(dot(dStar.xy, dStar.xy), dot(dStar.zw, dStar.zw));
    float2 starCore = saturate(1.0 - dSq * float2(145.0, 165.0));
    starCore *= starCore;
    float sparkA = saturate(1.0 - abs(dStar.x) * 26.0) * saturate(1.0 - abs(dStar.y) * 8.5) * 0.50 * (1.0 - isWater);
    float2 twAB = abs(frac(uTime * float2(0.86, 0.65) + hMain * float2(10.0, 8.2)) - 0.5) * 2.0;
    float2 starVis = step(float2(0.75, 0.81), hMain) * (float2(0.44, 0.50) + float2(0.56, 0.50) * twAB * twAB);
    float starA = (starCore.x + sparkA) * starVis.x;
    float starB = starCore.y * starVis.y;

    float starMask = outsideCore * (1.0 - diskOcclude);
    hdr += (float3(0.98, 0.96, 1.02) * (starA * 1.55) + float3(0.84, 0.78, 1.02) * (starB * 1.15)) * starMask;

    // Subtle 2-layer falling Domain rain needles
    float2 rainCoord = float2(pRain.x + pRain.y * 0.11, pRain.y);
    float2 rx = rainCoord.x * float2(28.0, 46.0) + float2(uSeed * 19.0, -uSeed * 11.0);
    float2 rCol = floor(rx);
    float2 rColHash = frac(rCol * float2(0.1031, 0.1373) + float2(0.31, 0.67));
    rColHash = frac(rColHash * (rColHash + 33.33) * 19.7);
    float2 rSpd = float2(4.4, 3.3) + float2(2.1, 1.6) * rColHash;
    float2 rPhase = rainCoord.y * float2(5.2, 7.4) - uTime * rSpd + rColHash * float2(17.0, 21.0);
    float2 rRow = floor(rPhase);
    float2 rLocY = frac(rPhase);
    float2 rCell = frac(rCol * float2(0.3183, 0.2719) + rRow * float2(0.7131, 0.6187) + rColHash * 13.7);
    rCell = frac(rCell * (rCell + 19.19) * 37.3);
    float2 rLocX = frac(rx) - (0.24 + 0.52 * rCell);
    float2 rTail = saturate((rLocY - float2(0.42, 0.46)) * float2(2.2, 2.4)) * saturate((0.94 - rLocY) * 14.0);
    float2 rainLayers = saturate(1.0 - abs(rLocX) * 16.0) * rTail * rTail * step(float2(0.64, 0.70), rCell);
    float rainMask = dot(rainLayers, float2(0.52, 0.32)) * (1.0 - isWater);

    // Water reflection floor attenuation, horizon seam & highlight-scaled ripples
    float horizonSeam = isWater * exp(-abs(pSky.y - horizonY) * 75.0) * 0.42;
    hdr = hdr * lerp(1.0, 0.58, isWater) + colCore * horizonSeam;
    float reflectedHighlight = max(hdr.r, max(hdr.g, hdr.b));
    hdr *= 1.0 + waterRidge * 0.22 * saturate(reflectedHighlight * 1.25) * isWater;

    float3 col = HdrToDisplayRift(hdr);
    col = saturate(col + float3(0.86, 0.84, 0.94) * (rainMask * 0.55));
    return col;
}

// ----------------------------------------------------------------------------
// ImpactShatterTech: Ticks 1-6 bold B&W/violet X-cut impact + radial speed-lines
// ----------------------------------------------------------------------------
float4 ImpactShatterPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float radialFade = 1.0 - smoothstep(0.68, 0.99, r);

    float theta = atan2(p.y, (abs(p.x) + abs(p.y) < 1e-5) ? 1e-5 : p.x);
    float nAng = tex2D(noiseSamp, float2(theta * 0.42 + uSeed, r * 0.28 + uSeed * 0.7)).r;

    // Phase 1 (0..0.38): Explosive white-lavender 8-point starburst flash
    float burstMask = 1.0 - smoothstep(0.22, 0.42, uProgress);
    float starRay = pow(max(abs(cos(theta * 4.0)), 1e-4), 12.0);
    float burstShape = 1.0 - smoothstep(0.22 + starRay * 0.62, 0.30 + starRay * 0.66, r);
    float burstCore = 1.0 - smoothstep(0.14, 0.28, r);
    float3 burstCol = lerp(uColBright * 1.20, uColHot * 1.35, saturate(burstCore + starRay * 0.55));
    float burstAlpha = saturate(burstShape) * burstMask;

    // Phase 2 (0.12..1.0): Crisp B&W + violet anime radial speed-lines + bold X-cut
    float shatterMask = smoothstep(0.08, 0.24, uProgress) * (1.0 - smoothstep(0.72, 1.0, uProgress));
    float rayFreq = 26.0;
    float rayCell = floor((theta + 3.14159265) * rayFreq / 6.2831853 + nAng * 0.85);
    float rayRnd = Hash21(float2(rayCell, floor(uSeed * 53.0)));
    float rayLocal = abs(frac((theta + 3.14159265) * rayFreq / 6.2831853 + nAng * 0.85) - 0.5) * 2.0;

    float rayStart = 0.16 + 0.20 * rayRnd;
    float rayEnd = 0.55 + 0.43 * Hash21(float2(rayCell + 19.3, floor(uSeed * 31.0)));
    float speedLineWhite = smoothstep(rayStart - 0.04, rayStart + 0.05, r)
                         * (1.0 - smoothstep(rayEnd - 0.12, rayEnd, r))
                         * (1.0 - smoothstep(0.10, 0.24, rayLocal + r * 0.14))
                         * step(0.32, rayRnd);
    float speedLineInk = smoothstep(rayStart - 0.06, rayStart + 0.03, r)
                       * (1.0 - smoothstep(rayEnd - 0.06, rayEnd + 0.06, r))
                       * (1.0 - smoothstep(0.22, 0.42, rayLocal + r * 0.10))
                       * step(0.45, Hash21(float2(rayCell + 7.1, 13.7)));

    // Two bold asymmetric X-cut razor diagonals aligned with the X-tear (0.62 and -0.92 rad)
    float cA = cos(0.62), sA = sin(0.62);
    float cB = cos(-0.92), sB = sin(-0.92);
    float2 qA = float2(p.x * cA + p.y * sA, -p.x * sA + p.y * cA);
    float2 qB = float2(p.x * cB + p.y * sB, -p.x * sB + p.y * cB);
    float wTaperA = 0.040 * saturate(1.0 - abs(qA.x) / 0.96);
    float wTaperB = 0.032 * saturate(1.0 - abs(qB.x) / 0.88);
    float xWhiteA = (1.0 - smoothstep(wTaperA * 0.35, wTaperA * 0.95 + 0.005, abs(qA.y))) * (1.0 - smoothstep(0.84, 0.96, abs(qA.x)));
    float xWhiteB = (1.0 - smoothstep(wTaperB * 0.35, wTaperB * 0.95 + 0.005, abs(qB.y))) * (1.0 - smoothstep(0.76, 0.88, abs(qB.x)));
    float xVioletA = (1.0 - smoothstep(wTaperA * 0.95, wTaperA * 1.90 + 0.009, abs(qA.y))) * (1.0 - smoothstep(0.84, 0.96, abs(qA.x)));
    float xVioletB = (1.0 - smoothstep(wTaperB * 0.95, wTaperB * 1.90 + 0.009, abs(qB.y))) * (1.0 - smoothstep(0.76, 0.88, abs(qB.x)));

    float whiteMask = saturate(max(speedLineWhite, max(xWhiteA, xWhiteB)));
    float violetMask = saturate(max(xVioletA, xVioletB)) * (1.0 - whiteMask);
    float coreVoid = 1.0 - smoothstep(0.10, 0.16, r);
    float blackMask = saturate(max(speedLineInk, coreVoid)) * (1.0 - saturate(whiteMask + violetMask));

    float3 bwRgb = float3(0.012, 0.005, 0.028) * blackMask
                 + uColBright * (violetMask * 1.15)
                 + float3(1.15, 1.08, 1.24) * whiteMask;
    float bwAlpha = saturate(max(whiteMask, max(violetMask * 0.92, blackMask * 0.90))) * shatterMask;

    float3 rgb = lerp(bwRgb, burstCol, burstMask * (1.0 - shatterMask * 0.55));
    float alpha = saturate(max(burstAlpha, bwAlpha)) * radialFade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// MiniDomainPortalTech: 100% opaque parallax window into the Nihility Domain
// Rendered in NPCsOverTiles (over Terraria sky & tiles, behind enemies/players).
// Uses BlendState.Opaque + clip() when solid (AlphaBlend fallback during fade/cross-fade).
// ----------------------------------------------------------------------------
// 6-step iterative UV-space recursive reality tear with opposing side-dependent chromatic split.
float3 EvalRecursiveTear(float2 p, float sdf, float openScale)
{
    float wallMask = exp(min(sdf, 0.0) * (11.0 / max(openScale, 0.25)));
    float side = step(0.0, p.x * 0.581035 - p.y * 0.813878);
    float2 q = p * 1.35;
    float3 accum = 0.0;
    float weight = 0.55;
    [unroll] for (int i = 0; i < 6; i++)
    {
        float ang = (side * 2.0 - 1.0) * (0.28 + 0.06 * i) + uTime * 0.12;
        float ca = cos(ang);
        float sa = sin(ang);
        q = float2(q.x * ca - q.y * sa, q.x * sa + q.y * ca) * 1.18 - float2(0.06, -0.04);
        float n = tex2D(noiseSamp, q * 0.55 + uSeed * 0.31 + uTime * 0.08).r;
        float seam = exp(-abs(n - 0.5) * 14.0);
        float3 sideCol = lerp(float3(0.45, 0.82, 1.25), float3(1.18, 0.28, 0.72), side);
        accum += lerp(uColBright, sideCol, 0.55) * (seam * weight);
        weight *= 0.72;
    }
    return accum * wallMask * 0.52;
}

float4 MiniDomainPortalPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float outerMask = saturate((0.999 - max(abs(p0.x), abs(p0.y))) * 41.6);

    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float openScale = lerp(0.12, 1.0, openEnv) * lerp(0.12, 1.0, closeEnv);
    float pinchCollapse = lerp(0.06, 1.0, closeEnv);

    float sdf = EvalShatteredCrossSdf(p, openScale, pinchCollapse);
    // Razor-crisp 1.3px derivative-scaled anti-aliased edge; evaluate derivatives/tex2D before clip()
    float aa = max(fwidth(sdf), 0.0015);
    float insideTear = saturate(0.5 - sdf / (aa * 1.3));
    float orbScale = lerp(0.35, 1.0, saturate(openEnv)) * lerp(0.18, 1.0, closeEnv);
    float3 cosmosRgb = EvalDomainWindow(p0, orbScale);
    float3 recursiveGlow = EvalRecursiveTear(p, sdf, openScale);
    cosmosRgb = saturate(cosmosRgb + recursiveGlow);

    clip(insideTear * outerMask - 0.5);

    float finalAlpha = saturate(uOpacity * input.Color.a);
    return float4(cosmosRgb * finalAlpha, finalAlpha);
}

// ----------------------------------------------------------------------------
// PortalShardSkyTech: 100% opaque behind-NPC detached shard windows into Domain
//   input.TexCoords = world-aligned sky coord (worldPos - riftCenter) / visualHalf
//   input.Color.r   = 0 on outer shadow-padded perimeter -> 1 at polygon centroid
//   input.Color.g   = triangle facet specular value (0..1)
//   input.Color.b   = per-shard shimmer phase (0..1)
//   input.Color.a   = per-shard opacity (1.0 during burst/hold, fades at final snap)
// Zero glass-sheen/fog wash: purely shows the same parallax Domain cosmos!
// ----------------------------------------------------------------------------
float4 PortalShardSkyPS(PSInput input) : COLOR0
{
    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float domainBlend = uPhase.w;
    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float orbScale = lerp(0.35, 1.0, saturate(openEnv)) * lerp(0.18, 1.0, closeEnv);

    // Exact screen-pixel distance from outer shadow edge & shard-uniform max altitude (1 / edgeGrad)
    // (BuildShardBatch normalizes centroid Color.r by alt_v / maxAlt so edgeGrad is constant across all shard triangles)
    float edgeGrad = max(length(float2(ddx(input.Color.r), ddy(input.Color.r))), 0.0010);
    float pxFromEdge = input.Color.r / edgeGrad;
    float maxAltPx = 1.0 / edgeGrad;
    // Outer ~3.0px carries the dark-ink reality shadow rim (uniformly clamped per shard with zero corner seam!)
    float shadowW = min(3.0, maxAltPx * 0.16);

    // Start the opaque Domain cosmos window right beneath the white crack lip (evaluate EvalDomainWindow before clip)
    float windowMask = smoothstep(shadowW - 0.65, shadowW + 0.45, pxFromEdge);
    float3 skyRgb = EvalDomainWindow(input.TexCoords, orbScale);
    clip(windowMask - 0.5);

    float outAlpha = saturate((1.0 - domainBlend) * uOpacity * input.Color.a);
    return float4(skyRgb * outAlpha, outAlpha);
}

// ----------------------------------------------------------------------------
// PortalShardCrystalTech: Over-NPC dark-ink depth bevel + razor white-violet lip
// Outside Domain: 100% transparent interior so PortalShardSkyTech shows crisp & pure.
// Inside Domain:  faceted dark-violet crystalline glass interior + same sharp bevel/lip.
// ----------------------------------------------------------------------------
float4 PortalShardCrystalPS(PSInput input) : COLOR0
{
    float domainBlend = uPhase.w;

    // Exact screen-pixel distance from outer shadow perimeter & shard-uniform max altitude
    float edgeGrad = max(length(float2(ddx(input.Color.r), ddy(input.Color.r))), 0.0010);
    float pxFromEdge = input.Color.r / edgeGrad;
    float maxAltPx = 1.0 / edgeGrad;
    float shadowW = min(3.0, maxAltPx * 0.16);

    // 1. Crisp dark-ink outer reality shadow rim (0 .. shadowW px) + subtle inner recess bevel
    float outerAA = smoothstep(0.0, 0.85, pxFromEdge);
    float outerInk = outerAA * (1.0 - smoothstep(shadowW - 0.4, shadowW + 0.8, pxFromEdge));
    float innerInk = smoothstep(shadowW - 0.3, shadowW + 0.5, pxFromEdge)
                   * (1.0 - smoothstep(shadowW + 1.0, shadowW + 2.8, pxFromEdge));
    float inkA = saturate(max(outerInk * 0.92, innerInk * 0.42));
    float4 inkLayer = float4(float3(0.005, 0.002, 0.012) * inkA, inkA);

    // 2. Razor-thin luminous white-lavender crack lip + tight electric-violet fracture accent
    float distToLip = abs(pxFromEdge - shadowW);
    float whiteLip = 1.0 - smoothstep(0.55, 1.30, distToLip);
    float violetLip = (1.0 - smoothstep(1.10, 2.35, distToLip)) * (1.0 - whiteLip);

    float shimmer = 0.80 + 0.20 * sin(uTime * 5.2 + input.Color.b * 31.4 + input.Color.g * 9.0);
    float facetLight = 0.55 + 0.45 * input.Color.g;
    float specBase = saturate(facetLight * shimmer);
    float spec2 = specBase * specBase;

    // 3. Faceted dark-violet crystalline glass interior (ONLY inside Domain, strictly inside the lip)
    float insideLip = smoothstep(shadowW - 0.3, shadowW + 0.6, pxFromEdge);
    float crystNoise = tex2D(noiseSamp, input.TexCoords * 2.6 + float2(input.Color.b * 4.0, uTime * 0.08)).r;
    float3 crystRgb = lerp(float3(0.040, 0.008, 0.135), uColDeep * 0.85, facetLight * (0.65 + 0.35 * crystNoise))
                    + uColBright * (spec2 * 0.52)
                    + uColHot * (spec2 * spec2 * 0.42);
    float crystA = domainBlend * insideLip * (0.76 + 0.14 * facetLight);
    float4 crystLayer = float4(crystRgb * crystA, crystA);

    // Composite via exact Porter-Duff premultiplied Over: Crystal -> Ink Bevel -> Violet Lip -> White Lip
    float4 col = PremulOver(inkLayer, crystLayer);
    float violetA = violetLip * 0.90;
    col = PremulOver(float4(uColBright * (1.08 + 0.18 * shimmer) * violetA, violetA), col);
    float whiteA = whiteLip * 0.98;
    col = PremulOver(float4(uColHot * (1.22 + 0.22 * shimmer) * whiteA, whiteA), col);

    float masterA = saturate(uOpacity * input.Color.a);
    return col * masterA;
}

// ----------------------------------------------------------------------------
// CrossRiftOverlayTech: Sharp ink-black reality depth bevel, razor white-violet
// tear lip & expanding shockwave.
// Drawn over enemies (BeforePlayers); ZERO interior purple haze outside Domain!
// ----------------------------------------------------------------------------
float4 CrossRiftOverlayPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.975, 0.999, max(abs(p0.x), abs(p0.y)));

    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float shockProg = uPhase.z;
    float domainBlend = uPhase.w;

    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float openScale = lerp(0.12, 1.0, openEnv) * lerp(0.12, 1.0, closeEnv);
    float pinchCollapse = lerp(0.06, 1.0, closeEnv);

    float nShock = tex2D(noiseSamp, float2(p.x * 2.0 + uTime * 0.28 + uSeed, p.y * 2.0 - uSeed)).r;
    float sdf = EvalShatteredCrossSdf(p, openScale, pinchCollapse);
    float aa = max(fwidth(sdf), 0.0015);

    // 1. Sharp ink-black reality depth bevel just outside the tear lip (sdf > 0) + tight inner recess shadow
    float rimScale = lerp(0.45, 1.0, openScale);
    float outsideLip = smoothstep(-aa * 0.8, aa * 0.8, sdf);
    float outerInk = outsideLip * (1.0 - smoothstep(0.015 * rimScale, 0.032 * rimScale, sdf));
    float innerInk = (1.0 - outsideLip)
                   * (1.0 - smoothstep(0.004 * rimScale, 0.013 * rimScale, -sdf))
                   * saturate(1.0 - domainBlend * 0.65);
    float inkA = saturate(max(outerInk * 0.95, innerInk * 0.55));
    float4 col = float4(float3(0.004, 0.002, 0.010) * inkA, inkA);

    // 2. Razor-thin white-lavender crack lip & opposing chromatic noise-eroded seam glow along sdf == 0
    float dEdge = abs(sdf);
    float whiteW = max(0.0036 * rimScale, aa * 1.15);
    float violetW = max(0.0098 * rimScale, aa * 2.50);
    float whiteCrack = 1.0 - smoothstep(whiteW * 0.42, whiteW, dEdge);
    float violetLip = (1.0 - smoothstep(whiteW * 0.82, violetW, dEdge)) * (1.0 - whiteCrack);
    float seamSide = step(0.0, p.x * 0.581035 - p.y * 0.813878);
    float seamErode = smoothstep(0.28, 0.78, nShock);
    float3 seamTint = lerp(float3(0.52, 0.82, 1.25), float3(1.22, 0.28, 0.72), seamSide);

    // 3. Expanding violet shockwave ring on rip-open (ticks 6..26)
    float shockActive = step(0.001, shockProg) * (1.0 - step(0.999, shockProg));
    float shockEase = 1.0 - pow(max(saturate(1.0 - shockProg), 1e-4), 2.4);
    float shockR = lerp(0.24, 0.97, shockEase) + (nShock - 0.5) * 0.030;
    float shockDist = abs(r - shockR);
    float shockFade = (1.0 - smoothstep(0.35, 1.0, shockProg)) * smoothstep(0.0, 0.08, shockProg) * shockActive;
    float shockCrest = (1.0 - smoothstep(0.004, 0.015, shockDist)) * shockFade;
    float shockTrail = (1.0 - smoothstep(0.011, 0.052, shockDist)) * shockFade * (1.0 - shockCrest);

    // Exact Porter-Duff premultiplied Over (single-premultiplied): Ink Depth Bevel -> Violet Lip/Shock -> White Crack
    float boostRim = 1.0 + 0.28 * domainBlend;
    float violetA = saturate(max(violetLip * 0.92, shockTrail * 0.78));
    float3 violetPure = lerp(uColBright, seamTint, violetLip * seamErode * 0.42) * (1.14 * boostRim);
    col = PremulOver(float4(violetPure * violetA, violetA), col);

    float hotA = saturate(max(whiteCrack * 0.99, shockCrest * 0.95));
    float3 hotPure = uColHot * (1.25 * boostRim);
    col = PremulOver(float4(hotPure * hotA, hotA), col);

    float masterA = saturate(outerMask * uOpacity * input.Color.a);
    return col * masterA;
}

// ----------------------------------------------------------------------------
// VignetteTech: Subtle caster-only dark edge framing (clear center)
// ----------------------------------------------------------------------------
float4 VignettePS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float edge = smoothstep(0.36, 1.08, length(p));
    float alpha = edge * uOpacity * input.Color.a;
    float3 rgb = uColAbyss * 0.65;
    return float4(rgb * alpha, alpha);
}

technique ImpactShatterTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 ImpactShatterPS();
    }
}

technique MiniDomainPortalTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 MiniDomainPortalPS();
    }
}

technique PortalShardSkyTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PortalShardSkyPS();
    }
}

technique PortalShardCrystalTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PortalShardCrystalPS();
    }
}

technique CrossRiftOverlayTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 CrossRiftOverlayPS();
    }
}

technique VignetteTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 VignettePS();
    }
}
