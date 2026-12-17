// SureHitSector.fx — Out-of-domain Beat 3 Sure-Hit monochrome-violet bleach sector.
// Samples a pre-projectile copy of the world render target inside a 2D raycasted
// tile-shadowed triangle fan and drains color into Acheron's ash-violet monochrome,
// flashing crisp crimson along the unblocked 1360 px horizon when Beat 3 fires.

matrix uTransform;

float uOpacity;          // Overall sector mask alpha [0..1] (gather ramp, dissolve, domain fade, config intensity)
float uBleachStrength;   // Desaturation strength [0..1]
float uHorizonFlash;     // Crimson flash intensity on Beat 3 fire [0..1]
float uFeatherWidth;     // Angular edge feather width in normalized |angleFrac| units (e.g. 0.14)
float uInnerFadeFrac;    // Soft radial fade-in near player center (normalized 0..1)
float uHorizonRimStart;  // Normalized radial distance where the unblocked 1360 px crimson rim begins (e.g. 0.945)
float3 uVioletTint;      // Cool ash-violet multiplier applied to monochrome luminance
float3 uFlashColor;      // Crimson flash color along the unblocked horizon

texture uSceneTex;
sampler2D sceneSamp = sampler_state
{
    Texture = <uSceneTex>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VSInput
{
    float4 Position  : POSITION0;
    float2 TexCoords : TEXCOORD0; // x = normalized radial distance [0..1], y = signed angular fraction [-1..1]
    float4 Color     : COLOR0;    // r = 1.0 if outer vertex reached unblocked max range, 0.0 if clipped by solid tile
};

struct PSInput
{
    float4 Position  : POSITION0;
    float4 Color     : COLOR0;
    float2 Polar     : TEXCOORD0; // (radialFrac, signedAngleFrac)
    float2 ScreenUv  : TEXCOORD1; // [0..1] UV into the copied scene RenderTarget2D
};

PSInput VS_Sector(VSInput input)
{
    PSInput output;
    float4 clipPos = mul(input.Position, uTransform);
    output.Position = clipPos;
    output.Color = input.Color;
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
    float unblocked = saturate(input.Color.r);

    // Pure Bleach soft feathering:
    // - Soft angular feather along the +/-30 deg side boundaries
    // - Soft radial fade-in near player center so the character isn't hard-clipped
    // - Gentle outer fade at max range (keeps unblocked rim smooth unless flashing crimson)
    float angleMask = 1.0 - smoothstep(1.0 - uFeatherWidth, 1.0, absAngle);
    float innerMask = smoothstep(0.0, max(uInnerFadeFrac, 0.001), radialFrac);
    float outerFade = 1.0 - smoothstep(0.955, 1.0, radialFrac) * (1.0 - uHorizonFlash * unblocked);
    float sectorMask = angleMask * innerMask * outerFade * saturate(uOpacity);

    if (sectorMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 src = tex2D(sceneSamp, input.ScreenUv).rgb;

    // High-contrast Acheron ash-monochrome with subtle violet-indigo tint
    float luma = dot(src, float3(0.299, 0.587, 0.114));
    float contrastLuma = saturate((luma - 0.40) * 1.25 + 0.40);
    float3 mono = contrastLuma * uVioletTint + float3(0.025, 0.010, 0.045) * (0.35 + 0.65 * radialFrac);

    // Subtle crimson interior pulse when Beat 3 fires
    float flash = saturate(uHorizonFlash);
    float3 bleached = lerp(src, mono, saturate(uBleachStrength));
    bleached = lerp(bleached, bleached * float3(1.12, 0.78, 0.86) + uFlashColor * 0.12, flash * 0.45);

    // Crisp crimson horizon rim ONLY along unblocked 1360 px outer arc on Beat 3 fire
    float horizonBand = smoothstep(uHorizonRimStart, 0.992, radialFrac) * unblocked * angleMask;
    float rimGlow = horizonBand * flash;
    float3 finalRgb = bleached + uFlashColor * (rimGlow * 1.35);

    float finalAlpha = saturate(max(sectorMask, rimGlow * saturate(uOpacity)));
    return float4(finalRgb * finalAlpha, finalAlpha);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Sector();
        PixelShader  = compile ps_3_0 PS_Sector();
    }
}
