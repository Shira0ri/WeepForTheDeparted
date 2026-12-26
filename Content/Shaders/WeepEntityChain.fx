// ============================================================================
// WeepEntityChain.fx — Chained Entity Silhouette Rim & Phase Ghost Post-Process
//
// Sampler bindings:
//   s0 (uImage0) : Isolated entity capture RenderTarget (LinearClamp).
//
// Coordinate space:
//   uv (TEXCOORD0) in [0, 1]^2 full-screen capture UV; 4-neighbor dilation steps
//   by uTexelSize, masking out the interior so the normal entity renders intact.
//
// Parameters:
//   uTexelSize : 1 / capture RT resolution (xy)
//   uTime      : Elapsed seconds for pulsing rim modulation
//   uStrength  : Overall aura opacity multiplier
//
// Techniques:
//   - AcheronPhaseTech (P0): Crimson phase silhouette rim + directional ghost
//   - WitheredKnotTech (P0): Ash-crimson Withered Knot silhouette rim + ghost
// ============================================================================

sampler uImage0 : register(s0);
float2 uTexelSize;
float uTime;
float uStrength;

float4 Aura(float2 uv, float phase) : COLOR0
{
    float center = tex2D(uImage0, saturate(uv)).a;
    float edge = max(max(tex2D(uImage0, saturate(uv + float2(uTexelSize.x, 0))).a,
                         tex2D(uImage0, saturate(uv - float2(uTexelSize.x, 0))).a),
                     max(tex2D(uImage0, saturate(uv + float2(0, uTexelSize.y))).a,
                         tex2D(uImage0, saturate(uv - float2(0, uTexelSize.y))).a));
    float ghost = tex2D(uImage0, saturate(uv + uTexelSize * float2(3.0, -2.0))).a;
    float pulse = 0.8 + 0.2 * sin(uTime * 3.0 + phase);
    float rim = saturate(edge - center);
    float alpha = saturate((rim * 0.8 + ghost * (1.0 - center) * 0.18) * pulse * uStrength);
    float3 color = lerp(float3(0.9, 0.03, 0.16), float3(0.46, 0.36, 0.40), phase * 0.3);
    return float4(color * alpha, alpha);
}
float4 Acheron(float2 uv : TEXCOORD0) : COLOR0 { return Aura(uv, 0.0); }
float4 Withered(float2 uv : TEXCOORD0) : COLOR0 { return Aura(uv, 1.0); }
technique AcheronPhaseTech { pass P0 { PixelShader = compile ps_3_0 Acheron(); } }
technique WitheredKnotTech { pass P0 { PixelShader = compile ps_3_0 Withered(); } }
