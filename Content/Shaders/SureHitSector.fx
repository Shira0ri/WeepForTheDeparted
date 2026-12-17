// SureHitSector.fx — Out-of-domain Beat 3 Sure-Hit red-preserving monochrome desaturation.
// Samples a pre-projectile copy of Main.screenTarget (bound on s0) inside a 2D raycasted
// tile-shadowed triangle fan and ONLY desaturates non-red pixels into Acheron's crisp
// monochrome while keeping crimson reds vivid (zero drawn cone, rim, or flash overlays).

sampler2D sceneSamp : register(s0);

matrix uTransform;

float uOpacity;          // Overall desaturation blend alpha [0..1]
float uBleachStrength;   // Desaturation strength on non-red pixels [0..1]
float uFeatherWidth;     // Angular edge feather width in normalized |angleFrac| units
float uInnerFadeFrac;    // Soft radial fade-in near player center (normalized 0..1)
float uOuterFadeStart;   // Normalized radial distance where outer desaturation softly fades out
float uFallbackGrade;    // 1.0 when NotQuiteNitrate is absent (lifts dark shadows to match NihilityDomain.fx)

struct VSInput
{
    float4 Position  : POSITION0;
    float2 TexCoords : TEXCOORD0; // x = normalized radial distance [0..1], y = signed angular fraction [-1..1]
    float4 Color     : COLOR0;
};

struct PSInput
{
    float4 Position  : POSITION0;
    float2 Polar     : TEXCOORD0; // (radialFrac, signedAngleFrac)
    float2 ScreenUv  : TEXCOORD1; // [0..1] UV into the copied scene RenderTarget2D
};

PSInput VS_Sector(VSInput input)
{
    PSInput output;
    float4 clipPos = mul(input.Position, uTransform);
    output.Position = clipPos;
    output.Polar = input.TexCoords;

    // Convert clip-space [-1..1] to texture UV [0..1] (Y inverted for DirectX/FNA render targets)
    float2 ndc = clipPos.xy / max(abs(clipPos.w), 0.0001);
    output.ScreenUv = float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5);
    return output;
}

float4 PS_Sector(PSInput input) : COLOR0
{
    float radialFrac = saturate(input.Polar.x);
    float absAngle = abs(input.Polar.y);

    float angleMask = 1.0 - smoothstep(1.0 - uFeatherWidth, 1.0, absAngle);
    float innerMask = smoothstep(0.0, max(uInnerFadeFrac, 0.001), radialFrac);
    float outerFade = 1.0 - smoothstep(uOuterFadeStart, 1.0, radialFrac);
    float sectorMask = angleMask * innerMask * outerFade * saturate(uOpacity);

    if (sectorMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 src = tex2D(sceneSamp, input.ScreenUv).rgb;

    // Clean Acheron monochrome base (mirrors NihilityDomain.fx shadow lift so dark biomes don't crush to black)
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

    // Pure desaturation of non-reds only; zero added rim or cone tint
    float3 desaturated = lerp(src, mono, saturate(uBleachStrength));
    float3 graded = lerp(desaturated, redBoostedSrc, saturate(redMask * 1.2));

    return float4(graded * sectorMask, sectorMask);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Sector();
        PixelShader  = compile ps_3_0 PS_Sector();
    }
}
