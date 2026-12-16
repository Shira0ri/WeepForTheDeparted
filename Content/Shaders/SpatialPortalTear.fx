// ============================================================================
// SpatialPortalTear.fx
// Katana Reality-Tear shader for Naught's Beat-3 Spatial Portal Sure-Hit.
// Renders both states in one premultiplied quad (BlendState.AlphaBlend):
//   - Closed (uOpen = 0): razor-thin dormant crimson cut-line + reach glint.
//   - Crack-Open (uCrack = 1 -> 0): noise-jittered hyperbolic shatter ring.
//   - Open (uOpen -> 1): angled diamond tear peeking into monochrome Domain
//     rain/mist + jagged crimson rim + subtle SDF radial 3s decay arc +
//     final 0.75s collapse flicker.
// ps_3_0 / vs_3_0 (MojoShader-safe, branchless tex2D)
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uOpen;        // 0 = closed katana seam, 0..1 = pried-open diamond tear
float uCrack;       // 1..0 = hyperbolic shatter ring impulse on crack-open
float uDecay;       // 1..0 = remaining open-time fraction for radial decay arc
float uCollapse;    // 0..1 = final 0.75s collapse anticipation & flicker
float uReachGlint;  // 0..1 = subtle edge glint when owner is within slash reach
float uFlare;       // 0..1 = WCAG-capped recoil/flare highlight on slash hit
float uFade;        // 0..1 = overall alpha envelope (includes MP 0.35 dimming)
float uSeed;        // Per-portal deterministic phase seed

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

float4 PixelShaderFunction(PSInput input) : COLOR0
{
    // Centered coordinates -1..1 where Y is the katana cut-line axis and X is tear width.
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);

    // Sample noise unconditionally (MojoShader branchless rule).
    float2 nUv1 = float2(p.x * 0.42 + uSeed * 0.37, p.y * 0.55 - uTime * 0.48 + uSeed * 0.61);
    float2 nUv2 = float2(p.x * 0.85 - uTime * 0.18 + uSeed * 0.19, p.y * 1.15 - uTime * 0.92);
    float n1 = tex2D(noiseSamp, nUv1).r;
    float n2 = tex2D(noiseSamp, nUv2).r;

    // ------------------------------------------------------------------------
    // 1. Katana Reality-Tear Diamond SDF (transitions from thin seam to tear)
    // ------------------------------------------------------------------------
    float openAmt = saturate(uOpen);
    float halfH = 0.76;
    float seamHalfW = 0.032 + 0.012 * uReachGlint;
    float openHalfW = 0.32;
    float tearHalfW = lerp(seamHalfW, openHalfW, openAmt);

    // Subtle organic jaggedness along the tear edge (stronger when pried open).
    float edgeJitter = (n1 - 0.5) * (0.018 + 0.055 * openAmt)
                     + (n2 - 0.5) * (0.010 + 0.025 * openAmt);
    float ay = abs(p.y) / halfH;
    float taper = saturate(1.0 - ay * ay);
    float localHalfW = max(0.008, tearHalfW * taper + edgeJitter * taper);
    float distEdge = abs(p.x) - localHalfW;

    // Vertical endcap mask so the cut-line terminates crisply at +/- halfH.
    float yMask = 1.0 - smoothstep(0.92, 1.04, ay);
    float inside = (1.0 - smoothstep(-0.022, 0.012, distEdge)) * yMask;

    // ------------------------------------------------------------------------
    // 2. Monochrome Domain Interior (visible when pried open)
    // ------------------------------------------------------------------------
    // Vertical monochrome silver rain/mist streaks inside the dark abyssal tear.
    float rainStreak = pow(saturate(n2 * 1.18), 3.0) * (0.35 + 0.65 * n1);
    float depthFade = saturate(1.0 - abs(p.x) / max(localHalfW, 0.01));
    float3 colAbyss = float3(0.025, 0.022, 0.030);
    float3 colDomainSilver = float3(0.72, 0.75, 0.82);
    float3 colCrimson = float3(1.25, 0.08, 0.22);
    float3 colHotEdge = float3(1.75, 1.25, 1.38);

    float3 interiorCol = colAbyss + colDomainSilver * (rainStreak * 0.42 * openAmt);
    // Keep closed seam glowing crimson along its center; open tear reveals dark monochrome interior.
    float closedCore = (1.0 - openAmt) * exp(-abs(p.x) * 48.0) * yMask;
    interiorCol = lerp(colCrimson * 1.05 + colHotEdge * 0.45, interiorCol, openAmt);
    float aInterior = inside * lerp(0.88, 0.94, openAmt);

    // ------------------------------------------------------------------------
    // 3. Jagged Crimson Rim, Reach Glint & Slash Flare
    // ------------------------------------------------------------------------
    float rimWidth = lerp(34.0, 26.0, openAmt);
    float rimGlow = exp(-abs(distEdge) * rimWidth) * yMask * (0.78 + 0.35 * n1);
    float outerHalo = exp(-(distEdge * distEdge) / (0.085 * 0.085)) * yMask * (0.35 + 0.35 * openAmt);

    // Subtle sliding glint along the closed seam when owner is in slash reach.
    float glintWave = sin(p.y * 5.0 - uTime * 5.5 + uSeed * 6.2831853) * 0.5 + 0.5;
    float reachBoost = uReachGlint * (0.35 + 0.65 * glintWave) * rimGlow;

    // Slash flare: warm crimson tint at base, hot white-pink only on bright flare.
    float3 flareCol = lerp(colCrimson * 0.95, colHotEdge * 1.15, saturate(uFlare * 1.2 - 0.35));
    float3 rimCol = colCrimson * (rimGlow * 1.05 + outerHalo * 0.55)
                  + colHotEdge * (closedCore * 0.65 + reachBoost * 0.55)
                  + flareCol * (uFlare * (rimGlow * 0.85 + inside * 0.35));

    // ------------------------------------------------------------------------
    // 4. Crack-Open Noise-Jittered Hyperbolic Shatter Ring
    // ------------------------------------------------------------------------
    float crackInv = 1.0 - saturate(uCrack);
    float ringRadius = lerp(0.18, 0.88, crackInv);
    float ringJitter = (n1 - 0.5) * 0.045;
    float ringDist = abs(r + ringJitter - ringRadius);
    float ringBright = pow(0.016 / max(ringDist, 0.004), 1.45) * saturate(uCrack * 1.35) * (1.0 - smoothstep(0.82, 1.0, r));
    ringBright = min(ringBright, 2.2);
    float3 shatterCol = lerp(colCrimson, colHotEdge, 0.45) * ringBright;

    // ------------------------------------------------------------------------
    // 5. Crisp SDF Radial Decay Arc (Open state 3s countdown)
    // ------------------------------------------------------------------------
    float twoPi = 6.2831853;
    float angleNorm = fmod(atan2(p.x, -p.y) + twoPi, twoPi) / twoPi;
    float decayMask = step(angleNorm, saturate(uDecay));
    float arcRing = exp(-abs(r - 0.82) * 58.0) * decayMask * openAmt * step(0.01, uDecay);
    float3 arcCol = lerp(colCrimson, colDomainSilver, 0.35) * (arcRing * 0.58);

    // ------------------------------------------------------------------------
    // 6. Final 0.75s Collapse Flicker & Premultiplied Output
    // ------------------------------------------------------------------------
    float flicker = 1.0 - uCollapse * 0.28 * (0.5 + 0.5 * sin(uTime * 38.0 + uSeed * 12.0));
    float3 finalRgb = (interiorCol * aInterior + rimCol + shatterCol + arcCol) * flicker;
    float finalAlpha = saturate(
        aInterior
        + rimGlow * 0.78
        + outerHalo * 0.38
        + ringBright * 0.55
        + arcRing * 0.45
        + closedCore * 0.55
    ) * flicker;

    float env = saturate(uFade);
    return float4(finalRgb * env, finalAlpha * env) * input.Color;
}

technique Technique1
{
    pass SpatialPortalTearPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
