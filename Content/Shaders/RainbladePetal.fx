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
    float flowA = tex2D(uNoise, localUV * float2(1.6, 1.0) - float2(uTime * 1.15, 0.0)).r;
    float flowB = tex2D(uNoise, localUV * float2(3.0, 1.8) - float2(uTime * 2.10, uTime * 0.35)).r;
    float flow = flowA * 0.60 + flowB * 0.40;
    float noise = flow - 0.5;

    // Wispy UV flutter (stronger on the additive glow pass, clamped inside the current atlas row).
    float rowStart = floor(uv.y * 3.0) / 3.0;
    float2 shimmerOffset = float2(noise * 0.014, (flowB - 0.5) * 0.010) * (0.35 + 0.95 * uGlowPass);
    float2 sampleUV = float2(
        saturate(uv.x + shimmerOffset.x),
        clamp(uv.y + shimmerOffset.y, rowStart + 0.002, rowStart + 0.331)
    );
    float4 texel = tex2D(uImage0, sampleUV) * color;

    // Overrun both endpoints so a zero threshold preserves the root and one removes the tip.
    float threshold = lerp(-0.18, 1.18, uDissolve);
    float distance = localUV.x + noise * 0.18 - threshold;
    float coverage = smoothstep(0.0, 0.018, distance);
    float burn = (1.0 - smoothstep(0.0, 0.095, distance)) * step(0.001, uDissolve);

    // Ethereal mist modulation: translucent breathing interior + outward-travelling energy waves.
    float wave = 0.5 + 0.5 * sin(uTime * 7.0 - localUV.x * 9.5 + flowA * 2.5);
    float wispBand = smoothstep(0.28, 0.82, flow);
    float bodyAlpha = texel.a * lerp(0.56, 0.96, wispBand * 0.75 + wave * 0.25);
    float glowAlpha = texel.a * lerp(0.65, 1.45, wispBand * 0.65 + wave * 0.35);
    float alpha = saturate(lerp(bodyAlpha, glowAlpha, uGlowPass)) * coverage;

    float3 plasma = float3(1.0, 0.64, 0.54) * alpha;
    float3 rgb = texel.rgb * lerp(0.85 + 0.35 * wispBand, 1.05 + 0.55 * wave, uGlowPass);
    // Luminous coral-crimson energy wisps streaming outward from root to tip.
    float vein = pow(saturate(flowA * flowB * 2.2), 1.6) * (0.55 + 0.45 * wave);
    rgb += float3(0.75, 0.10, 0.16) * (vein * alpha * (1.0 - localUV.x * 0.35));
    rgb = lerp(rgb, plasma, uPlasma);
    rgb = lerp(rgb, float3(1.0, 0.14, 0.14) * alpha, burn);
    return float4(rgb * coverage, alpha);
}
technique RainbladePetal { pass P0 { PixelShader = compile ps_3_0 PetalPS(); } }
