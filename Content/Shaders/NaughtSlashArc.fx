// ============================================================================
// NaughtSlashArc.fx — Clean-room polar crescent slash shader (vs_3_0 / ps_3_0)
//
// Coordinates:
//   Quad UV [0,1]^2 -> p0 in [-1,1]^2; p = (p0.x, p0.y * uFlip)
//   Polar angle phi = atan2(p.y, p.x) mapped monotonically via u = phi / uArcSpan + 0.5
//   Radial coordinate v in [0,1] across crescent thickness (1 = outer razor, 0 = inner tail)
//   Sharpness coordinate h = 1 - saturate(v) (0 = outer razor edge, 1 = dark trailing edge)
//
// Depth layering:
//   uDepthPass = 0 (full arc), +1 (near half only), -1 (far half behind player, dimmed by uFarDim)
//
// Material:
//   Luminous 4-stop ramp + analytical white-hot razor line + dual-octave brush flow,
//   with subtle calligraphic ink wash (uBrushInk), dry-brush streaking (uDryBrush),
//   and 4-lane split-bristle comet-tail breakup (uSplitTail).
//   Outputs premultiplied alpha for BlendState.AlphaBlend.
// ============================================================================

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

PSInput VS_Main(VSInput v)
{
    PSInput o;
    o.Position = mul(v.Position, uTransform);
    o.Color = v.Color;
    o.TexCoords = v.TexCoords;
    return o;
}

float4 PS_Main(PSInput input) : COLOR0
{
    // Unflipped quad space [-1, 1]^2 for camera/depth half-plane split
    float2 p0 = input.TexCoords * 2.0 - 1.0;

    float farW = smoothstep(-0.14, 0.14, dot(p0, uFarAxis));
    float passMul = 1.0;
    float dimMul = 1.0;
    if (uDepthPass > 0.5)
    {
        passMul = 1.0 - farW;
    }
    else if (uDepthPass < -0.5)
    {
        passMul = farW;
        dimMul = uFarDim;
    }
    if (passMul < 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Flipped local polar coordinates (branch cut stays outside arc span)
    float2 p = float2(p0.x, p0.y * uFlip);
    float r = length(p);
    float phi = atan2(p.y, p.x);
    float uRaw = phi / max(uArcSpan, 0.001) + 0.5;
    float u = saturate(uRaw);

    // Asymmetric crescent thickness envelope peaking toward finishing tip
    float env = sin(pow(u, 1.80) * PI);
    float bandW = uBandThick * pow(max(env, 0.0), 0.72);
    if (bandW < 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Edge roughness only perturbs the trailing side during sweep; outer razor stays clean until erode
    float nEdge1 = tex2D(noiseSamp, float2(u * 2.5 + uSeed, 0.21 + uSeed * 0.7)).r - 0.5;
    float nEdge2 = tex2D(noiseSamp, float2(u * 6.2 - uTime * 0.09 + uSeed, 0.73)).r - 0.5;
    float edgeNoise = nEdge1 * 0.055 + nEdge2 * 0.028;

    float rOuter = 0.90 + edgeNoise * uErode * 1.4;
    float rInner = rOuter - bandW;
    float v = (r - rInner) / bandW;
    if (v < -0.25 || v > 1.12)
        return float4(0.0, 0.0, 0.0, 0.0);

    float vc = saturate(v);
    float h = 1.0 - vc;

    // Dual-octave directional brush streaks along arc parameter u
    float flow = uTime * 0.28 * (1.0 - uBrushInk * 0.75) + uSeed;
    float4 b1 = tex2D(brushSamp, float2(u * 1.30 - flow * 0.22 - uFlowPhase, vc));
    float4 b2 = tex2D(brushSamp, float2(u * 3.10 + flow * 0.38 + uFlowPhase * 0.6 + 0.37, vc * 0.62 + 0.20));
    float streak = b1.r * b1.a * 0.85 + b2.r * b2.a * 0.55;

    // Subtle domain-warped calligraphic ink field for trailing edge texture
    float2 inkCoord = float2(u * 2.1 + uSeed * 3.1, vc * 1.1 + uSeed);
    float2 warp = float2(
        tex2D(noiseSamp, inkCoord * 0.55).r,
        tex2D(noiseSamp, inkCoord * 0.55 + float2(0.31, 0.47)).r) - 0.5;
    float ink1 = tex2D(noiseSamp, inkCoord + warp * 0.32 + float2(-uFlowPhase * 0.22 - uTime * 0.025, 0.0)).r;
    float ink2 = tex2D(noiseSamp, float2(u * 5.0 + 0.37, vc * 2.2 + 0.13) + warp * 0.55
        + float2(uFlowPhase * 0.35 + uTime * 0.04, 0.0)).r;
    float inkRaw = ink1 * 0.62 + ink2 * 0.38;
    float inkSteps = min(floor(inkRaw * 4.0), 3.0) / 3.0;
    float inkField = lerp(inkRaw, inkSteps, uBrushInk * 0.60);

    // 4-lane split-bristle comet-tail fade near start tip
    float lane = min(floor(vc * 4.0), 3.0);
    float laneJitter = tex2D(noiseSamp, float2(lane * 0.25 + uSeed * 11.3, 0.53)).r - 0.5;
    float tailZone = 1.0 - smoothstep(0.06, 0.32, u);
    float laneFrac = frac(vc * 4.0);
    float laneGroove = 1.0 - smoothstep(0.05, 0.17, min(laneFrac, 1.0 - laneFrac));

    // Sweep reveal & leading crest glow
    float sweepEdge = uSweep * 1.10 - 0.04;
    float reveal = smoothstep(sweepEdge + 0.014, sweepEdge - 0.055, uRaw);
    float front = exp(-pow((uRaw - sweepEdge) / 0.05, 2.0)) * uFrontGlow;

    // Dissolution: outer razor (h=0) survives longest; comet tail consumes start end (u=0) first
    float eNoise = tex2D(noiseSamp, float2(u * 2.3 + uSeed * 3.1, vc * 0.85 + uSeed)).r * 0.65
                 + tex2D(noiseSamp, float2(u * 5.2 - uTime * 0.14, vc * 1.60 + 0.40)).r * 0.35;
    float eLife = uErode * 1.18 - (1.0 - h) * 0.30;
    float eTail = uTailErode * 1.35 - u * 1.05 + laneJitter * 0.32 * uSplitTail * tailZone;
    float eThresh = max(eLife, eTail);
    float survive = smoothstep(eThresh - 0.02, eThresh + 0.12, eNoise);
    float burn = smoothstep(eThresh - 0.16, eThresh - 0.02, eNoise) * (1.0 - survive);

    // Crisp outer razor profile vs torn inner brush profile
    float tear = lerp(streak, inkRaw, uBrushInk * 0.70);
    float aRazor = smoothstep(1.06, 0.96, v);
    float aTail = smoothstep(-0.10, 0.18, v + edgeNoise * (0.8 + uErode * 2.0) + (0.5 - tear) * 0.42);
    float tipFeather = smoothstep(0.0, 0.05, u) * smoothstep(1.0, 0.952, u);

    float alpha = aRazor * aTail * tipFeather * reveal * survive;

    // Dry-brush breaks in trailing mid-to-tail region (never touches razor edge h < 0.22)
    float dryN = tex2D(noiseSamp, float2(u * 1.8 + uSeed * 7.7, vc * 7.0 + uSeed * 2.3)).r * 0.72
               + tex2D(noiseSamp, float2(u * 6.0 + uSeed, vc * 3.0 + 0.61)).r * 0.28;
    float dryZone = smoothstep(0.35, 0.68, u) * smoothstep(0.22, 0.48, h);
    float dryCut = smoothstep(0.58, 0.46, dryN);
    alpha *= 1.0 - dryCut * dryZone * uDryBrush * 0.82;

    // Split-bristle grooves activate as comet tail evaporates
    alpha *= 1.0 - laneGroove * tailZone * uSplitTail * saturate(uTailErode * 2.2) * 0.78;

    // Density modulation with gentle flash floor boost
    float densityGloss = saturate(0.45 + streak * 0.92);
    float densityInk = saturate(0.30 + inkField * 0.88 + streak * 0.24);
    alpha *= lerp(lerp(densityGloss, densityInk, uBrushInk), 1.0, uFlash * 0.40);
    alpha = saturate(alpha) * uOpacity * passMul;

    // 4-stop color ramp with razor tail widening toward finishing end
    float widen = uRazorTailWiden * smoothstep(0.38, 0.97, u);
    float3 col = lerp(uColCore, uColMid, smoothstep(0.02, 0.24 + widen * 0.16, h));
    col = lerp(col, uColDeep, smoothstep(0.30, 0.66, h));
    col = lerp(col, uColEdge, smoothstep(0.62, 1.00, h));

    // Subtle ink-wash shading on trailing side while preserving luminous Nihility hues
    float3 inkWash = lerp(uColEdge * 1.45, uColDeep * 1.05, smoothstep(0.12, 0.60, inkField));
    inkWash += uColMid * smoothstep(0.72, 0.95, ink2) * 0.42;
    col = lerp(col, inkWash, smoothstep(0.28, 0.68, h) * uBrushInk * 0.75);

    // Late-life cooling toward deep edge hue
    col = lerp(col, lerp(uColEdge, uColDeep * 0.60, h), uColorShift * 0.85);

    // Analytical Gaussian white-hot outer razor line
    float razor = exp(-pow(h / (0.072 * (1.0 + widen * 1.5)), 2.0));
    col += uColCore * razor * (1.15 + widen * 0.35) * (1.0 - uColorShift * 0.65);

    // Brush streaks + luminous violet-crimson dissolution burn + leading crest + landing flash
    col += uColMid * streak * (1.0 - h * 0.55) * 0.52 * (1.0 - uBrushInk * 0.45);
    col += lerp(uColMid, float3(1.25, 0.28, 0.55), 0.55) * burn * 2.2;
    col += uColCore * front * 2.4;
    col = lerp(col, col + uColCore * 0.55, saturate(uFlash));

    col *= dimMul;

    float glowAlpha = saturate(alpha + (front * 0.52 + burn * 0.24 + razor * 0.18 + uFlash * 0.16)
        * (1.0 - uBrushInk * 0.35) * uOpacity * reveal * tipFeather * survive * passMul);

    float3 outRgb = col * alpha
        + uColCore * (front * 0.32 + uFlash * 0.08) * (1.0 - uBrushInk * 0.25)
        * uOpacity * tipFeather * reveal * passMul * dimMul;

    return float4(outRgb, glowAlpha);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}
