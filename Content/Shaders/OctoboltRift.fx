// ============================================================================
// OctoboltRift.fx
// Boss-scale shattered reality cross-rift shaders for the Octobolt Finale:
//   - ImpactShatterTech    (T1-T6):   Bold B&W/violet X-cut impact + speed-lines
//   - MiniDomainPortalTech   (T5-T120): Purple Nihility Black Hole cosmos in X-tear
//   - PortalShardSkyTech     (T5-T120): Behind-NPC detached shard sky windows
//   - PortalShardCrystalTech (T5-T120): Over-NPC shard fracture rims & crystal glass
//   - CrossRiftOverlayTech   (T5-T120): Shattered X-rim, shockwave & lensing glare
//   - VignetteTech           (T1-T5):   Subtle caster-only dark edge vignette
//
// 100% branchless ps_3_0 / vs_3_0 (FNA3D / MojoShader safe, < 512 slots/pass).
// Premultiplied alpha output for BlendState.AlphaBlend.
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uProgress;
float uSeed;
float uOpacity;
float uTilt;
float4 uPhase;      // x = openEnv (0..1.05), y = collapseT (0..1), z = shockProg (0..1), w = domainBlend (0..1)

float3 uColHot;
float3 uColBright;
float3 uColDeep;
float3 uColAbyss;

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

// Evaluates one jagged shattered-glass X-tear arm tapering to a razor needle tip.
// Uses static deterministic angular notches (asymmetric across top/bottom & +/- ends)
// so glass fracture edges stay razor-crisp rather than crawling with scrolling noise.
float EvalShatteredBladeArm(float2 q, float lenPos, float lenNeg, float baseWidth, float seedOff, float openScale, float pinchCollapse)
{
    float sideX = step(0.0, q.x);
    float sideY = step(0.0, q.y);
    float armLen = lerp(lenNeg, lenPos, sideX) * openScale;
    float ax = abs(q.x);
    float t = saturate(ax / max(armLen, 0.001));
    float omt = 1.0 - t;

    // Fast concave blade taper (1-t)^1.5 + asymmetric crystalline sawtooth notches
    float coreW = baseWidth * omt * sqrt(max(omt, 0.0001));
    float ph = seedOff + sideX * 0.37 + sideY * 0.61;
    float saw = abs(frac(t * 4.2 + ph) - 0.5) * 2.0 - 0.5;
    float notch = saw * (baseWidth * 0.22) * omt * smoothstep(0.08, 0.24, t);
    float halfW = max(0.0, (coreW + notch) * openScale * pinchCollapse);

    float beyondTip = max(0.0, ax - armLen);
    float bodySdf = abs(q.y) - halfW;
    float tipSdf = length(float2(beyondTip, abs(q.y)));
    return lerp(bodySdf, tipSdf, step(armLen, ax));
}

// Shared shattered X-tear SDF: broad jagged X-arms + angular faceted central opening
float EvalShatteredCrossSdf(float2 p, float openScale, float pinchCollapse)
{
    // Dominant sweeping diagonal (+35.5 deg) & sharper counter-diagonal (-52.7 deg)
    float2 qA = float2(p.x * 0.813878 + p.y * 0.581035, -p.x * 0.581035 + p.y * 0.813878);
    float2 qB = float2(p.x * 0.605820 - p.y * 0.795601,  p.x * 0.795601 + p.y * 0.605820);

    float sdfA = EvalShatteredBladeArm(qA, 0.95, 0.85, 0.242, uSeed * 1.7, openScale, pinchCollapse);
    float sdfB = EvalShatteredBladeArm(qB, 0.81, 0.87, 0.205, uSeed * 2.9 + 0.43, openScale, pinchCollapse);

    float kWaist = 0.072 * openScale * pinchCollapse;
    float crossSdf = SmoothMin(sdfA, sdfB, kWaist);

    // Angular faceted central cavity (~0.375 radius) framing the ~0.168 event horizon + halo + disk
    // Uses algebraic Chebyshev harmonics (cos4/sin4/cos5) instead of atan2+trig to keep ps_3_0 lean.
    float pLen = length(p);
    float2 u1 = p / max(pLen, 0.0001);
    float2 u2 = float2(u1.x * u1.x - u1.y * u1.y, 2.0 * u1.x * u1.y);
    float2 u4 = float2(u2.x * u2.x - u2.y * u2.y, 2.0 * u2.x * u2.y);
    float sin5 = u4.y * u1.x + u4.x * u1.y;
    float cos5 = u4.x * u1.x - u4.y * u1.y;
    float seedMix = frac(uSeed * 3.7) * 2.0 - 1.0;
    float facet = 1.0 + 0.088 * (u4.x * 0.90 + u4.y * 0.43) + 0.055 * (sin5 * seedMix + cos5 * (1.0 - abs(seedMix)));
    float cavityR = 0.375 * facet * openScale * lerp(0.18, 1.0, pinchCollapse);
    float cavitySdf = pLen - cavityR;

    return SmoothMin(crossSdf, cavitySdf, kWaist * 0.85);
}

// Full BlackHoleSky-faithful Purple Nihility Cosmos (shared by X-tear portal AND detached portal shards)
float3 EvalPurpleCosmos(float2 pWorld, float orbScale)
{
    // Subtle reflective violet water horizon below the equator (pWorld.y > 0)
    float isWater = step(0.0, pWorld.y);
    float waterDepth = max(pWorld.y, 0.0);
    float rippleX = sin(waterDepth * 56.0 - uTime * 3.8) * 0.014 * saturate(waterDepth * 3.5);
    float2 uv = float2(pWorld.x + rippleX * isWater, lerp(pWorld.y, -waterDepth * 0.90, isWater));

    float dist = length(uv);
    float angle = atan2(uv.y, uv.x);

    // Pitch-black event horizon + upward gravitational lensing halo (BlackHoleSky-faithful)
    float orbR = 0.168 * max(orbScale, 0.12);
    float edgeDist = dist - orbR;
    float outsideCore = smoothstep(-0.005, 0.008, edgeDist);

    float upFactor = saturate(-uv.y / max(dist, 0.001));
    float topFlare = upFactor * sqrt(max(upFactor, 0.0001)) * 0.50;

    float2 polarUV = float2(angle * 0.15915494 + 0.5 + uTime * 0.045 + uSeed, dist * 1.9 - uTime * 0.09);
    float polarN = tex2D(noiseSamp, polarUV).r;

    // Blazing lavender-white photon ring + electric-violet bloom + secondary outer lensing ring
    float posEdge = max(edgeDist, 0.0);
    float innerRim = exp(-posEdge * (34.0 - topFlare * 10.0)) * (1.92 + topFlare * 0.85);
    float wideBloom = exp(-posEdge * 6.0) * (0.72 + 0.28 * polarN + topFlare * 0.48);

    float outerDist = dist - (orbR + (0.066 + topFlare * 0.028) * max(orbScale, 0.12));
    float outerDenom = max(0.00048 * orbScale * orbScale, 0.00008);
    float outerRing = exp(-(outerDist * outerDist) / outerDenom) * (0.60 + topFlare * 0.45);

    // Deep indigo-purple nebula wisps (2-octave scrolling cosmic clouds, boosted slightly in outer shard field)
    float neb1 = tex2D(noiseSamp, uv * 1.35 + float2(uTime * 0.065, -uTime * 0.045) + uSeed).r;
    float neb2 = tex2D(noiseSamp, uv * 2.75 - float2(uTime * 0.105, uTime * 0.075) - uSeed * 0.6).r;
    float nebRaw = saturate(neb1 * neb2 * 2.55);
    float nebCloud = nebRaw * sqrt(max(nebRaw, 0.0001));
    float ridgeRaw = saturate(1.0 - abs(neb1 - 0.5) * 2.1);
    float nebRidge = ridgeRaw * ridgeRaw * neb2;
    float outerNebBoost = 1.0 + 0.35 * smoothstep(0.35, 0.85, dist);

    // Two-scale twinkling pinpoint stars
    float2 sA = uv * 13.0 + uSeed * 11.0;
    float rndA = Hash21(floor(sA));
    float starA = (1.0 - smoothstep(0.06, 0.17, length(frac(sA) - 0.5))) * step(0.81, rndA)
                * (0.62 + 0.38 * sin(uTime * 6.5 + rndA * 62.8));

    float2 sB = uv * 24.0 - uSeed * 7.0;
    float rndB = Hash21(floor(sB));
    float starB = (1.0 - smoothstep(0.05, 0.15, length(frac(sB) - 0.5))) * step(0.86, rndB)
                * (0.70 + 0.30 * cos(uTime * 4.8 + rndB * 51.4));

    // Tilted swirling electric-violet accretion disk + horizontal glare streak
    float2 pDisk = float2(pWorld.x * 0.990216 + pWorld.y * 0.139543, -pWorld.x * 0.139543 + pWorld.y * 0.990216);
    float dEllR = length(float2(pDisk.x, pDisk.y * 3.55));
    float swirl1 = tex2D(noiseSamp, float2(pDisk.x * 1.45 + uTime * 0.24 + uSeed, dEllR * 2.2 - uTime * 0.22)).r;

    float diskBand = exp(-abs(dEllR - orbR * 1.48) * 13.5) * (0.55 + 0.68 * swirl1);
    float diskOuter = exp(-abs(dEllR - orbR * 2.08) * 9.0) * (0.34 + 0.55 * neb2);
    float frontMask = smoothstep(-0.025, 0.040, pDisk.y);
    float accretion = (diskBand + diskOuter * 0.72) * lerp(outsideCore, 1.0, frontMask * 0.86);

    float glareY = abs(pDisk.y) * 9.2;
    float glareX = abs(pDisk.x) / max(orbR * 3.45, 0.02);
    float glareStreak = exp(-glareY * 4.2) * (1.0 - smoothstep(0.54, 1.04, glareX)) * (0.76 + 0.24 * swirl1);
    float glareCore = (1.0 - smoothstep(0.02, 0.10, glareY)) * (1.0 - smoothstep(0.62, 1.02, glareX));

    // Subtle reflective water horizon seam glow
    float horizonSeam = exp(-abs(pWorld.y) * 56.0) * 0.50 * outsideCore;

    float3 baseVoid = float3(0.032, 0.007, 0.105);
    float3 skyRgb = baseVoid
                  + uColDeep * ((nebCloud * 1.32 + nebRidge * 0.92) * outerNebBoost + wideBloom * 0.92)
                  + uColBright * ((nebCloud * nebCloud * 0.95 + nebRidge * 0.68) * outerNebBoost + wideBloom * 0.98 + outerRing * 1.08 + horizonSeam * 0.88)
                  + uColHot * (innerRim * 1.15 + outerRing * 0.28 + horizonSeam * 0.35)
                  + float3(0.96, 0.90, 1.08) * (starA * 1.55)
                  + float3(0.78, 0.64, 1.04) * (starB * 1.15);

    skyRgb *= lerp(1.0, 0.64, isWater);

    float3 orbVoid = float3(0.004, 0.001, 0.012);
    return lerp(orbVoid, skyRgb, outsideCore)
         + uColBright * (accretion * 1.05 + glareStreak * 0.56)
         + uColHot * (accretion * 0.36 + glareCore * 1.25 + glareStreak * 0.32);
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

    float theta = atan2(p.y, p.x);
    float nAng = tex2D(noiseSamp, float2(theta * 0.42 + uSeed, r * 0.28 + uSeed * 0.7)).r;

    // Phase 1 (0..0.38): Explosive white-lavender 8-point starburst flash
    float burstMask = 1.0 - smoothstep(0.22, 0.42, uProgress);
    float starRay = pow(abs(cos(theta * 4.0)), 12.0);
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
// MiniDomainPortalTech: Purple Nihility Black Hole cosmos inside shattered X-tear
// Rendered behind enemies (NPCsOverTiles) and smoothly cross-faded out inside Domain
// ----------------------------------------------------------------------------
float4 MiniDomainPortalPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.955, 0.998, max(abs(p0.x), abs(p0.y)));

    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float openScale = lerp(0.12, 1.0, openEnv) * lerp(0.12, 1.0, closeEnv);
    float pinchCollapse = lerp(0.06, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.78, 1.0, collapseT);

    float sdf = EvalShatteredCrossSdf(p, openScale, pinchCollapse);
    float insideTear = 1.0 - smoothstep(-0.007, 0.005, sdf);

    float orbScale = lerp(0.32, 1.0, saturate(openEnv)) * lerp(0.18, 1.0, closeEnv);
    float3 cosmosRgb = EvalPurpleCosmos(p0, orbScale);

    // Subtle inner electric-violet fracture glow right inside the tear rim
    float innerEdgeGlow = exp(-max(-sdf, 0.0) * 28.0) * insideTear;
    float3 finalRgb = cosmosRgb + uColBright * (innerEdgeGlow * 0.55) + uColHot * (innerEdgeGlow * innerEdgeGlow * 0.35);

    float finalAlpha = insideTear * outerMask * fade * uOpacity * input.Color.a;
    return float4(finalRgb * finalAlpha, finalAlpha);
}

// ----------------------------------------------------------------------------
// PortalShardSkyTech: Behind-NPC detached shard windows into Purple Cosmos
//   input.TexCoords = world-aligned sky coord (worldPos - riftCenter) / visualHalf
//   input.Color.r   = 0 on polygon outer edge -> 1 at polygon centroid
//   input.Color.g   = triangle facet specular value (0..1)
//   input.Color.b   = per-shard shimmer phase (0..1)
//   input.Color.a   = per-shard opacity (0..1)
// ----------------------------------------------------------------------------
float4 PortalShardSkyPS(PSInput input) : COLOR0
{
    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float domainBlend = uPhase.w;
    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float orbScale = lerp(0.32, 1.0, saturate(openEnv)) * lerp(0.18, 1.0, closeEnv);

    float edgeGrad = max(length(float2(ddx(input.Color.r), ddy(input.Color.r))), 0.0020);
    float pxFromEdge = input.Color.r / edgeGrad;
    float edgeAA = smoothstep(0.0, 0.65, pxFromEdge);

    float shimmer = 0.72 + 0.28 * sin(uTime * 5.2 + input.Color.b * 31.4 + input.Color.g * 9.0);
    float facetLight = 0.55 + 0.45 * input.Color.g;
    float glassSheen = (facetLight * shimmer) * (facetLight * shimmer) * 0.22;

    float3 skyRgb = EvalPurpleCosmos(input.TexCoords, orbScale)
                  + uColBright * (glassSheen * 0.45)
                  + uColHot * (glassSheen * 0.30);

    float outAlpha = saturate(1.0 - domainBlend) * uOpacity * input.Color.a * edgeAA;
    return float4(skyRgb * outAlpha, outAlpha);
}

// ----------------------------------------------------------------------------
// PortalShardCrystalTech: Over-NPC fracture rims (always) + crystal glass (Domain)
// Exact Porter-Duff premultiplied Over keeps outside-Domain rims luminous & pure.
// ----------------------------------------------------------------------------
float4 PortalShardCrystalPS(PSInput input) : COLOR0
{
    float domainBlend = uPhase.w;

    // Resolution-independent Euclidean pixel distance from polygon perimeter
    float edgeGrad = max(length(float2(ddx(input.Color.r), ddy(input.Color.r))), 0.0020);
    float pxFromEdge = input.Color.r / edgeGrad;
    float edgeAA = smoothstep(0.0, 0.65, pxFromEdge);

    // Razor glass fracture rim bands
    float outerWhiteRim = 1.0 - smoothstep(1.2, 2.4, pxFromEdge);
    float innerVioletRim = (1.0 - smoothstep(2.2, 5.0, pxFromEdge)) * (1.0 - outerWhiteRim);
    float rimMask = saturate(outerWhiteRim + innerVioletRim);

    float shimmer = 0.72 + 0.28 * sin(uTime * 5.2 + input.Color.b * 31.4 + input.Color.g * 9.0);
    float facetLight = 0.55 + 0.45 * input.Color.g;
    float specBase = saturate(facetLight * shimmer);
    float spec2 = specBase * specBase;

    // Faceted dark-violet crystalline glass interior (visible inside Domain)
    float crystNoise = tex2D(noiseSamp, input.TexCoords * 2.6 + float2(input.Color.b * 4.0, uTime * 0.08)).r;
    float3 crystalInteriorRgb = lerp(float3(0.045, 0.010, 0.145), uColDeep * 0.88, facetLight * (0.65 + 0.35 * crystNoise))
                              + uColBright * (spec2 * 0.54)
                              + uColHot * (spec2 * spec2 * 0.44);
    float crystA = domainBlend * (0.74 + 0.14 * facetLight);

    // Pure un-weighted fracture rim color composited OVER crystal interior via Porter-Duff Over
    float3 pureRimRgb = lerp(uColBright * (1.08 + 0.22 * shimmer), uColHot * (1.22 + 0.25 * shimmer), outerWhiteRim);
    float rimA = rimMask * 0.96;

    float3 fgPremul = pureRimRgb * rimA + crystalInteriorRgb * crystA * (1.0 - rimA);
    float fgA = rimA + crystA * (1.0 - rimA);
    float masterA = uOpacity * input.Color.a * edgeAA;
    return float4(fgPremul * masterA, fgA * masterA);
}

// ----------------------------------------------------------------------------
// CrossRiftOverlayTech: Shattered X-rim, expanding violet shockwave & lensing glare
// Drawn over enemies (BeforePlayers); NO solid center orb or ghost ring inside Domain!
// ----------------------------------------------------------------------------
float4 CrossRiftOverlayPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.955, 0.998, max(abs(p0.x), abs(p0.y)));

    float openEnv = uPhase.x;
    float collapseT = uPhase.y;
    float shockProg = uPhase.z;
    float domainBlend = uPhase.w;

    float closeEnv = 1.0 - smoothstep(0.0, 0.92, collapseT);
    float openScale = lerp(0.12, 1.0, openEnv) * lerp(0.12, 1.0, closeEnv);
    float pinchCollapse = lerp(0.06, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.78, 1.0, collapseT);

    float nShock = tex2D(noiseSamp, float2(p.x * 2.0 + uTime * 0.28 + uSeed, p.y * 2.0 - uSeed)).r;
    float sdf = EvalShatteredCrossSdf(p, openScale, pinchCollapse);

    // Crisp cel-shaded 3-band shattered fracture rim scaling smoothly down on collapse
    float rimScale = lerp(0.45, 1.0, openScale);
    float dEdge = abs(sdf);
    float whiteCrack = 1.0 - smoothstep(0.0028 * rimScale, 0.0085 * rimScale, dEdge);
    float violetRim  = (1.0 - smoothstep(0.0085 * rimScale, 0.0210 * rimScale, dEdge)) * (1.0 - whiteCrack);
    float blackRim   = (1.0 - smoothstep(0.0210 * rimScale, 0.0310 * rimScale, dEdge)) * (1.0 - saturate(whiteCrack + violetRim));

    // Expanding violet shockwave ring on rip-open (ticks 6..26)
    float shockActive = step(0.001, shockProg) * (1.0 - step(0.999, shockProg));
    float shockEase = 1.0 - pow(saturate(1.0 - shockProg), 2.4);
    float shockR = lerp(0.20, 0.96, shockEase) + (nShock - 0.5) * 0.032;
    float shockDist = abs(r - shockR);
    float shockFade = (1.0 - smoothstep(0.35, 1.0, shockProg)) * smoothstep(0.0, 0.08, shockProg) * shockActive;
    float shockCrest = (1.0 - smoothstep(0.004, 0.016, shockDist)) * shockFade;
    float shockTrail = (1.0 - smoothstep(0.012, 0.055, shockDist)) * shockFade * (1.0 - shockCrest);

    // Subtle over-NPC photon shimmer ONLY outside Domain (skipped inside Domain so center has zero ghost orb ring!)
    float orbScale = lerp(0.32, 1.0, saturate(openEnv)) * lerp(0.18, 1.0, closeEnv);
    float orbR = 0.168 * orbScale;
    float outsideDom = saturate(1.0 - domainBlend);
    float ringDist = abs(length(p0) - orbR);
    float photonShimmer = (1.0 - smoothstep(0.004, 0.013, ringDist)) * 0.24 * outsideDom;
    float photonHalo = (1.0 - smoothstep(0.013, 0.034, ringDist)) * (1.0 - photonShimmer) * 0.18 * outsideDom;

    // Tilted equatorial lensing glare needle (kept clean both outside & inside Domain)
    float2 pEq = float2(p0.x * 0.990216 + p0.y * 0.139543, -p0.x * 0.139543 + p0.y * 0.990216);
    float eqY = abs(pEq.y) * 8.5;
    float eqX = abs(pEq.x) / max(orbR * 3.35, 0.02);
    float eqNeedle = (1.0 - smoothstep(0.020, 0.095, eqY)) * (1.0 - smoothstep(0.64, 1.02, eqX));

    // Inside Domain: amplify X-fracture rim & tilted lensing glare while keeping center 100% transparent
    float boostRim = 1.0 + 0.30 * domainBlend;
    float eqBoost = 0.65 + 0.45 * domainBlend;

    float3 rgb = float3(0.010, 0.003, 0.024) * blackRim
               + uColBright * (violetRim * 1.12 * boostRim + shockTrail * 1.15 + photonHalo * 0.90 + eqNeedle * 0.55 * eqBoost)
               + uColHot * (whiteCrack * 1.25 * boostRim + shockCrest * 1.30 + photonShimmer * 0.85 + eqNeedle * 1.20 * eqBoost);

    float alpha = saturate(max(max(whiteCrack, max(violetRim * 0.94, blackRim * 0.85)),
                               max(max(shockCrest * 0.95, shockTrail * 0.78),
                                   max(max(photonShimmer, photonHalo * 0.70), eqNeedle * 0.82 * eqBoost))))
                * outerMask * fade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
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
