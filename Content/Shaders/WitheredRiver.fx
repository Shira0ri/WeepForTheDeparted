// ============================================================================
// WitheredRiver.fx
// Two-pass textbook blend debuff shader for Scourge of the Withered River:
//
// TechWitherBody (AlphaBlend, strictly premultiplied rgb <= alpha):
//   - Drains living hue toward dried Lethe ash with frame-clamped flow ripple.
// TechWitherBodyEmissive (PremultipliedAdditive: One, One):
//   - Adds flowing crimson armor-peel veins, ashen-crimson contour rim, and
//     apply/refresh flash without inflating rgb above alpha in AlphaBlend.
//
// TechWitherSeal (AlphaBlend, strictly premultiplied rgb <= alpha):
//   - Analytical quad base pass: wine-deep & ash broken Lethe currents.
// TechWitherSealEmissive (PremultipliedAdditive: One, One):
//   - Dedicated additive emissive core, fracture nodes, and apply ripple ring.
//
// FNA3D / ps_3_0 safe: Cartesian procedural vnoise only, no atan2 in noise UVs,
// no tex2Dlod, no dynamic branching early returns after gradient ops.
// ============================================================================

sampler uImage0 : register(s0);

float uTime;
float2 uTexelSize;   // 1/texWidth, 1/texHeight
float4 uUvRect;      // xy=minUV, zw=maxUV (half-pixel inset of npc.frame)
float uFade;         // 0..1 smooth debuff presence envelope
float uFlash;        // 0..1 apply/refresh pulse
float uSeed;         // per-NPC phase seed

// Dried Lethe / Withered River palette
static const float3 COL_ASH        = float3(0.46, 0.41, 0.43);
static const float3 COL_PALE_BONE  = float3(0.84, 0.76, 0.78);
static const float3 COL_WINE_DEEP  = float3(0.36, 0.03, 0.09);
static const float3 COL_WITHER_RED = float3(0.92, 0.11, 0.24);

float hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float vnoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + float2(1.0, 0.0));
    float c = hash21(i + float2(0.0, 1.0));
    float d = hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

struct BodyEval
{
    float2 fl;
    float2 distorted;
    float4 src;
    float rip0;
    float fade;
    float flash;
    float flowT;
};

BodyEval EvalWitherBody(float2 coords)
{
    BodyEval e;
    e.fade = saturate(uFade);
    e.flash = saturate(uFlash);
    float2 frameSpan = max(uUvRect.zw - uUvRect.xy, float2(0.00001, 0.00001));
    e.fl = (coords - uUvRect.xy) / frameSpan;

    // Subtle downward-flowing Lethe current ripple (horizontal offset only, clamped to frame)
    e.flowT = uTime * 1.45;
    e.rip0 = vnoise(e.fl * float2(5.5, 4.0) + float2(uSeed * 3.1, -e.flowT));
    float rip1 = vnoise(e.fl * float2(11.0, 8.5) + float2(-uSeed * 2.3, -e.flowT * 1.6));
    float rip = (e.rip0 - 0.5) * 0.65 + (rip1 - 0.5) * 0.35;

    e.distorted = coords;
    e.distorted.x += rip * uTexelSize.x * (1.2 + e.flash * 1.6) * e.fade;
    e.distorted = clamp(e.distorted, uUvRect.xy, uUvRect.zw);
    e.src = tex2D(uImage0, e.distorted);
    return e;
}

// ============================================================================
// TechWitherBody: Premultiplied AlphaBlend Base (rgb <= alpha)
// ============================================================================
float4 PSWitherBody(float2 coords : TEXCOORD0, float4 vc : COLOR0) : COLOR0
{
    BodyEval e = EvalWitherBody(coords);
    float4 base = e.src * vc;

    // Withered Lethe ash drain: mute & cool body color without obscuring readability
    float luma = dot(base.rgb, float3(0.299, 0.587, 0.114));
    float3 ashCol = COL_ASH * (0.38 + 0.92 * luma) * base.a;
    float drainMask = (0.34 + 0.16 * e.rip0) * e.fade;
    float3 rgb = lerp(base.rgb, ashCol, drainMask);
    // Guarantee strict premultiplied invariant (rgb <= alpha) under AlphaBlend.
    return float4(min(rgb, base.aaa), base.a);
}

// ============================================================================
// TechWitherBodyEmissive: PremultipliedAdditive (One, One) Veins/Rim/Flash
// ============================================================================
float4 PSWitherBodyEmissive(float2 coords : TEXCOORD0, float4 vc : COLOR0) : COLOR0
{
    BodyEval e = EvalWitherBody(coords);
    float baseAlpha = e.src.a * vc.a;

    // 4-neighbor contour rim clamped inside uUvRect
    float2 t2 = uTexelSize * 2.0;
    float aL = tex2D(uImage0, clamp(e.distorted - float2(t2.x, 0.0), uUvRect.xy, uUvRect.zw)).a;
    float aR = tex2D(uImage0, clamp(e.distorted + float2(t2.x, 0.0), uUvRect.xy, uUvRect.zw)).a;
    float aU = tex2D(uImage0, clamp(e.distorted - float2(0.0, t2.y), uUvRect.xy, uUvRect.zw)).a;
    float aD = tex2D(uImage0, clamp(e.distorted + float2(0.0, t2.y), uUvRect.xy, uUvRect.zw)).a;

    float minNeighbor = min(min(aL, aR), min(aU, aD));
    float innerEdge = saturate(e.src.a * 1.15 - minNeighbor);
    float outerHalo = saturate((aL + aR + aU + aD) * 0.25 - e.src.a * 0.65);

    // Flowing armor-peel river-bed veins (ridge noise across body)
    float vn1 = vnoise(e.fl * float2(6.5, 5.2) + float2(uSeed * 4.7, -e.flowT * 0.75));
    float vn2 = vnoise(e.fl * float2(13.0, 10.5) + float2(-uSeed * 3.9, -e.flowT * 1.15));
    float ridge = 1.0 - abs((vn1 * 0.62 + vn2 * 0.38) * 2.0 - 1.0);
    float veins = pow(max(saturate(ridge), 1e-4), 5.0);

    float pulse = 0.72 + 0.28 * sin(uTime * 3.6 + uSeed * 9.0);
    float3 veinCol = lerp(COL_WINE_DEEP, COL_WITHER_RED, veins * 0.75 + e.flash * 0.35);
    float3 glow = veinCol * veins * baseAlpha * e.fade * (0.48 + 0.45 * e.flash) * pulse;

    // Ashen-crimson silhouette rim & apply flash
    float rimStr = (innerEdge * 0.75 + outerHalo * 0.85) * e.fade * (0.78 + 0.22 * pulse);
    float3 rimCol = lerp(COL_WITHER_RED, COL_PALE_BONE, saturate(e.rip0 * 0.55 + e.flash * 0.45));
    glow += rimCol * rimStr * (0.68 + 0.55 * e.flash) * vc.a;

    // Brief bone-ash + crimson flash across body when freshly applied/refreshed
    glow += lerp(COL_WITHER_RED, COL_PALE_BONE, 0.35) * baseAlpha * e.flash * 0.32;
    return float4(glow, 0.0);
}

struct SealEval
{
    float outerBand;
    float outerCore;
    float innerBand;
    float nodeGlow;
    float flashRing;
    float env;
};

SealEval EvalWitherSeal(float2 coords)
{
    SealEval s;
    float fade = saturate(uFade);
    float flash = saturate(uFlash);

    float2 p = (coords - 0.5) * 2.0;
    float r = length(p);
    float2 dir = p / max(r, 0.0001);

    // Seamless rotated directions (Cartesian, zero atan2 seam)
    float rotA = uTime * 0.85 + uSeed * 6.28318;
    float sA = sin(rotA);
    float cA = cos(rotA);
    float2 dirA = float2(dir.x * cA - dir.y * sA, dir.x * sA + dir.y * cA);

    float rotB = -uTime * 1.20 - uSeed * 4.18879;
    float sB = sin(rotB);
    float cB = cos(rotB);
    float2 dirB = float2(dir.x * cB - dir.y * sB, dir.x * sB + dir.y * cB);

    // 3-fold angular harmonic (100% seamless via Chebyshev / vector math)
    // cos(3*theta) = 4*x^3 - 3*x
    float c3A = 4.0 * dirA.x * dirA.x * dirA.x - 3.0 * dirA.x;
    float c3B = 4.0 * dirB.x * dirB.x * dirB.x - 3.0 * dirB.x;

    // Flowing noise distortion for organic river-current feel
    float flowN = vnoise(dirA * 2.4 + float2(uTime * 0.55, uSeed * 5.0));
    float ripple = (flowN - 0.5) * 0.045;

    // Outer broken Lethe current ring (3 flowing segments)
    float rOuter = 0.72 + ripple + 0.03 * flash;
    float dOuter = abs(r - rOuter);
    float arcMaskA = smoothstep(-0.22, 0.35, c3A);
    s.outerBand = exp(-(dOuter * dOuter) / (0.036 * 0.036)) * arcMaskA;
    s.outerCore = exp(-dOuter * 58.0) * arcMaskA;

    // Inner counter-drifting ashen current ring
    float rInner = 0.56 - ripple * 0.7;
    float dInner = abs(r - rInner);
    float arcMaskB = smoothstep(-0.05, 0.50, c3B);
    s.innerBand = exp(-(dInner * dInner) / (0.028 * 0.028)) * arcMaskB;

    // 3 sharp armor-peel fracture nodes riding the outer current
    float nodePeak = pow(max(saturate(c3A * 0.5 + 0.5), 1e-4), 14.0);
    s.nodeGlow = exp(-(dOuter * dOuter) / (0.065 * 0.065)) * nodePeak;

    // Expanding apply/refresh ripple wave
    float waveR = lerp(0.35, 0.94, 1.0 - flash);
    float dWave = abs(r - waveR);
    s.flashRing = exp(-(dWave * dWave) / (0.045 * 0.045)) * flash;

    float maskGate = 1.0 - smoothstep(0.92, 1.0, r);
    float breath = 0.78 + 0.22 * sin(uTime * 3.8 + uSeed * 7.0);
    s.env = fade * maskGate * breath;
    return s;
}

// ============================================================================
// TechWitherSeal: Premultiplied AlphaBlend Base (rgb <= alpha)
// ============================================================================
float4 PSWitherSeal(float2 coords : TEXCOORD0, float4 vc : COLOR0) : COLOR0
{
    SealEval s = EvalWitherSeal(coords);
    float baseAlpha = saturate(s.outerBand * 0.52 + s.innerBand * 0.46) * s.env;
    float3 baseCol = COL_WINE_DEEP * (s.outerBand * 0.65 + s.innerBand * 0.45)
                   + COL_PALE_BONE * (s.innerBand * 0.35);
    float3 premulRgb = min(baseCol * s.env, baseAlpha.xxx);
    return float4(premulRgb, baseAlpha) * vc;
}

// ============================================================================
// TechWitherSealEmissive: PremultipliedAdditive (One, One) Core/Nodes/Flash
// ============================================================================
float4 PSWitherSealEmissive(float2 coords : TEXCOORD0, float4 vc : COLOR0) : COLOR0
{
    SealEval s = EvalWitherSeal(coords);
    float3 glowCol = COL_WITHER_RED * (s.outerCore * 0.95 + s.nodeGlow * 0.85 + s.flashRing * 1.10)
                   + COL_PALE_BONE * (s.innerBand * 0.20 + s.nodeGlow * 0.45 + s.flashRing * 0.65);
    return float4(glowCol * s.env * vc.rgb * vc.a, 0.0);
}

technique TechWitherBody
{
    pass P0
    {
        PixelShader = compile ps_3_0 PSWitherBody();
    }
}

technique TechWitherBodyEmissive
{
    pass P0
    {
        PixelShader = compile ps_3_0 PSWitherBodyEmissive();
    }
}

technique TechWitherSeal
{
    pass P0
    {
        PixelShader = compile ps_3_0 PSWitherSeal();
    }
}

technique TechWitherSealEmissive
{
    pass P0
    {
        PixelShader = compile ps_3_0 PSWitherSealEmissive();
    }
}
