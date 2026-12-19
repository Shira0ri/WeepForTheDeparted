sampler2D uImage0 : register(s0);

float uTime;
float uGlow;
float uFlash;
float uAmbientGlow;

float HashCell(float2 cell)
{
    return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
}

struct KnotPixelInput
{
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};

float4 PS_CrimsonKnot(KnotPixelInput input) : COLOR0
{
    float4 texel = tex2D(uImage0, input.UV);
    float alpha = texel.a * input.Color.a;
    if (alpha <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // tML premultiplies decoded PNG RGB before upload; apply vertex alpha only once.
    float3 rgb = texel.rgb * input.Color.rgb * input.Color.a;
    float ambient = 1.0 + sin(uTime * 2.0) * uAmbientGlow;
    float pulse = saturate(uGlow);
    rgb *= ambient + pulse;

    // Hash discrete UV cells through a full fractional cycle; ticks decorrelate successive motes.
    float sparkleTick = floor(uTime * 0.8);
    float2 sparkleCell = floor(input.UV * float2(58.0, 71.0));
    float sparkle = step(0.998, HashCell(sparkleCell + float2(sparkleTick * 7.0, sparkleTick * 13.0)));
    rgb += sparkle * alpha * float3(0.12, 0.08, 0.10);

    // Sweep a narrow diagonal white-pink band across UV space as the transition timer decays.
    float flashPhase = 1.0 - saturate(uFlash);
    float bandCenter = flashPhase * 2.4 - 0.2;
    float bandDistance = abs(input.UV.x + input.UV.y - bandCenter);
    float flashBand = 1.0 - smoothstep(0.0, 0.085, bandDistance);
    float flash = saturate(uFlash) * flashBand;
    rgb = lerp(rgb, alpha * float3(1.0, 0.80, 0.90), flash);

    // Rare ambient flecks are dim; transition crackles are darker and briefly intensified.
    float crackleTick = floor(uTime * 3.0);
    float2 crackleCell = floor(input.UV * float2(43.0, 37.0));
    float ambientCrackle = step(
        0.999,
        HashCell(crackleCell + float2(crackleTick * 5.0, crackleTick * 11.0))
    ) * 0.16;
    float transitionCrackle = step(
        0.997,
        HashCell(crackleCell + float2(crackleTick * 13.0 + 19.0, crackleTick * 3.0 + 7.0))
    ) * saturate(uFlash) * 0.45;
    float crackle = max(ambientCrackle, transitionCrackle);
    rgb = lerp(rgb, alpha * float3(0.08, 0.025, 0.04), crackle);
    return float4(rgb, alpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_CrimsonKnot();
    }
}
