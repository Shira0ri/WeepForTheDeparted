// ============================================================================
// PassingShoreAnomaly.fx — Floating Outer-Ocean Nihility Singularity
//
// Sampler bindings:
//   s0 (uImage0) : Tileable soft noise texture (LinearWrap, supplied via SpriteBatch).
//
// Coordinate space:
//   coords (TEXCOORD0) in [0, 1]^2 quad UV centered on the floating anomaly anchor.
//   Signed radial space p = (coords - 0.5) * 2.0 spans [-1, 1]^2.
//
// Design:
//   Visually cohesive with BlackHoleSky.fx and OctoboltRift.fx:
//   - Pure black circular event horizon shadow scaled smoothly by uOpen / uDissolve
//   - Razor-thin white-silver inner photon ring hugging the exact shadow perimeter
//   - Continuous ChrySMin Omega-curve upper lensed arch & lower lensed crescent
//   - Tilted (~8 deg) velocity-sheared monochrome/violet accretion disk with
//     subtle crimson-rose gleam and dark absorption lanes
//   - Inward white-violet accretion streaks intensifying during Phase 1-2 (uPull)
//   - Controlled crimson-white horizon pulse during Phase 3 (uFlare, reduced-flash safe)
//
// Strict premultiplied alpha output for BlendState.AlphaBlend.
// 100% branchless ps_3_0 (FNA3D / MojoShader safe).
// ============================================================================

#include "ChrysosMath.fxh"

sampler2D uImage0 : register(s0);

float uTime;
float uOpen;          // 0..1 presence & gentle swell envelope
float uDissolve;      // 0..1 inward collapse dissolution
float uPull;          // 0..1 Phase 1-2 inward accretion pull intensity
float uFlare;         // 0..1 Phase 3 manifestation horizon pulse
float uReducedFlash;  // 0..1 comfort toggle dampening flare and shimmer
float3 uCrimson;      // Subtle crimson-rose gleam tint
float3 uViolet;       // Electric-violet outer optical bloom tint

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float2 p = (coords - 0.5) * 2.0;
    float dist = length(p);

    // Collapse smoothly inward during dissolution while keeping non-zero safe radius.
    float openEnv = saturate(uOpen);
    float dissolveEnv = saturate(uDissolve);
    float collapse = 1.0 - dissolveEnv * 0.88;
    float R = max(0.20 * lerp(0.45, 1.0, openEnv) * collapse, 0.008);
    float invR = 1.0 / R;

    // Gentle ~8 deg counterclockwise tilt matching BlackHoleSky.fx orientation.
    float2 d = float2(
        p.x * 0.990268 + p.y * 0.139173,
       -p.x * 0.139173 + p.y * 0.990268
    );

    float edgeDist = dist - R;
    float outsideCore = smoothstep(-0.008, 0.012, edgeDist);
    float coreShadow = 1.0 - outsideCore;

    // Dampen high-frequency pulse speed/amplitude when ReducedFlash is active.
    float flashScale = lerp(1.0, 0.38, saturate(uReducedFlash));
    float t = uTime * lerp(1.0, 0.65, saturate(uReducedFlash));
    float pull = saturate(uPull);
    float flare = saturate(uFlare) * flashScale;

    // Linear HDR palette: stark incandescent white-silver core, violet optical bloom, faint crimson gleam.
    float3 colCore = float3(1.00, 0.96, 1.00);
    float3 colSilver = float3(0.86, 0.78, 0.98);
    float3 colViolet = uViolet * 1.35;
    float3 colCrimson = uCrimson * 1.45;
    float3 colDeep = uViolet * 0.36 + uCrimson * 0.14;

    // 1) Razor-thin inner photon ring hugging the exact black-hole shadow perimeter.
    float photonDist = abs(edgeDist - R * 0.020);
    float photonCore = exp(-photonDist / (R * 0.030)) * (1.85 + 0.55 * pull + 0.90 * flare);
    float photonHalo = exp(-photonDist / (R * 0.115)) * (0.45 + 0.25 * pull);
    float photonWeight = lerp(0.58, 1.0, 1.0 - smoothstep(-0.40, 0.22, d.y * invR));
    float3 hdr = (colCore * photonCore + colSilver * photonHalo) * photonWeight * outsideCore;

    // 2) Continuous Omega-curve upper lensed arch (flows RIGHT -> LEFT).
    float omegaSdf = ChrySMin(dist - R * 1.38, -d.y - R * 0.02, R * 0.42);
    float omegaDist = abs(omegaSdf);
    float upperVis = (1.0 - smoothstep(-R * 0.02, R * 0.22, d.y))
                   * (1.0 - smoothstep(R * 1.65, R * 3.85, abs(d.x)));
    float archAngle = ChrySafeAtan2(max(-d.y, 0.0), -d.x);
    float arcCoord = archAngle * 1.40 + (d.x * invR) * 0.55;
    float archNoiseA = tex2D(uImage0, float2(arcCoord * 0.28 + t * (0.14 + 0.10 * pull), omegaSdf * invR * 0.85)).r;
    float archNoiseB = tex2D(uImage0, float2(arcCoord * 0.52 + t * 0.24, omegaSdf * invR * 1.65 + 0.37)).r;
    float archCore = exp(-omegaDist / (R * 0.048)) * (1.25 + 0.70 * archNoiseA) * upperVis;
    float archBloom = exp(-omegaDist / (R * 0.24)) * (0.48 + 0.36 * archNoiseB) * upperVis;
    float gapAtten = lerp(0.32, 1.0, smoothstep(R * 0.98, R * 1.36, dist));
    hdr += (colCore * archCore + lerp(colViolet, colCrimson, 0.28 + 0.24 * archNoiseB) * archBloom)
         * outsideCore * gapAtten;

    // 3) Delicate lower lensed crescent beneath the shadow.
    float lowerR = R * 1.30;
    float lowerDist = abs(dist - lowerR);
    float bottomFocus = pow(max(saturate(d.y / max(dist, 0.0001)), 1e-4), 3.6);
    float lowerAngle = ChrySafeAtan2(max(d.y, 0.0), -d.x);
    float lowerNoise = tex2D(uImage0, float2(lowerAngle * 0.35 + t * 0.20, lowerDist * invR * 0.45 + 0.61)).r;
    float lowerCore = exp(-lowerDist / (R * 0.042)) * (0.95 + 0.55 * lowerNoise) * bottomFocus;
    float lowerGlow = exp(-lowerDist / (R * 0.18)) * 0.46 * bottomFocus;
    hdr += (colSilver * lowerCore + colViolet * lowerGlow) * outsideCore;

    // 4) Tilted velocity-sheared monochrome/violet accretion disk with crimson gleam (LEFT -> RIGHT).
    float frontMask = smoothstep(-R * 0.06, R * 0.16, d.y);
    float diskVis = lerp(outsideCore, 1.0, frontMask);
    float shearX = d.x * invR * 0.34 - t * (0.16 + 0.18 * pull);
    float shearY = d.y * invR;
    float diskWarp = tex2D(uImage0, float2(shearX * 0.45, shearY * 0.55 + t * 0.05)).g - 0.5;
    float warpedY = shearY + diskWarp * 0.18;
    float streakA = tex2D(uImage0, float2(shearX, warpedY * 2.4)).r;
    float streakB = tex2D(uImage0, float2(shearX * 1.75 - t * 0.12, warpedY * 4.0 + 0.43)).r;
    float darkLanes = lerp(0.24, 1.0, smoothstep(0.22, 0.68, streakB));

    float diskThin = exp(-abs(d.y - R * 0.02) / (R * 0.058));
    float diskSheet = exp(-abs(d.y - R * 0.06) / (R * 0.24));
    float diskRadial = 1.0 - smoothstep(R * 1.05, R * 4.25, abs(d.x));
    float wispy = diskSheet * diskRadial * (0.34 + 0.72 * streakA) * darkLanes * diskVis;
    float frontCore = diskThin * (1.0 - smoothstep(R * 0.75, R * 3.55, abs(d.x)))
                    * (1.05 + 0.55 * streakA) * diskVis;

    // Subtle crimson gleam along the inner accretion shoulders.
    float crimsonBelt = exp(-abs(abs(d.x) - R * 1.55) / (R * 0.55)) * diskSheet * diskVis;
    float3 diskTint = lerp(colViolet * 0.85 + colDeep, colCrimson, saturate(0.25 + 0.55 * crimsonBelt + 0.35 * flare));
    float3 diskHdr = diskTint * (wispy * 1.15)
                   + colCore * (frontCore * 1.08)
                   + colCrimson * (crimsonBelt * (0.58 + 0.65 * flare));

    // Front accretion band crosses cleanly in front of the black event horizon shadow.
    float diskOcclude = smoothstep(0.08, 0.55, wispy * 0.65 + frontCore * 0.85) * frontMask;
    float shadowCut = diskOcclude * coreShadow;
    hdr = hdr * (1.0 - shadowCut * 0.90) + diskHdr;

    // 5) Inward white-violet accretion pull streaks during Phase 1-2.
    float theta = ChrySafeAtan2(p.y, p.x);
    float pullFlow = tex2D(uImage0, float2(theta * 0.95, dist * 1.85 + t * 0.95)).r;
    float pullBand = smoothstep(R * 1.08, R * 1.65, dist) * (1.0 - smoothstep(0.52, 0.95, dist));
    float pullFilaments = pow(max(saturate(pullFlow), 1e-4), 2.4) * pullBand * pull;
    hdr += lerp(colViolet, colCore, 0.55) * (pullFilaments * 1.45);

    // 6) Controlled crimson-white manifestation pulse ring during Phase 3.
    float flareRingR = lerp(R * 1.10, 0.88, saturate(uFlare));
    float flareRing = exp(-abs(dist - flareRingR) / 0.055) * flare;
    float flareCorona = exp(-max(edgeDist, 0.0) / 0.24) * flare * 0.95;
    hdr += (colCore * (flareRing * 1.15 + flareCorona * 0.55) + colCrimson * (flareRing * 0.95 + flareCorona));

    // Soft atmospheric twilight halo around the singularity.
    float outerFade = 1.0 - smoothstep(0.64, 0.98, dist);
    float atmoHaze = exp(-length(float2(d.x * 0.50, d.y * 1.05)) / (R * 1.85)) * 0.32 * outsideCore;
    hdr += colDeep * atmoHaze;

    // Display-mapped color with pitch-black core interior & clean silhouette alpha.
    float3 displayCol = ChryHdrToDisplay(hdr);
    float glowAlpha = saturate(max(hdr.r, max(hdr.g, hdr.b)) * 1.30);
    float coreAlpha = coreShadow * 0.98;
    float silhouetteAlpha = saturate(max(coreAlpha, glowAlpha)) * outerFade;
    float masterAlpha = silhouetteAlpha * openEnv * (1.0 - dissolveEnv) * sampleColor.a;

    // Pure black shadow interior stays deeply opaque black except where front accretion disk crosses.
    float3 finalRgb = displayCol * lerp(1.0, diskOcclude, coreShadow * (1.0 - flare * 0.25));
    return float4(finalRgb * masterAlpha, masterAlpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
