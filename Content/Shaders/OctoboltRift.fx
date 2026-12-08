// ============================================================================
// OctoboltRift.fx
// Branchless ps_3_0 / vs_3_0 shaders for the 70% Octobolt Cross-Rift Finale:
//   - ImpactShatterTech (F68-F70): Localized starburst -> monochrome B&W shatter
//   - CrossRiftTech     (F71-F80): Giant jagged X starry space-tear + black hole
//
// 100% branchless (step/smoothstep/lerp/saturate) for FNA3D / MojoShader safety.
// Premultiplied alpha output for BlendState.AlphaBlend.
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uProgress;
float uSeed;
float uOpacity;
float uTilt;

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

// ----------------------------------------------------------------------------
// ImpactShatterTech: Localized F68 starburst -> F69-F70 monochrome B&W shatter
// ----------------------------------------------------------------------------
float4 ImpactShatterPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    // Strict smooth circular outer mask: zero hard quad edges
    float radialFade = 1.0 - smoothstep(0.52, 0.98, r);

    float theta = atan2(p.y, p.x);
    float nAng = tex2D(noiseSamp, float2(theta * 0.45 + uSeed, r * 0.35 + uSeed * 0.7)).r;
    float nRad = tex2D(noiseSamp, float2(r * 1.4 - uProgress * 0.8, theta * 0.9 + uSeed)).r;

    // Phase 1 (0..0.32): blinding white-violet starburst flash (F68)
    float burstMask = 1.0 - smoothstep(0.24, 0.42, uProgress);
    float ray8 = pow(abs(cos(theta * 4.0 + uTilt)), 8.0) * exp(-r * 1.9);
    float starCore = exp(-r * r * 12.0) * 1.85;
    float3 burstCol = uColHot * (starCore + ray8 * 1.2) + uColBright * (exp(-r * 2.8) * 1.1);
    float burstAlpha = saturate(starCore + ray8 + exp(-r * 3.0) * 0.75) * burstMask;

    // Phase 2 (0.28..1.0): stark monochrome B&W radial speed/shatter wedges (F69-F70)
    float shatterMask = smoothstep(0.20, 0.38, uProgress) * (1.0 - smoothstep(0.78, 1.0, uProgress));
    float spokeWave = cos(theta * 14.0 + nAng * 4.5 + uSeed * 6.28)
                    + 0.65 * sin(theta * 22.0 - nRad * 3.2);
    // Sharp binary contrast between black void shards and razor white speed rays
    float whiteShard = smoothstep(0.25, 0.48, spokeWave + (0.45 - r) * 0.9);
    float blackPocket = smoothstep(-0.35, -0.05, -spokeWave) * (1.0 - smoothstep(0.50, 0.92, r));
    float coreFlash = exp(-r * r * 26.0);

    float3 bwRgb = lerp(float3(0.02, 0.01, 0.04), float3(1.18, 1.15, 1.25), saturate(whiteShard + coreFlash));
    float bwAlpha = saturate(max(whiteShard * 0.95, blackPocket * 0.88) + coreFlash) * shatterMask;

    float3 rgb = lerp(bwRgb, burstCol, burstMask * (1.0 - shatterMask * 0.5));
    float alpha = saturate(max(burstAlpha, bwAlpha)) * radialFade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// Evaluates signed distance to one tapered diagonal space-tear arm
float EvalRiftArm(float2 q, float jitterNoise, float openScale)
{
    float lenX = 0.92 * openScale;
    float ax = abs(q.x);
    float t = saturate(ax / max(lenX, 0.01));
    // Wide belly near center, tapering smoothly to razor tips
    float halfW = (0.16 * (1.0 - pow(t, 0.78)) + 0.014 * (1.0 - t)) * openScale;
    halfW += (jitterNoise - 0.5) * 0.055 * (1.0 - t * 0.7) * openScale;
    float endCap = smoothstep(lenX, lenX - 0.08, ax);
    return (abs(q.y) - max(halfW, 0.002)) + (1.0 - endCap) * 0.35;
}

// ----------------------------------------------------------------------------
// CrossRiftTech: Giant X-shaped starry space-tear + central black-hole orb
// ----------------------------------------------------------------------------
float4 CrossRiftPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float ct = cos(uTilt);
    float st = sin(uTilt);
    float2 p = float2(p0.x * ct + p0.y * st, -p0.x * st + p0.y * ct);

    float r = length(p);
    float outerMask = 1.0 - smoothstep(0.84, 0.99, r);

    // Explosive pop-open (0..0.12) -> sustained hold -> pinching collapse (0.72..1.0)
    float openEnv = smoothstep(0.0, 0.12, uProgress);
    float closeEnv = 1.0 - smoothstep(0.72, 1.0, uProgress);
    float openScale = lerp(0.35, 1.0, openEnv) * lerp(0.15, 1.0, closeEnv);
    float fade = 1.0 - smoothstep(0.78, 1.0, uProgress);

    // Two asymmetric crossing tear axes (~+33 deg & ~-33 deg) matching F72-F80 X silhouette
    float angA = 0.56;
    float angB = -0.58;
    float cA = cos(angA), sA = sin(angA);
    float cB = cos(angB), sB = sin(angB);
    float2 qA = float2(p.x * cA + p.y * sA, -p.x * sA + p.y * cA);
    float2 qB = float2(p.x * cB + p.y * sB, -p.x * sB + p.y * cB);

    float nA = tex2D(noiseSamp, float2(qA.x * 2.2 + uTime * 0.45 + uSeed, qA.y * 2.2 - uSeed)).r;
    float nB = tex2D(noiseSamp, float2(qB.x * 2.2 - uTime * 0.45 - uSeed, qB.y * 2.2 + uSeed)).r;

    float sdfA = EvalRiftArm(qA, nA, openScale);
    float sdfB = EvalRiftArm(qB, nB, openScale);
    float sdf = min(sdfA, sdfB);

    // Interior starry cosmic void inside the X-tear
    float insideTear = 1.0 - smoothstep(-0.015, 0.020, sdf);
    float neb1 = tex2D(noiseSamp, p * 1.45 + float2(uTime * 0.18, -uTime * 0.12) + uSeed).r;
    float neb2 = tex2D(noiseSamp, p * 2.70 - float2(uTime * 0.24, uTime * 0.16) - uSeed * 0.5).r;
    float nebCloud = pow(saturate(neb1 * neb2 * 2.1), 1.8);

    // Crisp procedural pinpoint stars inside the space tear
    float2 starCell = floor(p * 18.0 + uSeed * 11.0);
    float2 starLocal = frac(p * 18.0 + uSeed * 11.0) - 0.5;
    float starRnd = Hash21(starCell);
    float starExists = step(0.84, starRnd);
    float starTwinkle = 0.65 + 0.35 * sin(uTime * 9.0 + starRnd * 62.8);
    float starDot = exp(-dot(starLocal, starLocal) * 48.0) * starExists * starTwinkle;

    float3 tearVoidCol = uColAbyss
                       + uColDeep * (nebCloud * 0.85)
                       + uColBright * (pow(nebCloud, 2.2) * 0.65)
                       + uColHot * (starDot * 1.85);

    // Crackling electric violet corona & white-hot edge tracing the space-tear rim
    float tearEdgeWhite = exp(-abs(sdf) * 54.0) * (0.85 + 0.35 * nA);
    float tearCorona = exp(-max(sdf, 0.0) * 16.0) * (0.65 + 0.45 * nB)
                     + exp(-(sdf * sdf) / 0.0085) * 0.55;

    float3 riftRgb = tearVoidCol * insideTear
                   + uColDeep * (tearCorona * 0.70)
                   + uColBright * (tearCorona * 0.95)
                   + uColHot * tearEdgeWhite;
    float riftAlpha = saturate(insideTear * 0.94 + tearCorona * 0.78 + tearEdgeWhite);

    // Central Black-Hole Event Horizon Orb + Photon Ring + Equatorial Lensing Ring
    float orbR = 0.195 * openScale;
    float orbMask = 1.0 - smoothstep(orbR - 0.012, orbR + 0.012, r);
    float photonRing = exp(-pow(abs(r - orbR) * 28.0, 2.0)) * 2.1;
    float photonViolet = exp(-max(r - orbR, 0.0) * 12.0) * 1.15;

    // Thin horizontal equatorial lensing halo cutting across the black orb (F71-F80)
    float eqY = abs(p.y) * 5.2;
    float eqX = abs(p.x) / max(orbR * 2.55, 0.01);
    float eqRing = exp(-(eqY * eqY) * 18.0) * (1.0 - smoothstep(0.65, 1.08, eqX)) * 1.45;

    // Orb interiors are pure light-absorbing pitch black; rings glow white-lavender/violet over it
    float3 orbVoid = float3(0.006, 0.002, 0.014);
    float3 orbHalo = uColHot * saturate(photonRing + eqRing * 0.85)
                   + uColBright * saturate(photonViolet + eqRing);

    float3 finalRgb = lerp(riftRgb, orbVoid, orbMask) + orbHalo;
    float finalAlpha = saturate(max(riftAlpha, orbMask) + photonRing * 0.95 + photonViolet * 0.70 + eqRing * 0.80);

    finalAlpha *= outerMask * fade * uOpacity * input.Color.a;
    return float4(finalRgb * finalAlpha, finalAlpha);
}

technique ImpactShatterTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 ImpactShatterPS();
    }
}

technique CrossRiftTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 CrossRiftPS();
    }
}
