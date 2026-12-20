sampler2D uImage0 : register(s0);
sampler2D uNoise : register(s1);
float uPlasma;
float uDissolve;

float4 PetalPS(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float4 texel = tex2D(uImage0, uv) * color;
    // Each atlas row occupies one third of the height; x always runs root to tip.
    float2 localUV = float2(uv.x, frac(uv.y * 3.0));
    float noise = tex2D(uNoise, localUV * float2(2.0, 1.0)).r - 0.5;
    // Overrun both endpoints so a zero threshold preserves the root and one removes the tip.
    float threshold = lerp(-0.18, 1.18, uDissolve);
    float distance = localUV.x + noise * 0.16 - threshold;
    float coverage = smoothstep(0.0, 0.015, distance);
    float burn = (1.0 - smoothstep(0.0, 0.09, distance)) * step(0.001, uDissolve);
    float3 plasma = float3(1.0, 0.64, 0.54) * texel.a;
    float3 rgb = lerp(texel.rgb, plasma, uPlasma);
    rgb = lerp(rgb, float3(1.0, 0.14, 0.14) * texel.a, burn);
    return float4(rgb * coverage, texel.a * coverage);
}
technique RainbladePetal { pass P0 { PixelShader = compile ps_3_0 PetalPS(); } }
