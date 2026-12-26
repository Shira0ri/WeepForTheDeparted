// ============================================================================
// NaughtSlashArc.fx — Clean-Room Branchless Polar Crescent Slash Shader
// Two-pass textbook blend:
//   Technique1   : strictly premultiplied AlphaBlend base (rgb <= alpha).
//   EmissiveTech : PremultipliedAdditive (One, One) razor, crest, ember, flash.
//
// Coordinates:
//   Quad UV [0, 1]^2 -> p0 in [-1, 1]^2; p = (p0.x, p0.y * uFlip)
//   Polar angle atan2(p.y, p.x) normalized monotonically to u in [0, 1]
//   Radial band coordinate v in [0, 1], heat h = 1 - saturate(v) (0 = razor rim)
//
// Compatibility:
//   100% branchless ps_3_0 / vs_3_0 (step/lerp gating, no early returns).
// ============================================================================

#include "ChrysosSlash.fxh"

float4x4 uTransform;

float uTime;
float uArcSpan;
float uBandThick;
float uSweep;
float uErode;
float uTailErode;
float uFlash;
float uFrontGlow;
float uFlowPhase;
float uColorShift;
float uOpacity;
float uFlip;
float uSeed;

float uDepthPass;
float uFarDim;
float2 uFarAxis;

float uRazorTailWiden;
float uBrushInk;
float uDryBrush;
float uSplitTail;

float3 uColCore;
float3 uColMid;
float3 uColDeep;
float3 uColEdge;

texture uBrushTex;
sampler brushSamp = sampler_state
{
    texture = <uBrushTex>;
    magfilter = LINEAR;
    minfilter = LINEAR;
    mipfilter = LINEAR;
    AddressU = wrap;
    AddressV = clamp;
};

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

#define PI 3.14159265

struct VSInput
{
    float4 Position  : POSITION0;
    float2 TexCoords : TEXCOORD0;
    float4 Color     : COLOR0;
};

struct PSInput
{
    float4 Position  : POSITION0;
    float4 Color     : COLOR0;
    float2 TexCoords : TEXCOORD0;
};

struct ArcEval
{
    float alpha;
    float3 baseCol;
    float layerDim;
    float layerMask;
    float reveal;
    float endCap;
    float survive;
    float h;
    float widen;
    float streak;
    float ember;
    float crest;
    float flashAmt;
    float mask;
};

PSInput VS_Arc(VSInput v)
{
    PSInput o;
    o.Position  = mul(v.Position, uTransform);
    o.Color     = v.Color;
    o.TexCoords = v.TexCoords;
    return o;
}

ArcEval EvalArc(PSInput input)
{
    ArcEval e;
    // Unflipped signed space [-1, 1]^2 for camera half-plane split
    float2 p0 = input.TexCoords * 2.0 - 1.0;

    float layerGate = ChrySlashDepthSplit(p0, uFarAxis, uDepthPass, uFarDim, e.layerMask, e.layerDim);

    // Mirrored polar arc coordinates (branch cut sits outside uArcSpan)
    float2 p   = float2(p0.x, p0.y * uFlip);
    float r    = length(p);
    float phi  = ChrySafeAtan2(p.y, p.x);
    float uRaw = phi / max(uArcSpan, 1e-3) + 0.5;
    float u    = saturate(uRaw);

    // Asymmetric crescent thickness envelope peaking toward finishing tip
    float bell     = sin(pow(max(u, 1e-4), 1.80) * PI);
    float bandRaw  = uBandThick * pow(max(bell, 1e-4), 0.72);
    float bandGate = step(0.004, bandRaw);
    float bandW    = max(bandRaw, 1e-4);

    // Trailing-edge noise modulation (outer razor stays clean until late dissolve)
    float edgeA = tex2D(noiseSamp, float2(u * 2.35 + uSeed * 1.1, 0.24 + uSeed * 0.67)).r - 0.5;
    float edgeB = tex2D(noiseSamp, float2(u * 5.95 - uTime * 0.08 + uSeed, 0.71)).r - 0.5;
    float jag   = edgeA * 0.052 + edgeB * 0.028;

    float rOuter = 0.90 + jag * uErode * 1.38;
    float rInner = rOuter - bandW;
    float v      = (r - rInner) / bandW;
    float vGate  = step(-0.25, v) * step(v, 1.12);

    float vc = saturate(v);
    e.h = 1.0 - vc;

    // Dual-octave directional brush fibers along arc
    float drift = uTime * 0.27 * (1.0 - uBrushInk * 0.74) + uSeed;
    float4 b0   = tex2D(brushSamp, float2(u * 1.28 - drift * 0.21 - uFlowPhase, vc));
    float4 b1   = tex2D(brushSamp, float2(u * 3.05 + drift * 0.37 + uFlowPhase * 0.58 + 0.39, vc * 0.63 + 0.19));
    e.streak = b0.r * b0.a * 0.84 + b1.r * b1.a * 0.56;

    // Calligraphic ink advection for trailing wash
    float inkRaw;
    float inkB;
    float inkWash = ChrySlashInkWash(noiseSamp, u, vc, uSeed, uFlowPhase, uTime, uBrushInk, inkRaw, inkB);

    // 4-lane split-bristle comet-tail breakup near start end
    float laneJitter;
    float tailZone;
    float laneSlot;
    ChrySlashSplitLanes(noiseSamp, u, vc, uSeed, 0.32, laneJitter, tailZone, laneSlot);

    // Sweep reveal & leading crest glow
    float sweepPos = uSweep * 1.09 - 0.04;
    e.reveal = 1.0 - smoothstep(sweepPos - 0.055, sweepPos + 0.014, uRaw);
    e.crest  = exp(-(((uRaw - sweepPos) / 0.05) * ((uRaw - sweepPos) / 0.05))) * uFrontGlow;

    // Dissolution: trailing edge first, outer razor last; start tip evaporates first
    float eField  = tex2D(noiseSamp, float2(u * 2.25 + uSeed * 2.9, vc * 0.86 + uSeed)).r * 0.65
                  + tex2D(noiseSamp, float2(u * 5.15 - uTime * 0.14, vc * 1.58 + 0.41)).r * 0.35;
    float eLife   = uErode * 1.18 - (1.0 - e.h) * 0.30;
    float eTail   = uTailErode * 1.34 - u * 1.04 + laneJitter * 0.31 * uSplitTail * tailZone;
    float eThresh = max(eLife, eTail);
    e.survive = smoothstep(eThresh - 0.02, eThresh + 0.12, eField);
    e.ember   = smoothstep(eThresh - 0.16, eThresh - 0.02, eField) * (1.0 - e.survive);

    // Razor vs trailing silhouette masks
    float tearMix = lerp(e.streak, inkRaw, uBrushInk * 0.68);
    float aRazor  = 1.0 - smoothstep(0.96, 1.06, v);
    float aTail   = smoothstep(-0.10, 0.18, v + jag * (0.80 + uErode * 1.95) + (0.5 - tearMix) * 0.41);
    e.endCap = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.952, 1.0, u));

    float alpha = aRazor * aTail * e.endCap * e.reveal * e.survive;

    // Dry-brush streaks on mid-trailing zone (never enters razor core)
    alpha *= ChrySlashDryBrush(noiseSamp, u, vc, uSeed, e.h, uDryBrush);

    // Bristle groove splits during tail evaporation
    alpha *= 1.0 - laneSlot * tailZone * uSplitTail * saturate(uTailErode * 2.2) * 0.78;

    e.flashAmt = saturate(uFlash);
    float densGloss = saturate(0.45 + e.streak * 0.92);
    float densInk   = saturate(0.30 + inkWash * 0.88 + e.streak * 0.24);
    alpha *= lerp(lerp(densGloss, densInk, uBrushInk), 1.0, e.flashAmt * 0.40);
    e.alpha = saturate(alpha) * uOpacity * e.layerMask;

    // 4-stop color ramp with razor tail widening
    e.baseCol = ChrySlashColorRamp(
        e.h, u, 0.38, 0.97, uRazorTailWiden,
        0.24, 0.30, 0.66,
        uColCore, uColMid, uColDeep, uColEdge,
        inkWash, inkB, uBrushInk, uColorShift, 0.60, 0.85,
        e.widen);
    e.mask = layerGate * bandGate * vGate;
    return e;
}

float4 PS_ArcBase(PSInput input) : COLOR0
{
    ArcEval e = EvalArc(input);
    // Clamp base RGB to alpha so AlphaBlend stays strictly premultiplied.
    float3 premulRgb = min(saturate(e.baseCol * e.layerDim) * e.alpha, e.alpha.xxx);
    return float4(premulRgb, e.alpha) * e.mask;
}

float4 PS_ArcEmissive(PSInput input) : COLOR0
{
    ArcEval e = EvalArc(input);

    // Analytical white-hot razor line + streaks + dissolve ember + crest + pop flash
    float razor = exp(-((e.h / (0.072 * (1.0 + e.widen * 1.5))) * (e.h / (0.072 * (1.0 + e.widen * 1.5)))));
    float3 hdrBody = max(e.baseCol * e.layerDim - 1.0, 0.0) * e.alpha;
    float3 glow = uColCore * razor * (1.15 + e.widen * 0.35) * (1.0 - uColorShift * 0.65)
                + uColMid * e.streak * (1.0 - e.h * 0.55) * 0.52 * (1.0 - uBrushInk * 0.45)
                + lerp(uColMid, float3(1.25, 0.28, 0.55), 0.55) * e.ember * 2.2
                + uColCore * e.crest * 2.4
                + uColCore * (0.55 * e.flashAmt);
    float3 outGlow = hdrBody + glow * e.alpha * e.layerDim
                   + uColCore * (e.crest * 0.32 + e.flashAmt * 0.08) * (1.0 - uBrushInk * 0.25)
                   * uOpacity * e.endCap * e.reveal * e.layerMask * e.layerDim;
    return float4(outGlow, 0.0) * e.mask;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Arc();
        PixelShader  = compile ps_3_0 PS_ArcBase();
    }
}

technique EmissiveTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Arc();
        PixelShader  = compile ps_3_0 PS_ArcEmissive();
    }
}
