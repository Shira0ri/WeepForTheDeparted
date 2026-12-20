sampler2D uImage0 : register(s0);
sampler2D uNoise : register(s1);
float uPlasma;
float uDissolve;
float uTime;
float uGlowPass;

float4 PetalPS(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    // Each atlas row occupies one third of the height; x always runs root to tip.
    float2 localUV = float2(uv.x, frac(uv.y * 3.0));

    // Dual-layer outward-flowing energy noise makes the petal read as a living ethereal effect.
    float flowA = tex2D(uNoise, localUV * float2(1.8, 1.1) - float2(uTime * 0.75, 0.0)).r;
    float flowB = tex2D(uNoise, localUV * float2(3.2, 2.0) - float2(uTime * 1.35, uTime * 0.25)).r;
    float flow = flowA * 0.65 + flowB * 0.35;
    float noise = flow - 0.5;

    // Subtle wispy UV flutter on the additive glow pass (clamped inside the current atlas row).
    float rowStart = floor(uv.y * 3.0) / 3.0;
    float2 shimmerOffset = float2(noise * 0.008, (flowB - 0.5) * 0.0045) * (0.35 + 0.65 * uGlowPass);
    float2 sampleUV = float2(
        saturate(uv.x + shimmerOffset.x),
        clamp(uv.y + shimmerOffset.y, rowStart + 0.002, rowStart + 0.331)
    );
    float4 texel = tex2D(uImage0, sampleUV) * color;

    // Overrun both endpoints so a zero threshold preserves the root and one removes the tip.
    float threshold = lerp(-0.18, 1.18, uDissolve);
    float distance = localUV.x + noise * 0.16 - threshold;
    float coverage = smoothstep(0.0, 0.018, distance);
    float burn = (1.0 - smoothstep(0.0, 0.095, distance)) * step(0.001, uDissolve);

    // Ethereal mist modulation: gentle translucent breathing + flowing crimson sheen + wispy edge softness.
    float pulse = 0.88 + 0.12 * sin(uTime * 5.2 - localUV.x * 7.5);
    float energy = lerp(0.82, 1.24, flow) * pulse;
    float edgeWisp = saturate(texel.a * (0.86 + 0.28 * flow));
    float alpha = lerp(edgeWisp, texel.a * energy, uGlowPass) * coverage;

    float3 plasma = float3(1.0, 0.64, 0.54) * alpha;
    float3 rgb = texel.rgb * lerp(0.92 + 0.24 * flow, energy * 1.12, uGlowPass);
    // Subtle luminous coral-crimson energy wisp along flowing veins.
    rgb += float3(0.24, 0.03, 0.05) * (flowB * flowA * alpha * (1.0 - localUV.x * 0.5));
    rgb = lerp(rgb, plasma, uPlasma);
    rgb = lerp(rgb, float3(1.0, 0.14, 0.14) * alpha, burn);
    return float4(rgb * coverage, alpha);
}
technique RainbladePetal { pass P0 { PixelShader = compile ps_3_0 PetalPS(); } }
