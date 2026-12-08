// ============================================================================
// OctoboltRift.fx
// Crisp anime cel-shaded & split-depth shaders for the 70% Cross-Rift Finale:
//   - ImpactShatterTech    (F68-F70): High-contrast B&W jagged radial impact
//   - MiniDomainPortalTech (F71-F80): Purple Nihility Domain window inside sleek X-tear
//   - CrossRiftOverlayTech (F71-F80): Hairline fracture rim, void shards & orb flare
//   - VignetteTech         (F68-F70): Subtle 3-tick caster-only dark edge vignette
//
// 100% branchless ps_3_0 / vs_3_0 (FNA3D / MojoShader safe).
// Premultiplied alpha output for BlendState.AlphaBlend.
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uProgress;
float uSeed;
float uOpacity;
float uTilt;
float uDomainBoost;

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

// Evaluates one asymmetric concave razor-blade X-tear arm tapering to a true needle point
float EvalConcaveBladeArm(float2 q, float lenPos, float lenNeg, float baseWidth, float concavePow, float jitterNoise, float openScale, float pinchCollapse)
{
    float armLen = lerp(lenNeg, lenPos, step(0.0, q.x)) * openScale;
    float ax = abs(q.x);
    float t = saturate(ax / max(armLen, 0.001));

    // Smooth concave waist sweeping to 0 at tip (zero blunt end-cap) + fine triangular fracture serrations
    float coreW = baseWidth * pow(1.0 - t, concavePow);
    float tri = abs(frac(t * 4.2 + jitterNoise * 0.85) - 0.5) * 2.0 - 0.5;
    float notch = tri * (baseWidth * 0.24) * pow(1.0 - t, 1.45) * smoothstep(0.08, 0.24, t);
    float halfW = max(0.0, (coreW + notch) * openScale * pinchCollapse);

    float beyondTip = max(0.0, ax - armLen);
    float bodySdf = abs(q.y) - halfW;
    float tipSdf = length(float2(beyondTip, abs(q.y)));
    return lerp(bodySdf, tipSdf, step(armLen, ax));
}

// Shared exact asymmetric X-tear SDF used by BOTH MiniDomainPortalTech and CrossRiftOverlayTech
float EvalAsymmetricCrossSdf(float2 p, float openScale, float pinchCollapse, float nA, float nB)
{
    // Dominant longer diagonal (+35.5 deg) & sharper shorter counter-diagonal (-52.7 deg)
    float angA = 0.62;
    float angB = -0.92;
    float cA = cos(angA), sA = sin(angA);
    float cB = cos(angB), sB = sin(angB);
    float2 qA = float2(p.x * cA + p.y * sA, -p.x * sA + p.y * cA);
    float2 qB = float2(p.x * cB + p.y * sB, -p.x * sB + p.y * cB);

    float sdfA = EvalConcaveBladeArm(qA, 0.88, 0.74, 0.118, 2.25, nA, openScale, pinchCollapse);
    float sdfB = EvalConcaveBladeArm(qB, 0.68, 0.78, 0.086, 2.40, nB, openScale, pinchCollapse);

    float kWaist = 0.045 * openScale * pinchCollapse;
    float crossSdf = SmoothMin(sdfA, sdfB, kWaist);

    // Subtle central halo framing the event horizon orb
    float orbHaloR = 0.195 * openScale * lerp(0.55, 1.0, pinchCollapse);
    float orbHaloSdf = length(p) - orbHaloR;
    return SmoothMin(crossSdf, orbHaloSdf, kWaist * 0.85);
}

// ----------------------------------------------------------------------------
// ImpactShatterTech: F68 starburst -> F69-F70 crisp monochrome B&W shatter frame
// ----------------------------------------------------------------------------
float4 ImpactShatterPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float radialFade = 1.0 - smoothstep(0.62, 0.96, r);

    float theta = atan2(p.y, p.x);
    float nAng = tex2D(noiseSamp, float2(theta * 0.35 + uSeed, r * 0.25 + uSeed * 0.7)).r;

    // Phase 1 (0..0.34): Crisp 8-point white-violet polygonal starburst
    float burstMask = 1.0 - smoothstep(0.24, 0.38, uProgress);
    float starRay = pow(abs(cos(theta * 4.0)), 14.0);
    float burstShape = 1.0 - smoothstep(0.20 + starRay * 0.56, 0.26 + starRay * 0.60, r);
    float burstCore = 1.0 - smoothstep(0.12, 0.24, r);
    float3 burstCol = lerp(uColBright * 1.15, uColHot * 1.25, saturate(burstCore + starRay * 0.5));
    float burstAlpha = saturate(burstShape) * burstMask;

    // Phase 2 (0.24..1.0): Stark cel-contrasted B&W jagged radial shatter spikes
    float shatterMask = smoothstep(0.20, 0.34, uProgress) * (1.0 - smoothstep(0.76, 1.0, uProgress));
    float angStep = floor((theta + 3.14159265) * 3.8 + nAng * 1.6);
    float spikeRnd = Hash21(float2(angStep, floor(uSeed * 37.0)));
    float spikeLen = 0.26 + 0.62 * spikeRnd;
    float shardEdge = abs(frac((theta + 3.14159265) * 3.8 / 6.2831853 * 2.0) - 0.5) * 2.0;
    float whiteNeedle = (1.0 - smoothstep(spikeLen - 0.08, spikeLen, r))
                      * (1.0 - smoothstep(0.22, 0.38, shardEdge + r * 0.35));

    // Two tapered asymmetric X-cut razor diagonals aligned to 0.62 and -0.92 rad
    float cA = cos(0.62), sA = sin(0.62);
    float cB = cos(-0.92), sB = sin(-0.92);
    float2 qA = float2(p.x * cA + p.y * sA, -p.x * sA + p.y * cA);
    float2 qB = float2(p.x * cB + p.y * sB, -p.x * sB + p.y * cB);
    float wTaperA = 0.022 * saturate(1.0 - abs(qA.x) / 0.88);
    float wTaperB = 0.018 * saturate(1.0 - abs(qB.x) / 0.78);
    float xA = (1.0 - smoothstep(wTaperA * 0.4, wTaperA * 1.1 + 0.004, abs(qA.y))) * (1.0 - smoothstep(0.76, 0.88, abs(qA.x)));
    float xB = (1.0 - smoothstep(wTaperB * 0.4, wTaperB * 1.1 + 0.004, abs(qB.y))) * (1.0 - smoothstep(0.66, 0.78, abs(qB.x)));
    float whiteMask = saturate(max(whiteNeedle, max(xA, xB)));

    // Ink-black impact silhouette spikes behind the white rays
    float inkSpike = (1.0 - smoothstep(spikeLen + 0.05, spikeLen + 0.14, r))
                   * (1.0 - smoothstep(0.45, 0.68, shardEdge + r * 0.22));
    float coreVoid = 1.0 - smoothstep(0.11, 0.16, r);
    float blackMask = saturate(max(inkSpike, coreVoid)) * (1.0 - whiteMask);

    float3 bwRgb = lerp(float3(0.015, 0.008, 0.035), float3(1.12, 1.08, 1.18), whiteMask);
    float bwAlpha = saturate(max(whiteMask, blackMask * 0.92)) * shatterMask;

    float3 rgb = lerp(bwRgb, burstCol, burstMask * (1.0 - shatterMask * 0.65));
    float alpha = saturate(max(burstAlpha, bwAlpha)) * radialFade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// MiniDomainPortalTech: Sleek purple Nihility Domain window inside asymmetric X-tear
// Rendered behind enemies (NPCsOverTiles) when main Domain is not active
// ----------------------------------------------------------------------------
float4 MiniDomainPortalPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.90, 0.99, r);

    float openEnv = smoothstep(0.0, 0.12, uProgress);
    float closeEnv = 1.0 - smoothstep(0.72, 1.0, uProgress);
    float openScale = lerp(0.42, 1.0, openEnv) * lerp(0.30, 1.0, closeEnv);
    float pinchCollapse = lerp(0.10, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.80, 1.0, uProgress);

    float nA = tex2D(noiseSamp, float2(p.x * 2.1 + uTime * 0.35 + uSeed, p.y * 2.1 - uSeed)).r;
    float nB = tex2D(noiseSamp, float2(p.x * 2.1 - uTime * 0.35 - uSeed, p.y * 2.1 + uSeed)).r;
    float sdf = EvalAsymmetricCrossSdf(p, openScale, pinchCollapse, nA, nB);
    float insideTear = 1.0 - smoothstep(-0.008, 0.006, sdf);

    // Subtle reflective purple water floor below equator (BlackHoleSky-inspired)
    float isWater = step(0.0, p.y);
    float waterDepth = max(p.y, 0.0);
    float rippleX = sin(waterDepth * 42.0 - uTime * 4.5) * 0.018 * saturate(waterDepth * 3.0);
    float2 skyP = float2(p.x + rippleX * isWater, lerp(p.y, -waterDepth * 0.92, isWater));

    // Rich purple Nihility sky & nebula inside the tear
    float neb1 = tex2D(noiseSamp, skyP * 1.45 + float2(uTime * 0.14, -uTime * 0.10) + uSeed).r;
    float neb2 = tex2D(noiseSamp, skyP * 2.85 - float2(uTime * 0.20, uTime * 0.14) - uSeed * 0.5).r;
    float nebCloud = pow(saturate(neb1 * neb2 * 2.25), 1.45);

    // Two-scale crisp pinpoint stars
    float2 cellA = floor(skyP * 16.0 + uSeed * 11.0);
    float2 locA = frac(skyP * 16.0 + uSeed * 11.0) - 0.5;
    float rndA = Hash21(cellA);
    float starA = (1.0 - smoothstep(0.08, 0.18, length(locA))) * step(0.83, rndA)
                * (0.65 + 0.35 * sin(uTime * 7.5 + rndA * 62.8));

    float2 cellB = floor(skyP * 29.0 - uSeed * 7.0);
    float2 locB = frac(skyP * 29.0 - uSeed * 7.0) - 0.5;
    float rndB = Hash21(cellB);
    float starB = (1.0 - smoothstep(0.06, 0.15, length(locB))) * step(0.89, rndB);

    // Central Event Horizon Black Hole (BlackHoleSky-style upward lensing + purple photon ring)
    float coreScale = lerp(0.45, 1.0, openEnv) * lerp(0.28, 1.0, closeEnv);
    float orbR = 0.195 * coreScale;
    float skyR = length(skyP);
    float edgeDist = skyR - orbR;
    float outsideCore = smoothstep(-0.006, 0.008, edgeDist);
    float upFactor = saturate(-skyP.y / max(skyR, 0.001));
    float topFlare = pow(upFactor, 1.65) * 0.45;

    float innerRim = exp(-max(edgeDist, 0.0) * (34.0 - topFlare * 10.0)) * (1.75 + topFlare * 0.7);
    float purpleBloom = exp(-max(edgeDist, 0.0) * 7.5) * (0.58 + 0.22 * neb1 + topFlare * 0.4);
    float outerDist = skyR - (orbR + 0.075 + topFlare * 0.03);
    float outerRing = exp(-(outerDist * outerDist) / 0.00042) * (0.48 + topFlare * 0.35);

    // Slightly tilted asymmetric equatorial razor-needle lensing streak + water horizon seam
    float cEq = cos(0.15), sEq = sin(0.15);
    float2 pEq = float2(p.x * cEq + p.y * sEq, -p.x * sEq + p.y * cEq);
    float eqY = abs(pEq.y) * 7.0;
    float eqX = abs(pEq.x) / max(orbR * 2.75, 0.01);
    float eqStreak = (1.0 - smoothstep(0.03, 0.12, eqY)) * (1.0 - smoothstep(0.68, 1.02, eqX));
    float horizonSeam = exp(-abs(p.y) * 52.0) * 0.40 * outsideCore;

    float3 purpleBase = float3(0.035, 0.008, 0.11);
    float3 skyRgb = purpleBase
                  + uColDeep * (nebCloud * 1.10 + purpleBloom * 0.85)
                  + uColBright * (pow(nebCloud, 1.9) * 0.80 + purpleBloom * 0.95 + outerRing * 0.95 + horizonSeam)
                  + uColHot * (innerRim * 1.10 + (starA + starB * 0.75) * 1.45);

    skyRgb *= lerp(1.0, 0.68, isWater);

    float3 orbVoid = float3(0.005, 0.001, 0.014);
    float3 finalRgb = lerp(orbVoid, skyRgb, outsideCore)
                    + uColHot * (eqStreak * 1.25)
                    + uColBright * (eqStreak * 0.55);

    float finalAlpha = insideTear * outerMask * fade * uOpacity * input.Color.a;
    return float4(finalRgb * finalAlpha, finalAlpha);
}

// ----------------------------------------------------------------------------
// CrossRiftOverlayTech: Hairline cel-edged fracture rim, jittered micro-shards & orb flare
// Drawn in foreground over enemies (aligned pixel-exact with MiniDomainPortalTech)
// ----------------------------------------------------------------------------
float4 CrossRiftOverlayPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.90, 0.99, r);

    float openEnv = smoothstep(0.0, 0.12, uProgress);
    float closeEnv = 1.0 - smoothstep(0.72, 1.0, uProgress);
    float openScale = lerp(0.42, 1.0, openEnv) * lerp(0.30, 1.0, closeEnv);
    float pinchCollapse = lerp(0.10, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.80, 1.0, uProgress);

    float nA = tex2D(noiseSamp, float2(p.x * 2.1 + uTime * 0.35 + uSeed, p.y * 2.1 - uSeed)).r;
    float nB = tex2D(noiseSamp, float2(p.x * 2.1 - uTime * 0.35 - uSeed, p.y * 2.1 + uSeed)).r;
    float sdf = EvalAsymmetricCrossSdf(p, openScale, pinchCollapse, nA, nB);

    // Crisp hairline cel-edged fracture rim along sdf == 0
    float dEdge = abs(sdf);
    float whiteCrack = 1.0 - smoothstep(0.004, 0.013, dEdge);
    float violetRim  = (1.0 - smoothstep(0.013, 0.028, dEdge)) * (1.0 - whiteCrack);
    float blackRim   = (1.0 - smoothstep(0.028, 0.042, dEdge)) * (1.0 - saturate(whiteCrack + violetRim));

    // Hash-jittered floating diamond void micro-shards outside the asymmetric tear arms
    float2 shardCoord = p * 12.5 + float2(uSeed * 9.0, -uProgress * 0.85);
    float2 shardCell = floor(shardCoord);
    float shardRnd = Hash21(shardCell);
    float2 shardJitter = float2(Hash21(shardCell + 13.7), Hash21(shardCell + 29.3)) - 0.5;
    float2 shardLoc = frac(shardCoord) - 0.5 - shardJitter * 0.45;
    float shardActive = step(0.86, shardRnd) * step(0.03, sdf) * (1.0 - smoothstep(0.18, 0.32, sdf));
    float shardDia = abs(shardLoc.x) * 1.55 + abs(shardLoc.y) * 0.90;
    float shardCore = (1.0 - smoothstep(0.11, 0.18, shardDia)) * shardActive;
    float shardRim  = (1.0 - smoothstep(0.18, 0.25, shardDia)) * shardActive * (1.0 - shardCore);

    // Foreground black-hole photon ring + slightly tilted asymmetric lensing needle
    float coreScale = lerp(0.45, 1.0, openEnv) * lerp(0.28, 1.0, closeEnv);
    float orbR = 0.195 * coreScale;
    float ringDist = abs(r - orbR);
    float orbCore = (1.0 - smoothstep(orbR - 0.009, orbR + 0.005, r)) * uDomainBoost;
    float photonWhite = 1.0 - smoothstep(0.006, 0.017, ringDist);
    float photonViolet = (1.0 - smoothstep(0.016, 0.042, ringDist)) * (1.0 - photonWhite);

    float cEq = cos(0.15), sEq = sin(0.15);
    float2 pEq = float2(p.x * cEq + p.y * sEq, -p.x * sEq + p.y * cEq);
    float eqY = abs(pEq.y) * 7.0;
    float eqX = abs(pEq.x) / max(orbR * 2.85, 0.01);
    float eqNeedle = (1.0 - smoothstep(0.025, 0.095, eqY)) * (1.0 - smoothstep(0.70, 1.02, eqX));

    float boostRim = 1.0 + 0.35 * uDomainBoost;
    float boostRing = 0.55 + 0.65 * uDomainBoost;

    float3 rgb = float3(0.010, 0.003, 0.024) * saturate(blackRim + shardCore + orbCore)
               + uColBright * (violetRim * 1.05 * boostRim + shardRim * 0.90 + photonViolet * boostRing + eqNeedle * 0.50)
               + uColHot * (whiteCrack * 1.20 * boostRim + photonWhite * boostRing + eqNeedle * 1.25);

    float alpha = saturate(max(max(whiteCrack, max(violetRim * 0.92, blackRim * 0.85)),
                               max(max(shardCore * 0.95, shardRim * 0.80),
                                   max(orbCore * 0.92, max(photonWhite * boostRing, max(photonViolet * 0.75 * boostRing, eqNeedle * 0.90))))))
                * outerMask * fade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// VignetteTech: Subtle 3-tick caster-only dark edge framing (clear center)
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
