// =============================================================================
// WeepModPanel.fx — Rainy Nihility Mod List Row & Icon Shader (ps_3_0 / FNA)
// =============================================================================
// Two techniques, snapped strictly to Terraria's native 2x2 UI pixel grid:
//   1. PanelVoid       : Background shader for the UIModItem row panel.
//                        Obsidian gradient, scrolling crimson/violet mist,
//                        low crimson horizon glow, slanted rain streaks,
//                        hover warming, and disabled desaturation/dimming.
//                        s0 = MagicPixel (drawn with null source rect so UV
//                        spans [0..1]x[0..1]; tex2D alpha is multiplied in so
//                        fxc retains dcl_2d s0).
//   2. IconSingularity : Hybrid icon layer pass inside the scissored cutout.
//                        uMode < 0.5 -> IconBackdrop accretion ring pulse +
//                                       faint violet void drift.
//                        uMode >= 0.5 -> IconWater horizontal ripple shimmer
//                                       + scarlet horizon reflection glow.
// =============================================================================

sampler2D uImage0 : register(s0);

float uTime;
float uHover;         // 0..1 smooth hover progress
float uEnabled;       // 0..1 enabled state (0 = dimmed/desaturated)
float uReducedFlash;  // 0..1 comfort toggle (dampens shimmer/pulse speed & amp)
float uMode;          // IconSingularity: 0 = backdrop, 1 = water
float2 uResolution;   // Pixel dimensions of the drawn quad
float3 uVoidColor;    // Deep obsidian base
float3 uCrimsonColor; // Acheron scarlet accent
float3 uVioletColor;  // Nihility violet accent
float3 uGoldColor;    // Lacquer gold subtle rim highlight

// Deterministic hash [0..1) without texture lookups (ps_3_0 friendly).
float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Smooth 2D value noise for slow drifting crimson/violet mist bands.
float ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Applies disabled desaturation and slight luminance dim while keeping hover readable.
float3 ApplyEnabledGrade(float3 col)
{
    float lum = dot(col, float3(0.299, 0.587, 0.114));
    float sat = lerp(0.28, 1.0, saturate(uEnabled));
    float dim = lerp(0.62, 1.0, saturate(uEnabled));
    return lerp(float3(lum, lum, lum), col, sat) * dim;
}

// -----------------------------------------------------------------------------
// Technique 1: PanelVoid
// Drawn over MagicPixel with null source rect and AlphaBlend.
// Always multiplies by tex2D(uImage0, coords).a so fxc keeps sampler s0 active.
// -----------------------------------------------------------------------------
float4 PS_PanelVoid(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float maskAlpha = tex2D(uImage0, coords).a;
    float2 res = max(uResolution, float2(2.0, 2.0));

    // Snap coordinates onto Terraria's native 2x2 UI pixel grid.
    float2 snapPx = floor(coords * res * 0.5) * 2.0;
    float2 uv = snapPx / res;

    // Dampen motion speed and pulse amplitude under ReducedFlash.
    float motionScale = lerp(1.0, 0.35, saturate(uReducedFlash));
    float t = uTime * motionScale;
    float hover = saturate(uHover);

    // Base deep obsidian vertical gradient (darker zenith, slightly burgundy horizon).
    float3 topCol = uVoidColor * 0.72;
    float3 botCol = lerp(uVoidColor, uCrimsonColor * 0.24, 0.55);
    float3 col = lerp(topCol, botCol, smoothstep(0.0, 1.0, uv.y));

    // Dual-layer scrolling Nihility mist (crimson + violet drifts).
    float mistA = ValueNoise(float2(uv.x * 5.2 - t * 0.08, uv.y * 2.4 + t * 0.03));
    float mistB = ValueNoise(float2(uv.x * 9.0 + t * 0.11, uv.y * 3.8 - t * 0.04));
    float mist = saturate((mistA * 0.6 + mistB * 0.4 - 0.32) * 1.6);
    float mistMix = 0.5 + 0.5 * sin(uv.x * 4.5 + t * 0.35);
    float3 mistTint = lerp(uVioletColor * 0.26, uCrimsonColor * 0.34, mistMix);
    col += mistTint * mist * (0.28 + 0.24 * hover) * smoothstep(0.0, 0.85, uv.y);

    // Low crimson horizon glow hugging the bottom edge.
    float horizonBand = exp(-(((uv.y - 0.84) / 0.22) * ((uv.y - 0.84) / 0.22)));
    float pulse = 0.90 + 0.10 * sin(t * 2.2) * lerp(1.0, 0.30, saturate(uReducedFlash));
    col += uCrimsonColor * horizonBand * (0.14 + 0.16 * hover) * pulse;

    // Subtle left-side singularity bloom warming behind the 80x80 icon slot.
    float2 iconCenterPx = float2(46.0, res.y * 0.5);
    float iconDist = length((snapPx - iconCenterPx) / float2(115.0, max(54.0, res.y * 0.85)));
    float iconGlow = exp(-(iconDist * iconDist) * 1.35);
    col += lerp(uVioletColor, uCrimsonColor, 0.68) * iconGlow * (0.12 + 0.18 * hover);

    // Deterministic 2px-snapped slanted rain streaks across the panel.
    float2 rainGrid = float2(snapPx.x + snapPx.y * 0.32, snapPx.y);
    float colId = floor(rainGrid.x / 10.0);
    float colHash = Hash21(float2(colId, 7.13));
    float laneLocal = fmod(abs(rainGrid.x), 10.0);
    float inLane = step(laneLocal, 1.9);
    float speed = 52.0 + colHash * 38.0;
    float streakPos = frac((rainGrid.y - t * speed - colHash * 90.0) / 56.0);
    float streakMask = step(0.76, streakPos) * step(0.32, colHash);
    float rain = inLane * streakMask * (0.16 + 0.08 * hover);
    col += lerp(uVioletColor * 0.45 + 0.22, uCrimsonColor * 0.55 + 0.30, colHash) * rain;

    // Faint warm lacquer-gold upper sheen on hover.
    float topRim = exp(-((uv.y / 0.10) * (uv.y / 0.10)));
    col += uGoldColor * topRim * (0.04 + 0.10 * hover);

    // Subtle horizontal bottom vignette to ground the row inside the mod list.
    float edgeVignette = smoothstep(0.0, 0.14, uv.y) * smoothstep(0.0, 0.06, 1.0 - uv.y);
    col *= lerp(0.84, 1.0, edgeVignette);

    col = ApplyEnabledGrade(col) * sampleColor.rgb;
    float alpha = saturate(sampleColor.a * maskAlpha);
    return float4(col * alpha, alpha);
}

// -----------------------------------------------------------------------------
// Technique 2: IconSingularity
// Applied inside the scissored 80x80 icon interior on IconBackdrop (uMode = 0)
// and IconWater (uMode = 1). Both UV lookups execute outside branches so
// ps_3_0 implicit derivatives remain valid on every GPU backend.
// -----------------------------------------------------------------------------
float4 PS_IconSingularity(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float2 res = max(uResolution, float2(2.0, 2.0));
    float2 snapPx = floor(coords * res * 0.5) * 2.0;
    float2 uv = (snapPx + 1.0) / res;

    float motionScale = lerp(1.0, 0.35, saturate(uReducedFlash));
    float t = uTime * motionScale;
    float hover = saturate(uHover);
    float pulseAmp = lerp(1.0, 0.28, saturate(uReducedFlash));

    // Mode 1 (Water): gentle 2px-snapped horizontal ripple distortion strictly below the y=25 horizon line (25.5/40 = 0.6375).
    float waterZone = smoothstep(0.675, 0.72, uv.y);
    float rippleWave = sin(uv.y * 54.0 - t * 3.8 + sin(uv.x * 16.0 + t * 1.4) * 1.2);
    float rawWaterX = clamp(uv.x + rippleWave * 0.016 * waterZone * (0.85 + 0.35 * hover), 0.0, 1.0);
    float2 waterUv = float2(
        (floor(rawWaterX * res.x * 0.5) * 2.0 + 1.0) / res.x,
        uv.y
    );

    float4 baseSample = tex2D(uImage0, uv);
    float4 waterSample = tex2D(uImage0, waterUv);

    if (uMode < 0.5)
    {
        // Backdrop: crimson accretion ring pulse aligned to painted black hole center (18.5, 13.5)/40 + faint violet void drift.
        float2 delta = uv - float2(0.4625, 0.3375);
        float dist = length(delta);
        float ring = exp(-(((dist - 0.16) / 0.068) * ((dist - 0.16) / 0.068)));
        float coreMask = smoothstep(0.095, 0.135, dist);
        float drift = ValueNoise(float2(uv.x * 4.5 + t * 0.22, uv.y * 4.5 - t * 0.16));
        float pulse = 0.88 + 0.12 * sin(t * 3.4) * pulseAmp;

        float3 rgb = baseSample.rgb;
        rgb += uCrimsonColor * ring * coreMask * (0.14 + 0.28 * hover) * pulse * baseSample.a;
        rgb += uVioletColor * drift * smoothstep(0.16, 0.48, dist) * (0.07 + 0.10 * hover) * baseSample.a;
        rgb = ApplyEnabledGrade(rgb);
        float a = baseSample.a * sampleColor.a;
        return float4(rgb * sampleColor.rgb, a);
    }
    else
    {
        // Water: ripple-offset sprite + shimmering scarlet horizon reflection (horizon at y=25 -> 0.6375).
        float horizonGlow = exp(-(((uv.y - 0.6375) / 0.055) * ((uv.y - 0.6375) / 0.055)));
        float reflStreak = exp(-(((uv.x - 0.465) / 0.20) * ((uv.x - 0.465) / 0.20)));
        float shimmer = (0.5 + 0.5 * rippleWave) * waterZone;

        float3 rgb = waterSample.rgb;
        rgb += uCrimsonColor * (horizonGlow * 0.12 + shimmer * reflStreak * 0.16)
            * (0.85 + 0.55 * hover) * pulseAmp * waterSample.a;
        rgb = ApplyEnabledGrade(rgb);
        float a = waterSample.a * sampleColor.a;
        return float4(rgb * sampleColor.rgb, a);
    }
}

technique PanelVoid
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_PanelVoid();
    }
}

technique IconSingularity
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_IconSingularity();
    }
}
