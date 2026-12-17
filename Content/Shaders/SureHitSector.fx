// SureHitSector.fx — Filters.Scene ScreenShaderData pass for out-of-domain Beat 3 Sure-Hit.
// Samples Terraria's screen buffer (uImage0 : s0), a 128x1 16-bit tile-occlusion LUT
// (uImage1 : s1), a pre-world sky/parallax snapshot (uImage2 : s2), and a CPU full-cell
// tile/wall occupancy grid (uImage3 : s3) to desaturate non-air, non-red pixels inside
// the live sweeping Beat 3 wedge while keeping crimson reds vivid and open sky untouched.

sampler2D uImage0 : register(s0);
sampler2D uImage1 : register(s1);
sampler2D uImage2 : register(s2);
sampler2D uImage3 : register(s3);

float2 uScreenSize;          // (Main.screenWidth, Main.screenHeight)
float2 uOriginPx;            // owner.Center projected into screen pixel coordinates
float2 uOriginWorldPx;       // owner.Center in world pixel coordinates
float2 uZoom;                // Main.GameViewMatrix.Zoom
float2 uAimDir;              // Normalized live Beat 3 wedge center direction in world space
float  uFlipY;               // -1.0 when gravity-flipped vertically, else 1.0
float  uHalfAngleRad;        // Live Beat 3 swept wedge half-angle in radians
float  uMaxRangePx;          // WeepBalance.SureHitRangePx (1360)
float  uOpacity;             // Overall blend alpha [0..1]
float  uBleachStrength;      // Desaturation strength on non-red pixels [0..1]
float  uFeatherWidth;        // Angular feather width in normalized |angleFrac| units
float  uInnerFadeFrac;       // Soft radial fade-in near player center
float  uOuterFadeStart;      // Normalized radial distance where outer desaturation softly fades
float  uHasBgSnapshot;       // 1.0 when uImage2 holds a valid pre-world background snapshot
float  uHasOccupancy;        // 1.0 when uImage3 holds a valid CPU tile/wall occupancy grid
float2 uOccupancyOriginTile; // Top-left world tile coordinate covered by uImage3
float2 uOccupancySizeTiles;  // Width/height in tiles of uImage3
float  uBgDiffMin;           // Lower RGB delta threshold for non-air foreground detection
float  uBgDiffMax;           // Upper RGB delta threshold for full non-air foreground mask
float  uFallbackGrade;       // 1.0 when NotQuiteNitrate is absent (shadow lift)

float4 PS_SureHitSector(float2 uv : TEXCOORD0) : COLOR0
{
    float4 orig = tex2D(uImage0, uv);
    float opacity = saturate(uOpacity);
    if (opacity <= 0.002)
        return orig;

    float2 screenDelta = uv * uScreenSize - uOriginPx;
    float2 worldDelta = screenDelta / max(uZoom, float2(0.001, 0.001));
    worldDelta.y *= uFlipY;

    float dist = length(worldDelta);
    float radialFrac = dist / max(uMaxRangePx, 1.0);
    if (radialFrac >= 1.0)
        return orig;

    float2 dir = worldDelta / max(dist, 0.0001);
    float cosA = dot(dir, uAimDir);
    float sinA = uAimDir.x * dir.y - uAimDir.y * dir.x;
    float signedAngleFrac = atan2(sinA, cosA) / max(uHalfAngleRad, 0.001);
    float absAngle = abs(signedAngleFrac);
    if (absAngle >= 1.0)
        return orig;

    // Hybrid non-empty-air mask:
    // 1) Pre-world sky/parallax diff (uImage2) catches slopes, platforms, liquids, NPCs, players, projectiles, dust.
    // 2) Full-cell tile/wall occupancy grid (uImage3) guarantees pitch-black cave tiles/walls over black BG stay masked.
    float bgMask = 0.0;
    if (uHasBgSnapshot > 0.5)
    {
        float4 bg = tex2D(uImage2, uv);
        float bgDiff = length(orig.rgb - bg.rgb);
        bgMask = smoothstep(uBgDiffMin, uBgDiffMax, bgDiff);
    }

    float occMask = 0.0;
    if (uHasOccupancy > 0.5)
    {
        float2 worldPos = uOriginWorldPx + worldDelta;
        float2 occUv = (worldPos / 16.0 - uOccupancyOriginTile) / max(uOccupancySizeTiles, float2(1.0, 1.0));
        if (occUv.x >= 0.0 && occUv.x < 1.0 && occUv.y >= 0.0 && occUv.y < 1.0)
            occMask = tex2D(uImage3, occUv).r;
    }

    float nonAirMask = max(bgMask, occMask);
    if (nonAirMask <= 0.002)
        return orig;

    // Sample 16-bit normalized raycasted tile distance from the 128x1 LUT (uImage1)
    float rayU = (saturate(signedAngleFrac * 0.5 + 0.5) * 127.0 + 0.5) / 128.0;
    float4 raySample = tex2D(uImage1, float2(rayU, 0.5));
    float maxAllowedFrac = raySample.r + raySample.g / 255.0;
    float wallMask = 1.0 - smoothstep(maxAllowedFrac - 0.008, maxAllowedFrac + 0.004, radialFrac);

    float angleMask = 1.0 - smoothstep(1.0 - uFeatherWidth, 1.0, absAngle);
    float innerMask = smoothstep(0.0, max(uInnerFadeFrac, 0.001), radialFrac);
    float outerFade = 1.0 - smoothstep(uOuterFadeStart, 1.0, radialFrac);
    float mask = angleMask * innerMask * outerFade * wallMask * nonAirMask * opacity;
    if (mask <= 0.002)
        return orig;

    float3 src = orig.rgb;

    // Clean Acheron monochrome base (mirrors NihilityDomain.fx)
    float luma = dot(src, float3(0.299, 0.587, 0.114));
    bool fallbackGrade = uFallbackGrade > 0.5;
    float contrastLuma = saturate((luma - 0.40) * 1.25 + 0.40);
    if (fallbackGrade)
    {
        float shadowWeight = (1.0 - luma) * (1.0 - luma);
        contrastLuma = saturate(luma + 0.24 * sqrt(saturate(luma)) * shadowWeight);
    }
    float3 mono = contrastLuma.xxx;

    // Selective red retention (mirrors NihilityDomain.fx): desaturate non-reds, keep crimson reds vivid
    float greenRatio = src.g / max(src.r, 0.001);
    float redDominance = src.r - max(src.g * 1.55, src.b * 1.35);
    float redMask = smoothstep(0.08, 0.28, redDominance);
    redMask *= saturate(1.0 - (greenRatio - 0.28) / 0.16);
    if (fallbackGrade)
    {
        redDominance = src.r - max(src.g * 1.20, src.b * 1.12);
        redMask = smoothstep(0.025, 0.17, redDominance) * (1.0 - smoothstep(0.30, 0.46, greenRatio));
    }

    float3 redBoostedSrc = src;
    if (fallbackGrade)
    {
        redBoostedSrc.r = lerp(src.r, saturate(1.28 * src.r + 0.07), redMask);
        redBoostedSrc.gb = src.gb * (1.0 - 0.08 * redMask);
    }
    else if (redMask > 0.05)
    {
        redBoostedSrc.r = saturate(src.r * 1.35 + 0.10);
        redBoostedSrc.gb = src.gb * 0.82;
    }

    float3 desaturated = lerp(src, mono, saturate(uBleachStrength));
    float3 graded = lerp(desaturated, redBoostedSrc, saturate(redMask * 1.2));
    return float4(lerp(src, graded, mask), orig.a);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_SureHitSector();
    }
}
