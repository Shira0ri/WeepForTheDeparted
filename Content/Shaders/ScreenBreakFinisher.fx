sampler2D uPrimary : register(s0);
sampler2D uSecondary : register(s1);
sampler2D uMask : register(s2);
sampler2D uFourth : register(s3);

float2 uFocal;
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
float uPhase6;
float uTension;
float uHdrEncodeScale;

// Map screen UV into canonical 960x540 (16:9) art UV centered at uSplitLine.xy (0.5, 0.5).
float2 ScreenUV(float2 uv)
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 delta = uv - uSplitLine.xy;
    delta.x *= aspect;
    float2 dir = uSplitLine.zw;
    float2 local = float2(dot(delta, dir), dot(delta, float2(-dir.y, dir.x)));
    float coverScale = min(1.0, (16.0 / 9.0) / max(aspect, 0.001));
    return float2(local.x / aspect, local.y) * coverScale + 0.5;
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
    float h = pow(max(hot, 0.0), 1.35);
    return float3(1.60 + 2.80 * hot, 0.055 + 3.25 * h, 0.075 + 3.55 * h);
}

// Edge-localized RGB chromatic aberration tightly along fracture masks and seams.
float3 SampleChromatic(sampler2D tex, float2 uv, float2 dir, float amount)
{
    if (amount <= 0.00005)
        return tex2D(tex, saturate(uv)).rgb;
    float r = tex2D(tex, saturate(uv + dir * amount)).r;
    float g = tex2D(tex, saturate(uv)).g;
    float b = tex2D(tex, saturate(uv - dir * amount)).b;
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

    float2 p = (art - 0.5) * float2(16.0 / 9.0, 1.0);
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

    float4 emit = tex2D(uSecondary, art) * inside;
    float4 masks = tex2D(uMask, art) * inside;
    float4 cavity = tex2D(uFourth, art) * inside;

    // Crack propagation wave (arrival decoded from [0, 1] -> [-0.25, 1.50]).
    float arrival = -0.25 + 1.75 * masks.b;
    float crackAdv = smoothstep(0.12, 0.88, u);
    float reveal = (1.0 - smoothstep(crackAdv - 0.12, crackAdv + 0.14, arrival)) * inside;

    // Directional planar shear along the -11.5 deg cut + per-cell Voronoi refraction displacement.
    float shearAmt = smoothstep(0.08, 0.44, u) * (20.0 / 960.0);
    float sideSign = smoothstep(-0.003, 0.003, sBent) * 2.0 - 1.0;
    float2 shearOff = cutDir * (sideSign * shearAmt * float2(1.0, 16.0 / 9.0));

    float paneAmt = smoothstep(0.24, 0.78, u) * inside;
    float2 voronoiOff = (emit.rg - 0.5) * float2(56.0 / 960.0, 56.0 / 540.0) * paneAmt;
    float2 refractedUV = uv + (shearOff + voronoiOff) * inside;

    // Edge-localized chromatic aberration tightly along fracture masks and the main slash seam.
    float seamMask = exp(-absPerp / 0.016) * smoothstep(0.04, 0.25, u);
    float edgeMask = saturate(max(masks.r * reveal, seamMask));
    float caAmount = edgeMask * (4.5 / max(uScreenSize.x, 1.0));
    float3 sceneRgb = SampleChromatic(uPrimary, refractedUV, cutNrm, caAmount);

    // Flat-shaded Voronoi facet glints: select glass panes catch sharp white/crimson specular flashes while others darken.
    float facet = masks.g * paneAmt;
    float facetDark = (1.0 - smoothstep(0.05, 0.22, masks.g)) * 0.16 * paneAmt * smoothstep(0.95, 0.15, rCenter);
    sceneRgb *= (1.0 - facetDark);
    float3 facetTint = lerp(float3(1.05, 0.20, 0.28), float3(1.45, 1.32, 1.38), smoothstep(0.45, 0.92, masks.g));
    sceneRgb += facetTint * (facet * 0.26 * (0.45 + 0.55 * sin(u * 9.0 + rCenter * 6.0) * 0.5 + 0.25));

    // Carve razor-sharp 3-tier angular crystalline crack trenches + central epicenter void pinch.
    float clawSeed = smoothstep(0.18, 0.48, u);
    float crackOcc = saturate(max(masks.a * clawSeed * 0.85, masks.r * reveal));
    float epicenterVoid = cavity.r * smoothstep(0.68, 0.96, u) * smoothstep(0.32, 0.08, rCenter);
    float totalOcc = saturate(max(crackOcc, epicenterVoid));
    sceneRgb = lerp(sceneRgb, float3(0.008, 0.001, 0.003), totalOcc);

    // Tight blazing anamorphic slash flare along the -11.5 deg diagonal axis.
    float flashEnv = (1.0 - smoothstep(0.04, 0.34, u)) * 1.15 + smoothstep(0.04, 0.20, u) * (1.0 - smoothstep(0.62, 0.88, u)) * 0.42;
    float streakX = exp(-abs(sAlong) * 1.45);
    float flareWing = exp(-absPerp / 0.032) * streakX * flashEnv;
    float flareCore = exp(-absPerp / 0.0045) * streakX * flashEnv;
    sceneRgb += HotCrimsonRamp(flareWing * 1.25) + float3(3.40, 2.90, 3.05) * (flareCore * 1.35);

    // 3-tier angular crystalline crack radiance (epicenter-concentrated via luminance-mapped hot crimson ramp).
    float radialAtten = 1.0 - 0.65 * smoothstep(0.30, 1.05, rCenter);
    float rimEnergy = emit.b * 3.0 * reveal * radialAtten;
    sceneRgb += HotCrimsonRamp(rimEnergy * 0.85);

    // Incandescent epicenter intersection flash building into Phase 2 shatter.
    float epiHot = exp(-rCenter * rCenter * 28.0) * (0.35 + 0.85 * smoothstep(0.45, 0.96, u));
    sceneRgb += HotCrimsonRamp(epiHot * 1.35);

    return float4(max(sceneRgb, 0.0), 1.0);
}

// Phase 2 Pass 1: Inner tempered-glass pane refraction + outer Voronoi/radial panes with strong UV stagger & chromatic edge split.
float4 PS_RefractAndCavity(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 inner = tex2D(uSecondary, art) * inside;
    float4 warp = tex2D(uMask, art) * inside;
    float4 shade = tex2D(uFourth, art) * inside;

    // Layer 0: Inner fractured mirror panes (strong UV displacement so world cleanly stair-steps across every crack)
    float paneEnv = inside * smoothstep(12.562, 12.645, uTime) * (1.0 - 0.85 * uMelt);
    float2 innerOff = (inner.rg - 0.5) * float2(56.0 / 960.0, 56.0 / 540.0) * paneEnv;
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
    float popMask = (1.0 - pow(1.0 - localU, 2.3)) * step(12.645, uTime);
    float wPlate = saturate(popMask * shade.a) * inside;

    float2 outerOff = (warp.rg - 0.5) * float2(108.0 / 960.0, 108.0 / 540.0) * popMask;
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
    float facing = 0.58 + 0.42 * pow(max(ndotl, 0.0), 2.0);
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

// Phase 2 Pass 2: Pitch-black abyssal void cavity, focused epicenter glow, discontinuous rift rim (BEFORE foreground shards!),
// and crisp dark hairline outer seams with single-sided grazing glass highlights.
float4 PS_TrenchesAndBase(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 scene = tex2D(uPrimary, uv);
    float4 cavity = tex2D(uSecondary, art) * inside;
    float4 emit = tex2D(uMask, art) * inside;
    float4 trench = tex2D(uFourth, art) * inside;

    float holdDecay = 1.0 - 0.22 * smoothstep(12.729, 13.520, uTime);
    float surgeRamp = smoothstep(12.562, 12.729, uTime);
    float afterglow = smoothstep(12.650, 12.850, uTime) * (1.0 - smoothstep(13.44, 13.615, uTime));
    float ridgeSurge = 1.0 + 0.38 * smoothstep(13.575, 13.697, uTime);

    // Pitch-black abyssal void cavity + razor Phase 1->2 fault bridge
    float cavOcc = saturate(cavity.r * (1.0 - 0.72 * uMelt));
    float faultOcc = saturate(emit.a * 0.70 * (1.0 - 0.55 * uMelt));
    scene.rgb = lerp(scene.rgb, float3(0.006, 0.001, 0.002), max(cavOcc, faultOcc));

    // Focused epicenter crimson glow inside the abyssal void (zero muddy red-on-red outer wash)
    float ruby = cavity.g * 2.0 * (0.48 + 0.24 * surgeRamp + 0.14 * uPulse) * holdDecay * (1.0 - 0.35 * uMelt);
    scene.rgb += HotCrimsonRamp(ruby * 0.72);

    // Discontinuous, noise-modulated, variable-width rift rim drawn BEFORE 3D shards so foreground shards occlude it!
    float hot = saturate(uHotMix);
    float3 dynRimSpec = EvalDynRimSpec(hot);
    float rimGain = (0.72 + 0.36 * hot + 0.18 * uPulse + 0.08 * afterglow) * holdDecay * (1.0 - 0.45 * uMelt);
    float rimSpecGain = (0.58 + 0.72 * hot + 0.18 * uPulse) * ridgeSurge * holdDecay * (1.0 - 0.55 * uMelt);
    scene.rgb += HotCrimsonRamp(cavity.b * 1.85 * rimGain) + dynRimSpec * (cavity.a * rimSpecGain);

    // Crisp hairline outer glass seams + radial propagation + tight single-sided crimson/silver highlights
    float rFront = trench.a * 3.2;
    float stub = saturate((uTime - 12.558) / (12.575 - 12.558));
    float crackAdv = saturate((uTime - 12.575) / (12.665 - 12.575));
    float front = uTime < 12.575 ? 1.06 + 0.16 * stub : 1.22 + 1.72 * (1.0 - pow(1.0 - crackAdv, 2.4));
    float opacity = uTime < 12.575 ? 0.68 + 0.20 * stub : 0.88 + 0.12 * smoothstep(12.575, 12.615, uTime);
    float radialFront = (1.0 - smoothstep(front - 0.14, front + 0.04, rFront)) * opacity * (1.0 - 0.18 * uMelt);

    scene.rgb = lerp(scene.rgb, float3(0.010, 0.005, 0.012), saturate(trench.r * radialFront));
    scene.rgb += float3(1.18, 0.036, 0.048) * (trench.g * 1.35 * radialFront * (uTime < 12.671 ? 1.02 : 0.88));

    float holdU = saturate((uTime - 12.720) / (13.575 - 12.720));
    float specGain = 0.88 + 0.38 * (holdU * holdU * (3.0 - 2.0 * holdU));
    scene.rgb += float3(0.94, 0.96, 1.00) * (trench.b * radialFront * specGain * 0.95);
    return float4(max(scene.rgb, 0.0), 1.0);
}

// Phase 2 Pass 3: Composite 60 wafer-thin CS3D v2 razor shards OVER the discontinuous rift rim + tight outside-only crimson halo.
float4 PS_CompositeShards(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 scene = tex2D(uPrimary, uv);
    float4 encoded = tex2D(uSecondary, art) * inside;
    float4 bloom = tex2D(uMask, art) * inside;

    float3 shard = encoded.rgb * uHdrEncodeScale;
    float shardAlpha = saturate(encoded.a);
    float holdDecay = 1.0 - 0.22 * smoothstep(12.729, 13.520, uTime);
    float surgeRamp = smoothstep(12.562, 12.729, uTime);
    float afterglow = smoothstep(12.650, 12.850, uTime) * (1.0 - smoothstep(13.44, 13.615, uTime));

    // Strictly protect dark obsidian faces from bloom fog; emit crisp crimson halo strictly outside shard silhouettes.
    float obsidianProtect = 1.0 - 0.96 * shardAlpha * smoothstep(0.55, 0.08, shard.r);
    float shardHalo = max(0.0, bloom.g - shardAlpha) * 0.42;
    float shimmer = 1.0 + 0.04 * sin(uTime * 38.0) * (0.35 + 0.65 * afterglow);
    float bloomScalar = (0.24 * bloom.r * uHdrEncodeScale * obsidianProtect
                       + shardHalo * (0.58 + 0.22 * surgeRamp) * holdDecay)
                      * shimmer * (1.0 - 0.45 * uMelt);

    // Preserve crisp dark obsidian + world-mapped hero slabs (only melt crimson at the very end into ImpactAtlas).
    float endMelt = smoothstep(0.55, 1.0, uMelt);
    float3 shardFinal = lerp(shard, float3(1.65, 0.08, 0.12) * shardAlpha, endMelt * 0.72);
    scene.rgb = scene.rgb * (1.0 - shardAlpha) + shardFinal + float3(1.10, 0.032, 0.048) * bloomScalar;
    return float4(max(scene.rgb, 0.0), 1.0);
}

// Phase 2 Pass 4: Crisp hairline tempered-glass cracks + red-channel shoulder + Phase 6 collapse torus/blowout.
float4 PS_CracksAndCollapse(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = InBounds(art);
    float4 scene = tex2D(uPrimary, uv);

    if (uProgress >= uCraterStart)
    {
        float4 crack = tex2D(uSecondary, art) * inside;
        float2 dH = (art - 0.5) * float2(16.0 / 9.0, 1.0);
        float rH = length(dH);
        float rNorm = rH / 0.510;

        float dt = max(0.0, uTime - 12.558);
        float uExp = 1.0 - exp(-5.4 * dt);
        float tearReach = 0.55 + 1.45 * uExp;
        float tearMask = smoothstep(tearReach + 0.22, tearReach - 0.14, rNorm);

        float holdDecay = 1.0 - 0.22 * smoothstep(12.729, 13.520, uTime);
        float surgeRamp = smoothstep(12.562, 12.729, uTime);
        float afterglow = smoothstep(12.650, 12.850, uTime) * (1.0 - smoothstep(13.44, 13.615, uTime));
        float ridgeSurge = 1.0 + 0.40 * smoothstep(13.575, 13.697, uTime);

        // Darken hairline crack trenches FIRST, then add radially attenuated crimson & silver grazing highlights.
        float occ = saturate(crack.r * tearMask * (1.0 - 0.55 * uMelt));
        scene.rgb = lerp(scene.rgb, float3(0.010, 0.002, 0.004), occ);

        float hot = saturate(uHotMix);
        float3 dynRimSpec = EvalDynRimSpec(hot);
        float tearGain = (0.85 + 0.26 * surgeRamp + 0.16 * uPulse + 0.08 * afterglow) * holdDecay * (1.0 - 0.45 * uMelt);
        float tearCrestGain = (0.48 + 0.62 * hot + 0.14 * uPulse) * ridgeSurge * holdDecay * (1.0 - 0.65 * uMelt);
        float glintGain = (0.85 + 0.28 * surgeRamp) * holdDecay * (1.0 - 0.65 * uMelt);

        scene.rgb += float3(1.08, 0.032, 0.048) * (crack.g * 2.15 * tearMask * tearGain);
        scene.rgb += dynRimSpec * (crack.b * tearMask * tearCrestGain);
        scene.rgb += float3(0.94, 0.96, 1.00) * (crack.a * tearMask * glintGain);

        // Phase 6 Collapse: contracting hollow torus + cavity radiance + blowout into ImpactAtlas
        float cOnset = smoothstep(13.575, 13.593, uTime);
        if (cOnset > 0.001)
        {
            float cProg = saturate((uTime - 13.575) / (13.700 - 13.575));
            float radiusH = lerp(0.629, 0.220, cProg);
            float coreW = lerp(2.0, 30.0, cProg * cProg) / 540.0;
            float haloW = lerp(14.0, 52.0, cProg) / 540.0;
            float innerGlow = smoothstep(13.615, 13.697, uTime) * 0.85;
            float blowout = smoothstep(13.682, 13.700, uTime);

            float ringDist = abs(rH - radiusH);
            float ringCore = exp(-pow(ringDist / max(coreW, 0.002), 2.0)) * cOnset;
            float ringHalo = exp(-pow(ringDist / max(haloW, 0.01), 2.0)) * cOnset;
            float cavFill = exp(-pow(rH / max(radiusH * 0.95, 0.05), 2.0)) * innerGlow;
            float singCore = exp(-pow(rH / 0.185, 2.0)) * blowout;

            scene.rgb += float3(1.22, 0.038, 0.052) * (ringHalo * 1.45 + cavFill * 2.10);
            scene.rgb += float3(3.40, 2.65, 2.80) * (ringCore * 1.35 + singCore * 2.40);
        }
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

// Pass 5B: Separable 9-tap Gaussian horizontal blur
float4 PS_HdrBloomBlurH(float2 uv : TEXCOORD0) : COLOR0
{
    float3 sum = tex2D(uPrimary, uv).rgb * 0.227027;
    sum += (tex2D(uPrimary, uv + float2(uTexelSize.x * 1.384615, 0.0)).rgb
          + tex2D(uPrimary, uv - float2(uTexelSize.x * 1.384615, 0.0)).rgb) * 0.316216;
    sum += (tex2D(uPrimary, uv + float2(uTexelSize.x * 3.230769, 0.0)).rgb
          + tex2D(uPrimary, uv - float2(uTexelSize.x * 3.230769, 0.0)).rgb) * 0.070270;
    return float4(sum, 1.0);
}

// Pass 5C: Separable 9-tap Gaussian vertical blur
float4 PS_HdrBloomBlurV(float2 uv : TEXCOORD0) : COLOR0
{
    float3 sum = tex2D(uPrimary, uv).rgb * 0.227027;
    sum += (tex2D(uPrimary, uv + float2(0.0, uTexelSize.y * 1.384615)).rgb
          + tex2D(uPrimary, uv - float2(0.0, uTexelSize.y * 1.384615)).rgb) * 0.316216;
    sum += (tex2D(uPrimary, uv + float2(0.0, uTexelSize.y * 3.230769)).rgb
          + tex2D(uPrimary, uv - float2(0.0, uTexelSize.y * 3.230769)).rgb) * 0.070270;
    return float4(sum, 1.0);
}

// Pass 6: Combine 2-octave HDR bloom + high-contrast filmic shoulder + peripheral vignette & desaturation + MP audience mask.
float4 PS_FilmicTonemap(float2 uv : TEXCOORD0) : COLOR0
{
    float3 hdr = max(tex2D(uPrimary, uv).rgb, 0.0);
    float3 oct1 = max(tex2D(uSecondary, uv).rgb, 0.0);
    float3 oct2 = max(tex2D(uMask, uv).rgb, 0.0);

    // Concentrate peak HDR bloom toward the central epicenter.
    float2 centered = (uv - 0.5) * float2(uScreenSize.x / max(uScreenSize.y, 1.0), 1.0);
    float rDist = length(centered);
    float bloomWeight = lerp(0.36, 0.16, smoothstep(0.35, 0.95, rDist));
    float3 x = hdr + (0.64 * oct1 + 0.36 * oct2) * bloomWeight;

    // Radiance-desaturating shoulder: keeps blood-crimson saturated while burning incandescent cores (>2.4) crisp white.
    float peak = max(x.r, max(x.g, x.b));
    float luma = dot(x, float3(0.2126, 0.7152, 0.0722));
    float radiance = 0.72 * peak + 0.28 * luma;
    float excess = max(radiance - 2.45, 0.0);
    float desat = 1.0 - exp(-0.44 * pow(excess, 1.25));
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
    float3 vortex = tex2D(uPrimary, uv).rgb;
    float smoke = tex2D(uSecondary, uv + float2(uTime * 0.003, 0.0)).r;
    float alpha = (1.0 - smoothstep(0.68, 1.0, uProgress)) * 0.84;
    return FinishOverlay(float4(lerp(vortex, float3(0.75, 0.74, 0.74), smoothstep(0.16, 0.68, uProgress) * smoke) * alpha, alpha), uv);
}

float4 PS_ImpactAtlas(float2 uv : TEXCOORD0) : COLOR0
{
    float frame = min(floor(saturate((uProgress - uCrimsonStart) / (1.0 - uCrimsonStart)) * 6.0), 5.0);
    float2 cell = float2(fmod(frame, 3.0), floor(frame / 3.0));
    float2 atlasUV = (cell + clamp(uv, 0.001, 0.999)) / float2(3.0, 2.0);
    return FinishOverlay(float4(tex2D(uPrimary, atlasUV).rgb, 1.0), uv);
}

float4 PS_Fallback(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 cavity = tex2D(uPrimary, art) * InBounds(art);
    float4 crack = tex2D(uSecondary, art) * InBounds(art);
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
