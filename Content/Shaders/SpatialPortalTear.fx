// ============================================================================
// SpatialPortalTear.fx
// Katana Reality-Tear shader for Naught's Beat-3 Spatial Portal Sure-Hit and
// target-side exit portals.
// Renders in one premultiplied quad (BlendState.AlphaBlend):
//   - Closed (uOpen = 0): razor-thin dormant Void Violet cut-line + reach glint.
//   - Crack-Open (uCrack = 1 -> 0): crimson-tinted hyperbolic shatter ring.
//   - Open (uOpen -> 1): angled diamond tear acting as a true screen-space
//     parallax window into the Nihility Domain (matching BlackHoleSky.fx event
//     horizon, Omega lensed arch, tilted accretion disk, and obsidian waterline)
//     framed by a jagged Void Violet rim, crimson slash-hit flare, and optional
//     SDF radial 3s decay arc (omitted when uDecay == 0 for exit portals).
// ps_3_0 / vs_3_0 (MojoShader-safe, branchless tex2D)
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uOpen;         // 0 = closed katana seam, 0..1 = pried-open diamond tear
float uCrack;        // 1..0 = hyperbolic shatter ring impulse on crack-open
float uDecay;        // 1..0 = remaining open-time fraction for radial decay arc (0 hides arc)
float uCollapse;     // 0..1 = final 0.75s collapse anticipation & flicker
float uReachGlint;   // 0..1 = subtle edge glint when owner is within slash reach
float uFlare;        // 0..1 = WCAG-capped crimson-tinted recoil/flare highlight on slash hit
float uFade;         // 0..1 = overall alpha envelope (includes MP 0.35 dimming)
float uSeed;         // Per-portal deterministic phase seed

// Screen-space Nihility Domain peek parameters (matched to BlackHoleSky.fx).
float2 uResolution;   // Viewport pixel size (Main.screenWidth, Main.screenHeight)
float2 uDomainCenter; // Screen UV of black hole center (BlackHoleCenter.X, horizonY)
float uHorizonY;      // Screen UV of obsidian waterline
float4 uHorizonShape; // (eventHorizonR, photonTightness, photonHaloTightness, unused)
float4 uDiskShape;    // (cosTilt, sinTilt, unused, unused)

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
    float4 ClipPos : TEXCOORD1;
};

// Polynomial smooth-min matching BlackHoleSky.fx for the Omega-curve lensed arch.
float SMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

PSInput VertexShaderFunction(VSInput v)
{
    PSInput o;
    o.Position = mul(v.Position, transformMatrix);
    o.Color = v.Color;
    o.TexCoords = v.TexCoords;
    o.ClipPos = o.Position;
    return o;
}

float4 PixelShaderFunction(PSInput input) : COLOR0
{
    // Centered coordinates -1..1 where Y is the katana cut-line axis and X is tear width.
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);

    // Exact screen-space UV (0..1, top-left origin) for parallax Domain window.
    float2 ndc = input.ClipPos.xy / max(input.ClipPos.w, 0.0001);
    float2 screenUv = float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5);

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
    // 2. Screen-Space Nihility Domain Peek (matched to BlackHoleSky.fx)
    // ------------------------------------------------------------------------
    float horizonY = uHorizonY;
    float waterDepth = max(screenUv.y - horizonY, 0.0);
    float isRefl = step(horizonY, screenUv.y);
    float waveOffset = waterDepth * sin(waterDepth * 34.0 - uTime * 2.2) * 0.018;
    float2 domUv = float2(
        screenUv.x + waveOffset * isRefl,
        lerp(screenUv.y, horizonY - waterDepth * 0.90, isRefl)
    );

    float aspect = uResolution.x / max(uResolution.y, 1.0);
    float2 delta = domUv - uDomainCenter;
    delta.x *= aspect;
    float dist = length(delta);

    float R = max(uHorizonShape.x, 0.05);
    float2 d = float2(
        delta.x * uDiskShape.x + delta.y * uDiskShape.y,
        -delta.x * uDiskShape.y + delta.y * uDiskShape.x
    );

    // Event horizon shadow & photon ring.
    float edgeDist = dist - R;
    float outsideCore = smoothstep(-0.002, 0.006, edgeDist);
    float photonCore = exp(-abs(edgeDist) * uHorizonShape.y);
    float photonHalo = exp(-abs(edgeDist) * uHorizonShape.z) * 0.42;
    float photonWeight = lerp(0.50, 1.0, smoothstep(0.15, -0.35, d.y / R));

    // Continuous Omega-curve upper lensed arch.
    float archR = R * 1.38;
    float omegaSdf = SMin(dist - archR, -d.y - R * 0.02, R * 0.42);
    float upperVis = smoothstep(0.08, -0.18, d.y / R);
    float archCore = exp(-abs(omegaSdf) / (R * 0.042)) * upperVis;
    float archWide = exp(-abs(omegaSdf) / (R * 0.24)) * 0.36 * upperVis;
    float gapAtten = lerp(0.28, 1.0, smoothstep(R * 1.02, R * 1.24, dist));

    // Front tilted accretion disk with sheared noise streaks (unconditional tex2D).
    float diskStreak = tex2D(
        noiseSamp,
        float2(d.x / R * 0.42 - uTime * 0.14, d.y / R * 4.5 + uSeed * 0.31)
    ).r;
    float frontMask = smoothstep(-R * 0.05, R * 0.14, d.y);
    float diskVis = lerp(outsideCore, 1.0, frontMask);
    float frontBand = exp(-abs(d.y) / (R * 0.068))
                    * smoothstep(R * 2.4, R * 0.2, abs(d.x))
                    * (0.72 + 0.56 * diskStreak)
                    * diskVis;

    // Distant atmospheric haze, rain streaks, and obsidian waterline seam.
    float atmoHaze = exp(-dist * 1.75) * 0.34 * outsideCore;
    float rainStreak = pow(saturate(n2 * 1.18), 3.0) * (0.35 + 0.65 * n1);
    float horizonSeam = exp(-abs(screenUv.y - horizonY) * 85.0) * 0.52;

    // Palette: Acheron Void Violet + Monochrome Domain + Crimson Flare/Crack Accents.
    float3 colAbyss = float3(0.018, 0.012, 0.028);
    float3 colDomainCore = float3(0.96, 0.93, 1.00);
    float3 colDomainSilver = float3(0.72, 0.74, 0.86);
    float3 colDomainViolet = float3(0.36, 0.10, 0.68);
    float3 colVioletDeep = float3(0.42, 0.07, 0.78);
    float3 colVioletBright = float3(0.84, 0.24, 1.42);
    float3 colHotViolet = float3(1.48, 1.18, 1.82);
    float3 colCrimsonFlare = float3(1.40, 0.10, 0.28);
    float3 colHotCrimson = float3(1.78, 1.20, 1.38);

    float3 domainHdr = colAbyss;
    domainHdr += (colDomainCore * photonCore + colDomainSilver * photonHalo) * photonWeight * outsideCore;
    domainHdr += (colDomainCore * archCore * 0.85 + colDomainSilver * archWide + colDomainViolet * archWide * 0.65)
               * outsideCore * gapAtten;
    domainHdr += (colDomainCore * 0.85 + colDomainSilver * 0.35) * frontBand;
    domainHdr += colDomainViolet * atmoHaze;
    domainHdr *= lerp(1.0, 0.58, isRefl);
    domainHdr += colDomainCore * horizonSeam;
    domainHdr += colDomainSilver * (rainStreak * 0.32 * openAmt);

    // Keep closed seam glowing Void Violet along its center; open tear reveals the Domain window.
    float closedCore = (1.0 - openAmt) * exp(-abs(p.x) * 48.0) * yMask;
    float3 interiorCol = lerp(colVioletBright * 1.05 + colHotViolet * 0.42, domainHdr, openAmt);
    float aInterior = inside * lerp(0.88, 0.96, openAmt);

    // ------------------------------------------------------------------------
    // 3. Jagged Void Violet Rim, Reach Glint & Crimson Slash Flare
    // ------------------------------------------------------------------------
    float rimWidth = lerp(34.0, 26.0, openAmt);
    float rimGlow = exp(-abs(distEdge) * rimWidth) * yMask * (0.78 + 0.35 * n1);
    float outerHalo = exp(-(distEdge * distEdge) / (0.085 * 0.085)) * yMask * (0.35 + 0.35 * openAmt);

    // Subtle sliding glint along the closed seam when owner is in slash reach.
    float glintWave = sin(p.y * 5.0 - uTime * 5.5 + uSeed * 6.2831853) * 0.5 + 0.5;
    float reachBoost = uReachGlint * (0.35 + 0.65 * glintWave) * rimGlow;

    // Crimson accent strictly on slash-hit flare impulses.
    float3 flareCol = lerp(colCrimsonFlare * 1.05, colHotCrimson * 1.15, saturate(uFlare * 1.2 - 0.35));
    float3 rimCol = colVioletBright * (rimGlow * 1.02)
                  + colVioletDeep * (outerHalo * 0.68)
                  + colHotViolet * (closedCore * 0.65 + reachBoost * 0.55)
                  + flareCol * (uFlare * (rimGlow * 0.90 + inside * 0.38));

    // ------------------------------------------------------------------------
    // 4. Crack-Open Crimson-Tinted Hyperbolic Shatter Ring
    // ------------------------------------------------------------------------
    float crackInv = 1.0 - saturate(uCrack);
    float ringRadius = lerp(0.18, 0.88, crackInv);
    float ringJitter = (n1 - 0.5) * 0.045;
    float ringDist = abs(r + ringJitter - ringRadius);
    float ringBright = pow(0.016 / max(ringDist, 0.004), 1.45) * saturate(uCrack * 1.35) * (1.0 - smoothstep(0.82, 1.0, r));
    ringBright = min(ringBright, 2.2);
    float3 shatterCol = lerp(colCrimsonFlare, colHotCrimson, 0.40) * ringBright;

    // ------------------------------------------------------------------------
    // 5. Crisp SDF Radial Decay Arc (Open state 3s countdown; hidden if uDecay == 0)
    // ------------------------------------------------------------------------
    float twoPi = 6.2831853;
    float angleNorm = fmod(atan2(p.x, -p.y) + twoPi, twoPi) / twoPi;
    float decayMask = step(angleNorm, saturate(uDecay));
    float arcRing = exp(-abs(r - 0.82) * 58.0) * decayMask * openAmt * step(0.01, uDecay);
    float3 arcCol = lerp(colVioletBright, colDomainSilver, 0.35) * (arcRing * 0.58);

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
