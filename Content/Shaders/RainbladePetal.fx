sampler2D uImage0 : register(s0);
sampler2D uNoise : register(s1);
float uPlasma, uDissolve, uTime, uGlowPass;

float4 PetalPS(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    // Normalize atlas rows; elongated noise produces longitudinal ink-like veins.
    float2 p = float2(uv.x, frac(uv.y * 3.0));
    float a = tex2D(uNoise, p * float2(0.85, 4.0) - float2(uTime * 0.12, 0)).r;
    float b = tex2D(uNoise, p * float2(2.1, 9.0) - float2(uTime * 0.20, 0)).r;
    float fbm = a * 0.68 + b * 0.32;
    float4 texel = tex2D(uImage0, uv) * color;

    // Recede from the root while eating the sides; endpoint overrun guarantees
    // the complete original silhouette at zero and no residual pixels at one.
    float edge = 1.0 - abs(p.y * 2.0 - 1.0);
    float field = p.x + (fbm - 0.5) * 0.38 - lerp(-0.25, 1.30, uDissolve);
    float edgeField = edge + (b - 0.5) * 0.15 - uDissolve * 0.18;
    float coverage = smoothstep(0.0, 0.035, field) * smoothstep(0.0, 0.055, edgeField);
    float active = step(0.001, uDissolve);
    float lip = (1.0 - smoothstep(0.0, 0.12, field)) * coverage * active;
    float hot = (1.0 - smoothstep(0.0, 0.025, field)) * coverage * active;
    float glowFade = 1.0 - smoothstep(0.0, 0.30, uDissolve);
    float alpha = texel.a * coverage * lerp(1.0, glowFade, uGlowPass);
    // Narrow anisotropic streaks scroll outward; the broad pulse follows them.
    float vein = pow(saturate(1.0 - abs(b - 0.65) * 3.5), 5.0);
    float wave = 0.5 + 0.5 * sin(p.x * 18.0 - uTime * 3.0);
    float3 body = texel.rgb * (0.88 + 0.20 * fbm + 0.07 * wave);
    body += float3(0.28, 0.008, 0.016) * vein * texel.a;
    body = lerp(body, float3(0.75, 0.035, 0.018) * texel.a, lip * 0.85);
    body = lerp(body, float3(1.0, 0.75, 0.62) * texel.a, hot);
    body = lerp(body, float3(1.0, 0.4, 0.3) * texel.a, uPlasma);
    // FNA Additive uses source alpha: unpremultiply the glow once so the
    // sampled alpha, dissolve coverage and fade are applied exactly once.
    float3 glow = texel.rgb / max(texel.a, 0.0001);
    return float4(lerp(body * coverage, glow, uGlowPass), alpha);
}
technique RainbladePetal { pass P0 { PixelShader = compile ps_3_0 PetalPS(); } }
