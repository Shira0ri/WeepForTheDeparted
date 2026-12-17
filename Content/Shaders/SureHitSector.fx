// SureHitSector.fx — Two-technique out-of-domain Beat 3 Sure-Hit red-preserving monochrome pass.
// Technique "Mask": rasterizes the 2D raycasted tile-shadowed triangle fan into a soft feathered mask RT (no texture reads).
// Technique "Composite": ps_3_0-only SpriteBatch pass sampling _sceneCopy (s0) and _maskTarget (s1) to desaturate non-reds.

sampler2D uImage0 : register(s0);
sampler2D uMask   : register(s1);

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
};

PSInput VS_Mask(VSInput input)
{
    PSInput output;
    output.Position = mul(input.Position, uTransform);
    output.Polar = input.TexCoords;
    return output;
}

float4 PS_Mask(PSInput input) : COLOR0
{
    float radialFrac = saturate(input.Polar.x);
    float absAngle = abs(input.Polar.y);

    float angleMask = 1.0 - smoothstep(1.0 - uFeatherWidth, 1.0, absAngle);
    float innerMask = smoothstep(0.0, max(uInnerFadeFrac, 0.001), radialFrac);
    float outerFade = 1.0 - smoothstep(uOuterFadeStart, 1.0, radialFrac);
    float mask = angleMask * innerMask * outerFade * saturate(uOpacity);
    return float4(mask, mask, mask, mask);
}

float4 PS_Composite(float2 uv : TEXCOORD0) : COLOR0
{
    float sectorMask = tex2D(uMask, uv).r;
    if (sectorMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 src = tex2D(uImage0, uv).rgb;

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

    float3 desaturated = lerp(src, mono, saturate(uBleachStrength));
    float3 graded = lerp(desaturated, redBoostedSrc, saturate(redMask * 1.2));
    return float4(graded * sectorMask, sectorMask);
}

technique Mask
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Mask();
        PixelShader  = compile ps_3_0 PS_Mask();
    }
}

technique Composite
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_Composite();
    }
}
