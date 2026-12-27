// ============================================================================
// ScreenBreakFinisher.fx — Multi-Pass Screen-Break Finisher & HDR Bloom Pipeline
//
// Sampler bindings (vary per pass; all LinearClamp):
//   s0 (uPrimary)   : Scene grab / previous HDR pass RT / ImpactAtlas / fallback cavity
//   s1 (uSecondary) : Snap1Emit / inner pane warp / cavity / encoded shards / cracks / bloom oct1
//   s2 (uMask)      : Masks / outer pane warp / emit / shard bloom / bloom oct2
//   s3 (uFourth)    : Cavity / outer pane shade / hairline trench / ungraded scene (audience)
//
// Coordinate space:
//   uv (TEXCOORD0) in [0, 1]^2 screen UV; ScreenUV() projects uv along uSplitLine
//   into canonical 16:9 (960x540) art UV space.
//
// Parameters:
//   uScreenSize / uTexelSize         : Viewport pixel size and bloom RT inverse size
//   uSplitLine / uBreakParams        : Projected fault origin/direction and tear weights
//   uProgress / uTime / uSnap1Advance: Timeline progress, seconds, and Snap1 reveal
//   uCrimsonStart / uCraterStart     : Phase transition thresholds
//   uHotMix / uMelt / uPulse         : Rim heat, end-melt, and surge modulation
//   uHdrEncodeScale / uSoften        : Shared HDR shard encoding scale & flash softening
//   uAudienceActive / uAudienceCenter / uAudienceRadius : MP audience mask
//
// Techniques:
//   Snap1PreBreak, RefractAndCavity, TrenchesAndBase, CompositeShards,
//   CracksAndCollapse, HdrBloomExtract, HdrBloomBlurH, HdrBloomBlurV,
//   FilmicTonemap, ImpactAtlas, Aftermath, Technique1 (fallback)
// ============================================================================

#include "ChrysosBlur.fxh"

sampler2D uPrimary : register(s0);
sampler2D uSecondary : register(s1);
sampler2D uMask : register(s2);
sampler2D uFourth : register(s3);

float2 uScreenSize;
float2 uTexelSize;
float4 uSplitLine;
float4 uBreakParams;
float uCrimsonStart;
float uCraterStart;
float uProgress;
float uTime;
float uSoften;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uHotMix;
float uMelt;
float uPulse;
float uSnap1Advance;
float uHdrEncodeScale;

// Restored v70 off-center epicenter in canonical 960x540 (16:9) art UV space.
static const float2 EPICENTER_ART = float2(340.0 / 960.0, 228.0 / 540.0);

// Map screen UV into canonical 960x540 (16:9) art UV using isotropic cover scaling and runtime X-mirror.
// uSplitLine.xy = center UV (0.5, 0.5); uSplitLine.z = facing mirror sign (+1 right, -1 left).
float2 ScreenUV(float2 uv)
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float coverScale = min(1.0, (16.0 / 9.0) / max(aspect, 0.001));
    float flipX = uSplitLine.z < 0.0 ? -1.0 : 1.0;
    float2 delta = uv - uSplitLine.xy;
    return float2(delta.x * flipX * (aspect * (9.0 / 16.0)), delta.y) * coverScale + 0.5;
}

// Converts canonical 16:9 art-UV displacement vectors into viewport screen-UV offsets (matching ScreenUV).
float2 ArtToScreenScale()
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float coverScale = min(1.0, (16.0 / 9.0) / max(aspect, 0.001));
    float flipX = uSplitLine.z < 0.0 ? -1.0 : 1.0;
    return float2(flipX / max(aspect * (9.0 / 16.0) * coverScale, 0.001), 1.0 / max(coverScale, 0.001));
}

// Smooth border fade near the 960x540 frame boundary (eliminates hard vertical edge artifacts).
float InBounds(float2 art)
{
    float2 lo = smoothstep(0.0, 0.015, art);
    float2 hi = smoothstep(1.0, 0.985, art);
    return lo.x * lo.y * hi.x * hi.y;
}

// Luminance-mapped hot crimson ramp: deep burgundy -> blood crimson -> incandescent pale-rose/white core.
float3 HotCrimsonRamp(float energy)
{
    float e = max(energy, 0.0);
    float3 deep = float3(0.42, 0.012, 0.028);
    float3 crimson = float3(1.65, 0.032, 0.052);
    float3 incandescent = float3(3.40, 2.75, 2.95);
    float mid = smoothstep(0.05, 0.65, e);
    float hot = smoothstep(0.72, 1.85, e);
    return lerp(lerp(deep, crimson, mid), incandescent, hot) * e;
}

float3 EvalDynRimSpec(float hot)
{
    float h = pow(max(hot, 1e-5), 1.35);
    return float3(1.45 + 3.05 * hot, 0.045 + 3.35 * h, 0.065 + 3.60 * h);
}

// Edge-localized RGB chromatic aberration tightly along fracture masks and seams.
// Hoisted unconditional taps avoid implicit derivatives inside pixel-varying branches.
float3 SampleChromatic(sampler2D tex, float2 uv, float2 dir, float amount)
{
    float2 baseUV = saturate(uv);
    float2 offset = (amount > 0.00005) ? dir * amount : float2(0.0, 0.0);
    float r = tex2D(tex, saturate(baseUV + offset)).r;
    float g = tex2D(tex, baseUV).g;
    float b = tex2D(tex, saturate(baseUV - offset)).b;
    return float3(r, g, b);
}

float AudienceMask(float2 uv)
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 d = uv - uAudienceCenter;
    d.x *= aspect;
    float edge = 2.0 / max(uScreenSize.y, 1.0);
    return lerp(1.0, 1.0 - smoothstep(uAudienceRadius - edge, uAudienceRadius, length(d)), saturate(uAudienceActive));
}

// Phase 1 (Pre-Shatter Fracture): planar -11.5 deg shear, per-cell Voronoi refraction + facet glints,
// edge-localized chromatic aberration, anamorphic slash flare, and 3-tier angular crystalline cracks.
// Bindings: s0 = grabRt, s1 = Snap1Emit (du, dv, rim_emit/3, fault_occ), s2 = Masks (body, facet_glint, arrival, stress_core), s3 = Cavity.
float4 PS_Snap1PreBreak(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float u = saturate(uSnap1Advance);

    float2 p = (art - EPICENTER_ART) * float2(16.0 / 9.0, 1.0);
    float2 cutDir = float2(0.979925, -0.199368);
    float2 cutNrm = float2(0.199368, 0.979925);
    float sAlong = dot(p, cutDir);
    float sPerp = dot(p, cutNrm);
    float rCenter = length(p);

    // Subtle crystalline micro-kink along the diagonal cut axis.
    float jag = sin(sAlong * 34.0 + 0.6) * 0.55 + sin(sAlong * 83.0 - 1.1) * 0.45;
    float centerEnv = exp(-sAlong * sAlong * 1.9);
    float sBent = sPerp - jag * 0.0042 * centerEnv * smoothstep(0.14, 0.42, u);
    float absPerp = abs(sBent);

    float4 emit = tex2D(uSecondary, saturate(art)) * inside;
    float4 masks = tex2D(uMask, saturate(art)) * inside;
    float4 cavity = tex2D(uFourth, saturate(art)) * inside;

    // Crack propagation wave (arrival decoded from [0, 1] -> [-0.25, 1.50]).
    float arrival = -0.25 + 1.75 * masks.b;
    float crackAdv = smoothstep(0.12, 0.88, u);
    float reveal = (1.0 - smoothstep(crackAdv - 0.12, crackAdv + 0.14, arrival)) * inside;

    // Directional planar shear along the -11.5 deg cut + per-cell Voronoi refraction displacement.
    float2 artToScreen = ArtToScreenScale();
    float flipX = uSplitLine.z < 0.0 ? -1.0 : 1.0;
    float shearAmt = smoothstep(0.08, 0.44, u) * (20.0 / 960.0);
    float sideSign = smoothstep(-0.003, 0.003, sBent) * 2.0 - 1.0;
    float2 shearOff = cutDir * (sideSign * shearAmt * float2(1.0, 16.0 / 9.0)) * artToScreen;

    float paneAmt = smoothstep(0.24, 0.78, u) * inside;
    float2 voronoiOff = (emit.rg - 0.5) * float2(56.0 / 960.0, 56.0 / 540.0) * paneAmt * artToScreen;
    float2 refractedUV = uv + (shearOff + voronoiOff) * inside;

    // Edge-localized chromatic aberration tightly along fracture masks and the main slash seam.
    float seamMask = exp(-absPerp / 0.016) * smoothstep(0.04, 0.25, u);
    float edgeMask = saturate(max(masks.r * reveal, seamMask));
    float caAmount = edgeMask * (4.5 / max(uScreenSize.x, 1.0));
    float3 sceneRgb = SampleChromatic(uPrimary, refractedUV, float2(cutNrm.x * flipX, cutNrm.y), caAmount);

    // Flat-shaded Voronoi facet glints: select glass panes catch sharp white/crimson specular flashes while others darken.
    float facet = masks.g * paneAmt;
    float facetDark = (1.0 - smoothstep(0.05, 0.22, masks.g)) * 0.16 * paneAmt * (1.0 - smoothstep(0.15, 0.95, rCenter));
    sceneRgb *= (1.0 - facetDark);
    float3 facetTint = lerp(float3(1.05, 0.20, 0.28), float3(1.45, 1.32, 1.38), smoothstep(0.45, 0.92, masks.g));
    sceneRgb += facetTint * (facet * 0.26 * (0.45 + 0.55 * (sin(u * 9.0 + rCenter * 6.0) * 0.5 + 0.5)));

    // Carve razor-sharp 3-tier angular crystalline crack trenches.
    float clawSeed = smoothstep(0.18, 0.48, u);
    float crackOcc = saturate(max(masks.a * clawSeed * 0.85, masks.r * reveal));
    float epicenterVoid = cavity.r * smoothstep(0.68, 0.96, u) * (1.0 - smoothstep(0.08, 0.32, rCenter));
    float totalOcc = saturate(max(crackOcc, epicenterVoid));
    sceneRgb = lerp(sceneRgb, float3(0.008, 0.001, 0.003), totalOcc);

    // A pixel-width incision, fading quickly without a screen-filling flare.
    float seamPixels = absPerp * max(uScreenSize.y, 1.0) * artToScreen.y;
    float seamGlint = (1.0 - smoothstep(1.0, 3.0, seamPixels))
                    * exp(-abs(sAlong) * 1.45) * (1.0 - smoothstep(0.05, 0.30, u));
    sceneRgb += float3(1.8, 0.55, 0.60) * seamGlint;

    // 3-tier angular crystalline crack radiance (epicenter-concentrated via luminance-mapped hot crimson ramp).
    float radialAtten = 1.0 - 0.65 * smoothstep(0.30, 1.05, rCenter);
    float rimEnergy = emit.b * 3.0 * reveal * radialAtten;
    sceneRgb += HotCrimsonRamp(rimEnergy * 0.85);

    return float4(max(sceneRgb, 0.0), 1.0);
}

// Phase 2 Pass 1: Inner tempered-glass pane refraction + outer Voronoi/radial panes with strong UV stagger & chromatic edge split.
float4 PS_RefractAndCavity(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 inner = tex2D(uSecondary, saturate(art)) * inside;
    float4 warp = tex2D(uMask, saturate(art)) * inside;
    float4 shade = tex2D(uFourth, saturate(art)) * inside;

    // Layer 0: Inner fractured mirror panes (strong UV displacement so world cleanly stair-steps across every crack)
    float2 artToScreen = ArtToScreenScale();
    float paneEnv = inside * smoothstep(12.562, 12.645, uTime) * (1.0 - 0.85 * uMelt);
    float2 innerOff = (inner.rg - 0.5) * float2(56.0 / 960.0, 56.0 / 540.0) * paneEnv * artToScreen;
    float innerMag = length(innerOff);
    float2 caDir = innerMag > 1e-5 ? innerOff / innerMag : float2(1.0, 0.0);
    float3 sceneRgb = SampleChromatic(uPrimary, uv + innerOff, caDir, innerMag * 0.22);

    float paneMask = smoothstep(0.02, 0.14, inner.a) * paneEnv;
    float3 mirrorShaded = sceneRgb * (1.0 - inner.a * 0.34)
                        + float3(0.94, 0.96, 1.00) * (inner.b * 0.34);
    sceneRgb = lerp(sceneRgb, mirrorShaded, paneMask);

    // Layer 1: Outer irregular Voronoi/radial tempered-glass panes with staggered pop & rotational UV jitter
    float rawU = saturate((uTime - 12.645) / (12.765 - 12.645));
    float delayScaled = warp.b * 0.50 * 0.45;
    float localU = saturate((rawU - delayScaled) / max(1.0 - delayScaled, 0.25));
    float popMask = (1.0 - pow(max(1.0 - localU, 1e-5), 2.3)) * step(12.645, uTime);
    float wPlate = saturate(popMask * shade.a) * inside;

    float2 outerOff = (warp.rg - 0.5) * float2(108.0 / 960.0, 108.0 / 540.0) * popMask * artToScreen;
    float outerMag = length(outerOff);
    float2 outerCaDir = outerMag > 1e-5 ? outerOff / outerMag : float2(1.0, 0.0);
    float3 reflected = SampleChromatic(uPrimary, uv + outerOff, outerCaDir, outerMag * 0.18 * wPlate);

    float holdU = saturate((uTime - 12.720) / (13.575 - 12.720));
    float holdSmooth = holdU * holdU * (3.0 - 2.0 * holdU);
    float sweepRad = 0.3839724 * (0.25 * holdU + 0.75 * holdSmooth);
    float specGain = 0.86 + 0.38 * holdSmooth;
    float lightAng = -0.9075712 + sweepRad;

    float sGrad = shade.r * 2.0 - 1.0;
    float tiltAng = (shade.g * 2.0 - 1.0) * 3.14159265;
    float ndotl = clamp(cos(tiltAng) * cos(lightAng) + sin(tiltAng) * sin(lightAng), -1.0, 1.0);
    float sweptGrad = clamp(sGrad + 0.32 * sin(sweepRad * 2.2) + 0.22 * ndotl, -1.0, 1.0);

    float lower = smoothstep(0.44, 0.53, art.y);
    float upper = 1.0 - lower;
    float category = floor(warp.a * 6.0 + 0.5);
    float isSilver = step(2.5, category) * step(category, 3.5) * lower;
    float ndotlPos = max(ndotl, 0.0);
    float facing = 0.58 + 0.42 * (ndotlPos * ndotlPos);
    float gArg = (sGrad + 0.27 - 0.83 * sin(sweepRad * 2.2)) / 0.39;
    float grazing = exp(-(gArg * gArg));
    float flare = smoothstep(12.735, 13.118, uTime) * (1.0 - smoothstep(13.243, 13.532, uTime));
    float frost = (0.038 * grazing + isSilver * (0.015 + flare * (0.16 + 0.12 * grazing))) * facing * specGain;
    frost *= 1.0 - 0.80 * smoothstep(13.38, 13.57, uTime);

    float ramp = smoothstep(-0.78, 0.90, sweptGrad);
    float3 charcoal = lerp(float3(0.024, 0.026, 0.036), float3(0.064, 0.068, 0.086), ramp);
    float transmission = (0.58 + 0.22 * lower - 0.42 * isSilver)
                       * (1.0 - 0.72 * smoothstep(13.29, 13.58, uTime) * lower);
    float3 slab = reflected * transmission + charcoal * (0.55 + 0.25 * lower)
                + float3(0.98, 0.95, 0.98) * (frost * (1.0 - 0.78 * upper));
    sceneRgb = lerp(sceneRgb, slab, wPlate);

    // Timed grazing horizon-flash mirror panes
    float isM0 = step(3.5, category) * step(category, 4.5);
    float isM1 = step(4.5, category) * step(category, 5.5);
    float isM2 = step(5.5, category);
    float isAnyM = saturate(isM0 + isM1 + isM2);
    float d0 = (uTime - 12.73) / 0.14;
    float d1 = (uTime - 12.83) / 0.10;
    float d2 = (uTime - 13.16) / 0.15;
    float mirrorLight = (0.28 * exp(-0.5 * d0 * d0) * isM0
                       + 0.36 * exp(-0.5 * d1 * d1) * isM1
                       + 0.42 * exp(-0.5 * d2 * d2) * isM2) * (1.0 - 0.19 * sGrad);
    float3 mirrorCol = float3(1.0, 0.952, 0.977) * (0.06 + 0.02 * ramp + mirrorLight) + reflected * 0.24;
    sceneRgb = lerp(sceneRgb, mirrorCol, smoothstep(12.645, 12.710, uTime) * isAnyM * inside);

    // Subtle crater-facing crimson bounce on near-crater tilted panes
    float redGain = (0.14 + 0.04 * sin(max(uTime - 12.645, 0.0) * 4.5)) * (1.0 - 0.55 * isSilver);
    sceneRgb += float3(1.18, 0.036, 0.048) * (shade.b * wPlate * redGain);
    return float4(max(sceneRgb, 0.0), 1.0);
}

// Phase 2 Pass 2: Restored v70 obsidian cavity + cohesive arterial ruby underglow (before 3D shards),
// and crisp dark hairline outer seams with single-sided grazing glass highlights.
float4 PS_TrenchesAndBase(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 scene = tex2D(uPrimary, uv);
    float4 cavity = tex2D(uSecondary, saturate(art)) * inside;
    float4 emit = tex2D(uMask, saturate(art)) * inside;
    float4 trench = tex2D(uFourth, saturate(art)) * inside;

    float surgeRamp = smoothstep(12.562, 12.729, uTime);
    float holdDecay = 1.0 - 0.24 * smoothstep(12.729, 13.520, uTime);

    // Restored v70 obsidian cavity + fault bridge + arterial ruby underglow
    float cavOcc = saturate(cavity.r * (1.0 - 0.80 * uMelt));
    float faultOcc = saturate(emit.a * 0.65 * (1.0 - 0.55 * uMelt));
    scene.rgb = lerp(scene.rgb, float3(0.020, 0.002, 0.004), max(cavOcc, faultOcc));

    float rubyFloor = cavity.g * 2.0 * (0.42 + 0.22 * surgeRamp + 0.10 * uPulse) * holdDecay * (1.0 - 0.35 * uMelt);
    scene.rgb += float3(1.35, 0.042, 0.060) * rubyFloor;

    // Crisp hairline outer glass seams + radial propagation + tight single-sided crimson/silver highlights
    float rFront = trench.a * 3.2;
    float stub = saturate((uTime - 12.558) / (12.575 - 12.558));
    float crackAdv = saturate((uTime - 12.575) / (12.665 - 12.575));
    float front = uTime < 12.575 ? 1.06 + 0.16 * stub : 1.22 + 1.72 * (1.0 - pow(max(1.0 - crackAdv, 1e-5), 2.4));
    float opacity = uTime < 12.575 ? 0.68 + 0.20 * stub : 0.88 + 0.12 * smoothstep(12.575, 12.615, uTime);
    float radialFront = (1.0 - smoothstep(front - 0.14, front + 0.04, rFront)) * opacity * (1.0 - 0.18 * uMelt);

    scene.rgb = lerp(scene.rgb, float3(0.010, 0.005, 0.012), saturate(trench.r * radialFront));
    scene.rgb += float3(1.18, 0.036, 0.048) * (trench.g * 1.35 * radialFront * (uTime < 12.671 ? 1.02 : 0.88));

    float holdU = saturate((uTime - 12.720) / (13.575 - 12.720));
    float specGain = 0.88 + 0.38 * (holdU * holdU * (3.0 - 2.0 * holdU));
    scene.rgb += float3(0.94, 0.96, 1.00) * (trench.b * radialFront * specGain * 0.95);
    return float4(max(scene.rgb, 0.0), 1.0);
}

// Phase 2 Pass 3: Composite 33 v70 beveled obsidian shards + tight outside-only arterial crimson halo.
// Offscreen shard and bloom RTs are rendered in viewport space via CreateShardClipTransform, so sample at uv.
float4 PS_CompositeShards(float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(uPrimary, uv);
    float4 encoded = tex2D(uSecondary, uv);
    float4 bloom = tex2D(uMask, uv);

    float3 shard = encoded.rgb * uHdrEncodeScale;
    float shardAlpha = saturate(encoded.a);
    float holdDecay = 1.0 - 0.24 * smoothstep(12.729, 13.520, uTime);
    float surgeRamp = smoothstep(12.562, 12.729, uTime);
    float afterglow = smoothstep(12.650, 12.850, uTime) * (1.0 - smoothstep(13.44, 13.615, uTime));

    // Strictly protect dark obsidian faces from bloom fog; emit arterial crimson halo outside shard edges.
    float obsidianProtect = 1.0 - 0.94 * shardAlpha * (1.0 - smoothstep(0.08, 0.45, shard.r));
    float shardHalo = max(0.0, bloom.g - shardAlpha) * 0.55;
    float shimmer = 1.0 + 0.05 * sin(uTime * 38.0) * (0.35 + 0.65 * afterglow);
    float bloomScalar = (0.29 * bloom.r * uHdrEncodeScale * obsidianProtect
                       + shardHalo * (0.65 + 0.25 * surgeRamp) * holdDecay)
                      * shimmer * (1.0 - 0.45 * uMelt);

    float3 shardFinal = lerp(shard, float3(1.55, 0.28, 0.31) * shardAlpha, saturate(uMelt));
    scene.rgb = scene.rgb * (1.0 - shardAlpha) + shardFinal + float3(1.0, 0.036, 0.054) * bloomScalar;
    return float4(max(scene.rgb, 0.0), 1.0);
}

// Phase 2 Pass 4: Restored v70 Layer 4 — unified silhouette rim (AFTER 3D shards), bold hole-rooted glass cracks, and red-channel crater shoulder.
// Bindings: s0 = current scene, s1 = ScreenBreakCracks, s2 = ScreenBreakSnap1Emit, s3 = ScreenBreakCavity.
float4 PS_CracksAndCollapse(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 scene = tex2D(uPrimary, uv);
    float4 crack = tex2D(uSecondary, saturate(art)) * inside;
    float4 cavity = tex2D(uFourth, saturate(art)) * inside;

    if (uProgress >= uCraterStart)
    {
        float2 dH = (art - EPICENTER_ART) * float2(16.0 / 9.0, 1.0);
        float rH = length(dH);
        float rNorm = rH / 0.510;

        float dt = max(0.0, uTime - 12.558);
        float uExp = 1.0 - exp(-5.4 * dt);
        float tearReach = 0.55 + 1.45 * uExp;
        float tearMask = 1.0 - smoothstep(tearReach - 0.14, tearReach + 0.22, rNorm);

        float holdDecay = 1.0 - 0.24 * smoothstep(12.729, 13.520, uTime);
        float surgeRamp = smoothstep(12.562, 12.729, uTime);
        float afterglow = smoothstep(12.650, 12.850, uTime) * (1.0 - smoothstep(13.44, 13.615, uTime));
        float ridgeSurge = 1.0 + 0.40 * smoothstep(13.575, 13.697, uTime);

        // Darken bold v70 glass crack trenches FIRST (already clipped outside cavity silhouette).
        float occ = saturate(crack.r * tearMask * (1.0 - 0.55 * uMelt));
        scene.rgb = lerp(scene.rgb, float3(0.020, 0.002, 0.004), occ);

        // Restored v70 strictly crimson rim core + Sobel-lit white specular bevel + hole-rooted cracks.
        float hot = saturate(uHotMix);
        float hotWall = pow(max(hot, 1e-5), 1.4);
        float3 dynRimCore = float3(1.10 + 0.55 * hot, 0.032 + 0.095 * hotWall, 0.048 + 0.125 * hotWall);
        float3 dynRimSpec = EvalDynRimSpec(hot);

        float rimFgGain = (0.76 + 0.34 * hot + 0.16 * uPulse + 0.08 * afterglow) * holdDecay * (1.0 - 0.45 * uMelt);
        float rimSpecGain = (0.45 + 0.65 * hot + 0.14 * uPulse) * ridgeSurge * holdDecay * (1.0 - 0.60 * uMelt);
        float tearGain = (0.92 + 0.28 * surgeRamp + 0.18 * uPulse + 0.10 * afterglow) * holdDecay * (1.0 - 0.45 * uMelt);
        float tearCrestGain = (0.48 + 0.62 * hot + 0.14 * uPulse) * ridgeSurge * holdDecay * (1.0 - 0.65 * uMelt);
        float glintGain = (0.78 + 0.28 * surgeRamp) * holdDecay * (1.0 - 0.70 * uMelt);

        scene.rgb += dynRimCore * (cavity.b * 2.0 * rimFgGain);
        scene.rgb += dynRimSpec * (cavity.a * rimSpecGain);
        scene.rgb += float3(1.0, 0.036, 0.054) * (crack.g * 2.5 * tearMask * tearGain);
        scene.rgb += dynRimSpec * (crack.b * tearMask * tearCrestGain);
        scene.rgb += float3(0.92, 0.94, 0.98) * (crack.a * tearMask * glintGain);

        // Restored v70 red-channel crater shoulder so hot crimson stays saturated around the burst.
        float red = scene.r;
        float shoulder = 2.35 + 0.28 * uPulse + 0.85 * smoothstep(2.70, 4.2, red) + 1.40 * uMelt;
        float limit = min(1.0, shoulder / max(red, 1e-5));
        float craterZone = (1.0 - smoothstep(0.72, 1.15, rNorm)) * (1.0 - 0.85 * uMelt);
        scene.rgb *= 1.0 + (limit - 1.0) * craterZone;
    }
    return float4(max(scene.rgb, 0.0), 1.0);
}

// Pass 5A: Soft-knee HDR bloom extraction (concentrated on incandescent cores & hot crimson edges).
float4 PS_HdrBloomExtract(float2 uv : TEXCOORD0) : COLOR0
{
    float3 x = max(tex2D(uPrimary, uv).rgb, 0.0);
    float peak = max(x.r, max(x.g, x.b));
    float threshold = 1.05;
    float knee = 0.26;
    float rq = clamp(peak - threshold + knee, 0.0, 2.0 * knee);
    rq = (rq * rq) / (4.0 * knee);
    float contrib = max(rq, peak - threshold) / max(peak, 1e-5);
    float3 bright = x * contrib;
    float bPeak = max(bright.r, max(bright.g, bright.b));
    bright /= 1.0 + 0.14 * bPeak;
    return float4(bright, 1.0);
}

// Pass 5B: Separable 9-tap Gaussian horizontal blur (5 bilinear taps)
float4 PS_HdrBloomBlurH(float2 uv : TEXCOORD0) : COLOR0
{
    return float4(ChryGaussianBlur5RGB(uPrimary, uv, float2(uTexelSize.x, 0.0)), 1.0);
}

// Pass 5C: Separable 9-tap Gaussian vertical blur (5 bilinear taps)
float4 PS_HdrBloomBlurV(float2 uv : TEXCOORD0) : COLOR0
{
    return float4(ChryGaussianBlur5RGB(uPrimary, uv, float2(0.0, uTexelSize.y)), 1.0);
}

// Pass 6: Combine 2-octave HDR bloom + high-contrast filmic shoulder + peripheral vignette & desaturation + MP audience mask.
float4 PS_FilmicTonemap(float2 uv : TEXCOORD0) : COLOR0
{
    float3 hdr = max(tex2D(uPrimary, uv).rgb, 0.0);
    float3 oct1 = max(tex2D(uSecondary, uv).rgb, 0.0);
    float3 oct2 = max(tex2D(uMask, uv).rgb, 0.0);

    // Concentrate peak HDR bloom and vignette contrast around the v70 epicenter.
    float2 art = ScreenUV(uv);
    float2 centered = (art - EPICENTER_ART) * float2(16.0 / 9.0, 1.0);
    float rDist = length(centered);
    float bloomWeight = lerp(0.36, 0.16, smoothstep(0.35, 0.95, rDist));
    float3 x = hdr + (0.64 * oct1 + 0.36 * oct2) * bloomWeight;

    // Radiance-desaturating shoulder: keeps blood-crimson saturated while burning incandescent cores (>2.4) crisp white.
    float peak = max(x.r, max(x.g, x.b));
    float luma = dot(x, float3(0.2126, 0.7152, 0.0722));
    float radiance = 0.72 * peak + 0.28 * luma;
    float excess = max(radiance - 2.45, 0.0);
    float desat = 1.0 - exp(-0.44 * pow(max(excess, 1e-5), 1.25));
    float3 xDesat = lerp(x, peak.xxx, desat);

    float knee = 0.82;
    float span = 0.18;
    float3 d = max(xDesat - knee, 0.0);
    float3 shoulder = knee + span * (d / (d + span));
    float3 mapped = saturate(lerp(xDesat, shoulder, step(knee, xDesat)));

    // Peripheral vignette & desaturation outside the blast radius so the crimson/white epicenter pops sharply.
    float periph = smoothstep(0.38, 1.02, rDist);
    float mapLuma = dot(mapped, float3(0.2126, 0.7152, 0.0722));
    mapped = lerp(mapped, mapLuma.xxx, periph * 0.42);
    mapped *= 1.0 - periph * 0.44;

    mapped = lerp(mapped, min(mapped, float3(0.68, 0.68, 0.68)), saturate(uSoften) * 0.30);
    float3 audienceScene = uAudienceActive > 0.5
        ? lerp(tex2D(uFourth, uv).rgb, mapped, AudienceMask(uv))
        : mapped;
    return float4(audienceScene, 1.0);
}

float4 FinishOverlay(float4 color, float2 uv)
{
    color.rgb = lerp(color.rgb, min(color.rgb, 0.68 * color.a), saturate(uSoften) * 0.30);
    return color * AudienceMask(uv);
}

float4 PS_Aftermath(float2 uv : TEXCOORD0) : COLOR0
{
    // The snapshot shards carry the aftermath; leave their gaps fully transparent.
    return float4(0.0, 0.0, 0.0, 0.0);
}

float4 PS_ImpactAtlas(float2 uv : TEXCOORD0) : COLOR0
{
    float frame = min(floor(saturate((uProgress - uCrimsonStart) / max(1.0 - uCrimsonStart, 1e-4)) * 6.0), 5.0);
    float2 cell = float2(fmod(frame, 3.0), floor(frame / 3.0));
    float2 sampleUV = ScreenUV(uv);
    float2 atlasUV = (cell + clamp(sampleUV, 0.001, 0.999)) / float2(3.0, 2.0);
    return FinishOverlay(float4(tex2D(uPrimary, atlasUV).rgb, 1.0), uv);
}

float4 PS_Fallback(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 cavity = tex2D(uPrimary, saturate(art)) * InBounds(art);
    float4 crack = tex2D(uSecondary, saturate(art)) * InBounds(art);
    float alpha = saturate(max(cavity.r, crack.r));
    float3 rgb = lerp(crack.rgb, float3(0.01, 0.002, 0.004), cavity.r);
    return FinishOverlay(float4(rgb * alpha, alpha), uv);
}

technique Snap1PreBreak { pass P0 { PixelShader = compile ps_3_0 PS_Snap1PreBreak(); } }
technique RefractAndCavity { pass P0 { PixelShader = compile ps_3_0 PS_RefractAndCavity(); } }
technique TrenchesAndBase { pass P0 { PixelShader = compile ps_3_0 PS_TrenchesAndBase(); } }
technique CompositeShards { pass P0 { PixelShader = compile ps_3_0 PS_CompositeShards(); } }
technique CracksAndCollapse { pass P0 { PixelShader = compile ps_3_0 PS_CracksAndCollapse(); } }
technique HdrBloomExtract { pass P0 { PixelShader = compile ps_3_0 PS_HdrBloomExtract(); } }
technique HdrBloomBlurH { pass P0 { PixelShader = compile ps_3_0 PS_HdrBloomBlurH(); } }
technique HdrBloomBlurV { pass P0 { PixelShader = compile ps_3_0 PS_HdrBloomBlurV(); } }
technique FilmicTonemap { pass P0 { PixelShader = compile ps_3_0 PS_FilmicTonemap(); } }
technique ImpactAtlas { pass P0 { PixelShader = compile ps_3_0 PS_ImpactAtlas(); } }
technique Aftermath { pass P0 { PixelShader = compile ps_3_0 PS_Aftermath(); } }
technique Technique1 { pass P0 { PixelShader = compile ps_3_0 PS_Fallback(); } }
