// ============================================================================
// OctoboltRift.fx
// Crisp anime cel-shaded & split-depth shaders for the 70% Cross-Rift Finale:
//   - ImpactShatterTech    (F68-F70): High-contrast B&W jagged radial impact
//   - MiniDomainPortalTech (F71-F80): Purple Nihility Domain window inside X-tear
//   - CrossRiftOverlayTech (F71-F80): Cel-edged fracture rim, black shards & orb flare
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

// Evaluates one concave flaring X-tear arm with stepped anime fracture notches
float EvalRiftArm(float2 q, float jitterNoise, float openScale, float pinchCollapse)
{
    float lenX = 0.94 * openScale;
    float ax = abs(q.x);
    float t = saturate(ax / max(lenX, 0.01));

    // Concave star-waist curving sharply into needle points (F71-F80 silhouette)
    float steppedNotch = (floor(jitterNoise * 5.0) / 5.0 - 0.5) * 0.048 * (1.0 - t * 0.65);
    float halfW = (0.20 * pow(1.0 - t, 1.70) + 0.018 * (1.0 - t) + steppedNotch) * openScale * pinchCollapse;
    float endCap = smoothstep(lenX, lenX - 0.055, ax);
    return (abs(q.y) - max(halfW, 0.002)) + (1.0 - endCap) * 0.38;
}

// Shared exact X-tear SDF used by BOTH MiniDomainPortalTech and CrossRiftOverlayTech
float EvalJaggedCrossSdf(float2 p, float openScale, float pinchCollapse, float nA, float nB)
{
    float angA = 0.49;
    float angB = -0.54;
    float cA = cos(angA), sA = sin(angA);
    float cB = cos(angB), sB = sin(angB);
    float2 qA = float2(p.x * cA + p.y * sA, -p.x * sA + p.y * cA);
    float2 qB = float2(p.x * cB + p.y * sB, -p.x * sB + p.y * cB);

    float sdfA = EvalRiftArm(qA, nA, openScale, pinchCollapse);
    float sdfB = EvalRiftArm(qB, nB, openScale, pinchCollapse);
    return min(sdfA, sdfB);
}

// ----------------------------------------------------------------------------
// ImpactShatterTech: F68 starburst -> F69-F70 crisp monochrome B&W shatter frame
// ----------------------------------------------------------------------------
float4 ImpactShatterPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    float radialFade = 1.0 - smoothstep(0.62, 0.98, r);

    float theta = atan2(p.y, p.x) - uTilt;
    float nAng = tex2D(noiseSamp, float2(theta * 0.35 + uSeed, r * 0.25 + uSeed * 0.7)).r;

    // Phase 1 (0..0.34): Crisp 8-point white-violet polygonal starburst
    float burstMask = 1.0 - smoothstep(0.24, 0.38, uProgress);
    float starRay = pow(abs(cos(theta * 4.0)), 14.0);
    float burstShape = 1.0 - smoothstep(0.22 + starRay * 0.62, 0.28 + starRay * 0.66, r);
    float burstCore = 1.0 - smoothstep(0.14, 0.26, r);
    float3 burstCol = lerp(uColBright * 1.15, uColHot * 1.25, saturate(burstCore + starRay * 0.5));
    float burstAlpha = saturate(burstShape) * burstMask;

    // Phase 2 (0.24..1.0): Stark cel-contrasted B&W jagged radial shatter spikes
    float shatterMask = smoothstep(0.20, 0.34, uProgress) * (1.0 - smoothstep(0.76, 1.0, uProgress));
    float angStep = floor((theta + 3.14159265) * 3.8 + nAng * 1.6);
    float spikeRnd = Hash21(float2(angStep, floor(uSeed * 37.0)));
    float spikeLen = 0.28 + 0.64 * spikeRnd;
    float shardEdge = abs(frac((theta + 3.14159265) * 3.8 / 6.2831853 * 2.0) - 0.5) * 2.0;
    float whiteNeedle = (1.0 - smoothstep(spikeLen - 0.08, spikeLen, r))
                      * (1.0 - smoothstep(0.22, 0.38, shardEdge + r * 0.35));

    // Two crisp X-cut razor diagonals
    float xA = 1.0 - smoothstep(0.018, 0.036, abs(p.y - p.x * 0.56)) * (1.0 - smoothstep(0.78, 0.94, r));
    float xB = 1.0 - smoothstep(0.018, 0.036, abs(p.y + p.x * 0.60)) * (1.0 - smoothstep(0.78, 0.94, r));
    float whiteMask = saturate(max(whiteNeedle, max(xA, xB) * (1.0 - smoothstep(0.72, 0.92, r))));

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
// MiniDomainPortalTech: Much more purple Nihility Domain window inside X-tear
// Rendered behind enemies (NPCsOverTiles) when main Domain is not active
// ----------------------------------------------------------------------------
float4 MiniDomainPortalPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.88, 0.99, r);

    float openEnv = smoothstep(0.0, 0.12, uProgress);
    float closeEnv = 1.0 - smoothstep(0.74, 1.0, uProgress);
    float openScale = lerp(0.38, 1.0, openEnv) * lerp(0.24, 1.0, closeEnv);
    float pinchCollapse = lerp(0.18, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.80, 1.0, uProgress);

    float nA = tex2D(noiseSamp, float2(p.x * 2.1 + uTime * 0.35 + uSeed, p.y * 2.1 - uSeed)).r;
    float nB = tex2D(noiseSamp, float2(p.x * 2.1 - uTime * 0.35 - uSeed, p.y * 2.1 + uSeed)).r;
    float sdf = EvalJaggedCrossSdf(p, openScale, pinchCollapse, nA, nB);
    float insideTear = 1.0 - smoothstep(-0.012, 0.008, sdf);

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
    float orbR = 0.205 * coreScale;
    float skyR = length(skyP);
    float edgeDist = skyR - orbR;
    float outsideCore = smoothstep(-0.006, 0.008, edgeDist);
    float upFactor = saturate(-skyP.y / max(skyR, 0.001));
    float topFlare = pow(upFactor, 1.65) * 0.45;

    float innerRim = exp(-max(edgeDist, 0.0) * (34.0 - topFlare * 10.0)) * (1.75 + topFlare * 0.7);
    float purpleBloom = exp(-max(edgeDist, 0.0) * 7.5) * (0.58 + 0.22 * neb1 + topFlare * 0.4);
    float outerDist = skyR - (orbR + 0.08 + topFlare * 0.03);
    float outerRing = exp(-(outerDist * outerDist) / 0.00045) * (0.48 + topFlare * 0.35);

    // Equatorial razor-needle lensing streak + subtle water horizon seam
    float eqY = abs(p.y) * 6.5;
    float eqX = abs(p.x) / max(orbR * 2.85, 0.01);
    float eqStreak = (1.0 - smoothstep(0.04, 0.14, eqY)) * (1.0 - smoothstep(0.68, 1.02, eqX));
    float horizonSeam = exp(-abs(p.y) * 52.0) * 0.42 * outsideCore;

    float3 purpleBase = float3(0.035, 0.008, 0.11);
    float3 skyRgb = purpleBase
                  + uColDeep * (nebCloud * 1.10 + purpleBloom * 0.85)
                  + uColBright * (pow(nebCloud, 1.9) * 0.80 + purpleBloom * 0.95 + outerRing * 0.95 + horizonSeam)
                  + uColHot * (innerRim * 1.10 + (starA + starB * 0.75) * 1.45);

    // Darken water reflection floor slightly while keeping purple shimmer
    skyRgb *= lerp(1.0, 0.68, isWater);

    // Pure light-absorbing event horizon core + bright lensing streak across front
    float3 orbVoid = float3(0.005, 0.001, 0.014);
    float3 finalRgb = lerp(orbVoid, skyRgb, outsideCore)
                    + uColHot * (eqStreak * 1.25)
                    + uColBright * (eqStreak * 0.55);

    float finalAlpha = insideTear * outerMask * fade * uOpacity * input.Color.a;
    return float4(finalRgb * finalAlpha, finalAlpha);
}

// ----------------------------------------------------------------------------
// CrossRiftOverlayTech: Crisp cel-edged reality crack rim, void shards & orb flare
// Drawn in foreground over enemies (aligned pixel-exact with MiniDomainPortalTech)
// ----------------------------------------------------------------------------
float4 CrossRiftOverlayPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.88, 0.99, r);

    float openEnv = smoothstep(0.0, 0.12, uProgress);
    float closeEnv = 1.0 - smoothstep(0.74, 1.0, uProgress);
    float openScale = lerp(0.38, 1.0, openEnv) * lerp(0.24, 1.0, closeEnv);
    float pinchCollapse = lerp(0.18, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.80, 1.0, uProgress);

    float nA = tex2D(noiseSamp, float2(p.x * 2.1 + uTime * 0.35 + uSeed, p.y * 2.1 - uSeed)).r;
    float nB = tex2D(noiseSamp, float2(p.x * 2.1 - uTime * 0.35 - uSeed, p.y * 2.1 + uSeed)).r;
    float sdf = EvalJaggedCrossSdf(p, openScale, pinchCollapse, nA, nB);

    // Crisp cel-edged fracture rim along sdf == 0 (white inner crack -> violet rim -> black border)
    float dEdge = abs(sdf);
    float whiteCrack = 1.0 - smoothstep(0.008, 0.022, dEdge);
    float violetRim  = (1.0 - smoothstep(0.022, 0.048, dEdge)) * (1.0 - whiteCrack);
    float blackRim   = (1.0 - smoothstep(0.048, 0.072, dEdge)) * (1.0 - saturate(whiteCrack + violetRim));

    // Floating pitch-black diamond void shards scattered outside the 4 tear arms
    float2 shardCell = floor(p * 11.5 + float2(uSeed * 9.0, -uProgress * 0.85));
    float2 shardLoc  = frac(p * 11.5 + float2(uSeed * 9.0, -uProgress * 0.85)) - 0.5;
    float shardRnd = Hash21(shardCell);
    float shardActive = step(0.84, shardRnd) * step(0.04, sdf) * (1.0 - smoothstep(0.28, 0.50, sdf));
    float shardDia = abs(shardLoc.x) * 1.45 + abs(shardLoc.y) * 0.95;
    float shardCore = (1.0 - smoothstep(0.14, 0.22, shardDia)) * shardActive;
    float shardRim  = (1.0 - smoothstep(0.22, 0.30, shardDia)) * shardActive * (1.0 - shardCore);

    // Foreground black-hole photon ring + lensing needle (amplified when Domain is already active)
    float coreScale = lerp(0.45, 1.0, openEnv) * lerp(0.28, 1.0, closeEnv);
    float orbR = 0.205 * coreScale;
    float ringDist = abs(r - orbR);
    float orbCore = (1.0 - smoothstep(orbR - 0.010, orbR + 0.006, r)) * uDomainBoost;
    float photonWhite = 1.0 - smoothstep(0.008, 0.022, ringDist);
    float photonViolet = (1.0 - smoothstep(0.020, 0.055, ringDist)) * (1.0 - photonWhite);

    float eqY = abs(p.y) * 6.5;
    float eqX = abs(p.x) / max(orbR * 2.95, 0.01);
    float eqNeedle = (1.0 - smoothstep(0.03, 0.11, eqY)) * (1.0 - smoothstep(0.70, 1.02, eqX));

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
