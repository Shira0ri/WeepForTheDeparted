// ============================================================================
// OctoboltSlash.fx
// Multi-technique branchless shader for Acheron Octobolt Flash RMB visuals:
//   - StarGlintTech   (F31-F33): 4-point diagonal tsuba cross-star glint
//   - RazorBeamTech   (F36-F37, F57-F67): Needle-sharp violet-white cut beam
//   - CrescentArcTech (F38-F43, F61-F62): Curved electric-violet crescent arc
//
// 100% branchless ps_3_0 / vs_3_0 (FNA3D / MojoShader safe).
// Premultiplied alpha output for BlendState.AlphaBlend.
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uProgress;
float uSeed;
float uOpacity;
float uFlash;
float uAngle;
float uArcSpan;
float uThick;
float uFlip;

float3 uColHot;
float3 uColBright;
float3 uColDeep;

texture uNoiseTex;
sampler noiseSamp = sampler_state
{
    texture = <uNoiseTex>;
    magfilter = LINEAR;
    minfilter = LINEAR;
    mipfilter = LINEAR;
    AddressU = wrap;
    AddressV = wrap;
};

#define PI 3.14159265

struct VSInput
{
    float4 Position : POSITION0;
    float2 TexCoords : TEXCOORD0;
    float4 Color : COLOR0;
};

struct PSInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexCoords : TEXCOORD0;
};

PSInput VertexShaderFunction(VSInput v)
{
    PSInput o;
    o.Position = mul(v.Position, transformMatrix);
    o.Color = v.Color;
    o.TexCoords = v.TexCoords;
    return o;
}

// ----------------------------------------------------------------------------
// StarGlintTech: 4-point tsuba cross-star flare with white-hot core & halo
// ----------------------------------------------------------------------------
float4 StarGlintPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    float mask = 1.0 - smoothstep(0.74, 0.99, r);

    // Punchy pop-in and crisp exponential fade across uProgress (0..1)
    float open = smoothstep(0.0, 0.14, uProgress);
    float fade = 1.0 - smoothstep(0.28, 1.0, uProgress);
    float env = lerp(0.55, 1.0, open) * fade;
    float scale = 0.72 + 0.42 * smoothstep(0.0, 0.35, uProgress);

    float c = cos(uAngle);
    float s = sin(uAngle);
    float2 pr = float2(p.x * c + p.y * s, -p.x * s + p.y * c) / max(scale, 0.01);

    // Primary orthogonal 4-point razor spikes (horizontal streak slightly longer)
    float spikeH = exp(-abs(pr.y) * 34.0) * exp(-abs(pr.x) * 2.2) * 1.9;
    float spikeV = exp(-abs(pr.x) * 36.0) * exp(-abs(pr.y) * 2.9) * 1.6;
    // Tight inner diamond glint
    float diag = exp(-abs(pr.x - pr.y) * 44.0) * exp(-r * 6.5) * 0.55
               + exp(-abs(pr.x + pr.y) * 44.0) * exp(-r * 6.5) * 0.55;
    float core = exp(-r * r * 32.0) * 2.6;

    // Expanding thin violet energy pulse ring
    float ringR = uProgress * 0.76;
    float ring = exp(-pow(abs(r - ringR), 2.0) * 160.0) * (1.0 - uProgress) * 1.15;

    float hot = saturate((core + (spikeH + spikeV) * 0.55) * env) * mask;
    float body = saturate((spikeH + spikeV + diag + ring) * env) * mask;
    float halo = exp(-r * 3.8) * 0.42 * env * mask;

    float3 rgb = uColDeep * halo + uColBright * body + uColHot * hot;
    float alpha = saturate(hot + body * 0.85 + halo * 0.65) * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// RazorBeamTech: Needle-sharp tapering laser-cut vector with electric corona
// ----------------------------------------------------------------------------
float4 RazorBeamPS(PSInput input) : COLOR0
{
    float u = input.TexCoords.x;
    float cy = (input.TexCoords.y - 0.5) * 2.0;
    float absCy = abs(cy);

    // Taper smoothly to needle points at both ends (u = 0, u = 1)
    float endTaper = smoothstep(0.0, 0.14, u) * smoothstep(1.0, 0.86, u);
    // Pinch width tighter as uProgress -> 1
    float pinch = lerp(1.0, 0.18, smoothstep(0.45, 1.0, uProgress));
    float fade = 1.0 - smoothstep(0.58, 1.0, uProgress);

    float n1 = tex2D(noiseSamp, float2(u * 3.4 - uTime * 2.8 + uSeed, cy * 0.35 + uSeed * 0.7)).r;
    float n2 = tex2D(noiseSamp, float2(u * 8.2 + uTime * 4.1 - uSeed * 0.5, uSeed * 1.3)).r;

    // Slight electric jitter along the razor centerline
    float jitter = (n2 - 0.5) * 0.08 * (0.4 + 0.6 * uFlash);
    float d = abs(cy - jitter);

    float halfW = max(0.03, (0.28 + 0.18 * n1 + 0.22 * uFlash) * endTaper * pinch);
    float core = exp(-(d * d) / max(halfW * halfW * 0.065, 1e-5)) * (1.45 + uFlash * 1.15);
    float body = exp(-(d * d) / max(halfW * halfW * 0.42, 1e-5)) * (0.85 + 0.45 * n1);
    float corona = exp(-d / max(halfW * 1.15, 1e-4)) * (0.42 + 0.38 * n2) * endTaper;

    // Longitudinal high-frequency shimmer
    float shimmer = 0.85 + 0.15 * sin(u * 42.0 - uTime * 36.0 + uSeed * 19.0);

    float coreMask = saturate(core) * endTaper;
    float bodyMask = saturate(body + corona) * endTaper;
    float deepMask = saturate(corona * 1.15) * endTaper;

    float3 rgb = uColDeep * deepMask + uColBright * bodyMask + uColHot * coreMask;
    rgb *= shimmer;

    float alpha = saturate(coreMask + bodyMask * 0.82) * fade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// CrescentArcTech: Curved electric-violet energy crescent blade ribbon
// ----------------------------------------------------------------------------
float4 CrescentArcPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float c = cos(uAngle);
    float s = sin(uAngle);
    float2 p = float2(p0.x * c + p0.y * s, -p0.x * s + p0.y * c);
    p.y *= uFlip;

    float r = length(p);
    float theta = atan2(p.y, p.x); // -PI..PI centered around +X (0)

    float halfSpan = max(uArcSpan * 0.5, 0.05);
    float angNorm = theta / halfSpan; // -1..+1 inside arc
    float inSpan = 1.0 - smoothstep(0.92, 1.04, abs(angNorm));

    // Taper width smoothly toward sharp crescent horns
    float tipTaper = saturate(sin(saturate(angNorm * 0.5 + 0.5) * PI));
    float arcU = saturate(angNorm * 0.5 + 0.5);

    float n = tex2D(noiseSamp, float2(arcU * 2.6 - uTime * 1.9 + uSeed, r * 1.4 + uSeed * 0.4)).r;

    float targetR = 0.72 + (n - 0.5) * 0.04;
    float bandHalf = max(0.015, uThick * (0.28 + 0.72 * tipTaper));
    float d = r - targetR;

    // Asymmetric sharp outer razor edge, soft inward energy tail
    float radialDist = d > 0.0 ? abs(d) * 2.2 : abs(d);
    float core = exp(-(radialDist * radialDist) / max(bandHalf * bandHalf * 0.14, 1e-5)) * (1.25 + uFlash * 0.75);
    float body = exp(-(radialDist * radialDist) / max(bandHalf * bandHalf * 0.78, 1e-5)) * (0.78 + 0.42 * n);
    float outerMask = 1.0 - smoothstep(0.86, 0.99, r);

    float fade = 1.0 - smoothstep(0.45, 1.0, uProgress);
    float env = inSpan * tipTaper * outerMask * fade;

    float3 rgb = uColDeep * saturate(body * 0.9) + uColBright * saturate(body) + uColHot * saturate(core);
    float alpha = saturate(core + body * 0.8) * env * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

technique StarGlintTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 StarGlintPS();
    }
}

technique RazorBeamTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 RazorBeamPS();
    }
}

technique CrescentArcTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 CrescentArcPS();
    }
}
