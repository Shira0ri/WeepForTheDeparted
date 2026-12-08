// ============================================================================
// OctoboltSlash.fx
// Crisp anime ink-and-razor cel-shaded shaders for Acheron Octobolt Flash RMB:
//   - StarGlintTech   (F31-F33, F57+): Tilted razor 4-point cross-star glint
//   - RazorBeamTech   (F36-F37, F57-F67, lightning): Cel-stepped razor cut beam
//   - CrescentArcTech (F38-F43, F61-F62): Cel-shaded crescent & tilted 3D oval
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
float uEllipseY;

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
// StarGlintTech: Razor-sharp tilted 4-point cross-star flare (no circular ring)
// ----------------------------------------------------------------------------
float4 StarGlintPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    float mask = 1.0 - smoothstep(0.82, 0.99, r);

    // Snappy pop-in and razor pinch-out
    float open = smoothstep(0.0, 0.12, uProgress);
    float fade = 1.0 - smoothstep(0.24, 1.0, uProgress);
    float pinch = lerp(1.0, 0.24, smoothstep(0.32, 1.0, uProgress));
    float scale = (0.76 + 0.34 * open) * lerp(1.0, 0.72, smoothstep(0.55, 1.0, uProgress));

    float c = cos(uAngle);
    float s = sin(uAngle);
    float2 pr = float2(p.x * c + p.y * s, -p.x * s + p.y * c) / max(scale, 0.01);

    // Concave razor-blade spike widths tapering cleanly to needle points
    float reachH = 0.94;
    float reachV = 0.76;
    float wH = (0.045 * pow(saturate(1.0 - abs(pr.x) / reachH), 1.8) + 0.003) * pinch;
    float wV = (0.040 * pow(saturate(1.0 - abs(pr.y) / reachV), 1.8) + 0.003) * pinch;

    float capH = 1.0 - smoothstep(reachH - 0.08, reachH, abs(pr.x));
    float capV = 1.0 - smoothstep(reachV - 0.08, reachV, abs(pr.y));

    float spikeH = (1.0 - smoothstep(wH * 0.45, wH * 1.45, abs(pr.y))) * capH;
    float spikeV = (1.0 - smoothstep(wV * 0.45, wV * 1.45, abs(pr.x))) * capV;

    // Crisp inner 4-point diamond core + tight electric-violet rim
    float diamond = (abs(pr.x) * 1.15 + abs(pr.y) * 1.15);
    float coreDiamond = 1.0 - smoothstep(0.05 * pinch, 0.14 * pinch, diamond);
    float rimDiamond = (1.0 - smoothstep(0.08 * pinch, 0.22 * pinch, diamond)) * (1.0 - coreDiamond);

    float coreMask = saturate(max(coreDiamond, (spikeH + spikeV) * 0.72));
    float bodyMask = saturate(max(spikeH, spikeV) + rimDiamond);
    float inkMask = saturate((1.0 - smoothstep(wH * 1.4, wH * 2.3, abs(pr.y))) * capH
                           + (1.0 - smoothstep(wV * 1.4, wV * 2.3, abs(pr.x))) * capV) * (1.0 - bodyMask);

    float3 rgb = uColDeep * (inkMask * 0.35)
               + uColBright * (bodyMask * 0.95)
               + uColHot * (coreMask * 1.15);

    float alpha = saturate(max(max(coreMask, bodyMask * 0.92), inkMask * 0.55))
                * mask * fade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// RazorBeamTech: Cel-stepped razor laser-cut needle with dark negative-space rim
// ----------------------------------------------------------------------------
float4 RazorBeamPS(PSInput input) : COLOR0
{
    float u = input.TexCoords.x;
    float cy = (input.TexCoords.y - 0.5) * 2.0;

    // Sharp needle taper at both endpoints
    float endTaper = smoothstep(0.0, 0.16, u) * smoothstep(1.0, 0.84, u);
    float pinch = lerp(1.0, 0.14, smoothstep(0.42, 1.0, uProgress));
    float fade = 1.0 - smoothstep(0.56, 1.0, uProgress);

    float n1 = tex2D(noiseSamp, float2(u * 4.2 - uTime * 2.4 + uSeed, cy * 0.25 + uSeed * 0.7)).r;
    float n2 = tex2D(noiseSamp, float2(u * 9.5 + uTime * 3.8 - uSeed * 0.5, uSeed * 1.3)).r;

    float jitter = (n2 - 0.5) * 0.045 * (0.25 + 0.75 * uFlash);
    float d = abs(cy - jitter);

    // 3-band hard cel profile: white-hot needle -> electric violet blade -> ink-indigo edge
    float coreW = max(0.015, (0.14 + 0.12 * uFlash) * endTaper * pinch);
    float bodyW = max(0.040, (0.42 + 0.16 * n1 + 0.20 * uFlash) * endTaper * pinch);
    float inkW  = max(0.065, bodyW + 0.14 * endTaper * pinch);
    float rimW  = max(0.085, inkW + 0.07 * endTaper * pinch);

    float coreMask = (1.0 - smoothstep(coreW * 0.60, coreW * 1.12, d)) * endTaper;
    float bodyRaw  = (1.0 - smoothstep(bodyW * 0.78, bodyW * 1.10, d)) * endTaper;
    float inkRaw   = (1.0 - smoothstep(inkW * 0.84, inkW * 1.06, d)) * endTaper;
    float rimRaw   = (1.0 - smoothstep(rimW * 0.86, rimW * 1.06, d)) * endTaper;

    float bodyBand = saturate(bodyRaw - coreMask);
    float inkBand  = saturate(inkRaw - bodyRaw);
    float rimBand  = saturate(rimRaw - inkRaw);

    float shimmer = 0.90 + 0.10 * sin(u * 38.0 - uTime * 28.0 + uSeed * 17.0);

    // Negative-space deep void ink between violet blade and thin outer violet glint
    float3 rgb = uColHot * (coreMask * 1.25)
               + uColBright * (bodyBand * (0.95 + 0.20 * n1) + rimBand * 0.75)
               + uColDeep * (inkBand * 0.28 + bodyBand * 0.22);
    rgb *= shimmer;

    float alpha = saturate(max(coreMask, max(bodyRaw * 0.95, max(inkRaw * 0.82, rimRaw * 0.55))))
                * fade * uOpacity * input.Color.a;
    return float4(rgb * alpha, alpha);
}

// ----------------------------------------------------------------------------
// CrescentArcTech: Crisp cel-shaded anime blade crescent & foreshortened 3D oval
// ----------------------------------------------------------------------------
float4 CrescentArcPS(PSInput input) : COLOR0
{
    float2 p0 = (input.TexCoords - 0.5) * 2.0;
    float c = cos(uAngle);
    float s = sin(uAngle);
    float2 p = float2(p0.x * c + p0.y * s, -p0.x * s + p0.y * c);
    p.y *= uFlip;

    // Foreshorten perpendicular axis for tilted 3D oval collector ring (uEllipseY < 1)
    float2 pe = float2(p.x, p.y / max(uEllipseY, 0.25));
    float r = length(pe);
    float theta = atan2(pe.y, pe.x);

    float halfSpan = max(uArcSpan * 0.5, 0.05);
    float angNorm = theta / halfSpan;
    float inSpan = 1.0 - smoothstep(0.92, 1.02, abs(angNorm));

    // Sharp scythe horn taper toward both ends
    float arcU = saturate(angNorm * 0.5 + 0.5);
    float tipTaper = pow(saturate(sin(arcU * PI)), 0.78);

    float n = tex2D(noiseSamp, float2(arcU * 3.1 - uTime * 1.6 + uSeed, r * 1.3 + uSeed * 0.4)).r;

    float targetR = 0.78;
    float bandW = max(0.014, uThick * (0.10 + 0.90 * tipTaper));
    float d = r - targetR;

    // Asymmetric scythe blade: razor-hard outer cutting edge, angular cel cutouts inward
    float outerCut = 1.0 - smoothstep(0.002, 0.026, d);
    float coreDist = max(0.0, -d) + max(0.0, d) * 2.8;
    float coreW = max(0.008, bandW * (0.24 + 0.16 * uFlash));
    float bodyW = max(0.020, bandW * (0.78 + 0.24 * (n - 0.5)));
    float inkW  = bodyW + max(0.018, bandW * 0.28);

    float coreMask = (1.0 - smoothstep(coreW * 0.65, coreW * 1.15, coreDist)) * outerCut;
    float bodyRaw  = (1.0 - smoothstep(bodyW * 0.78, bodyW * 1.08, coreDist)) * outerCut;
    float inkRaw   = (1.0 - smoothstep(inkW * 0.82, inkW * 1.08, coreDist)) * outerCut;

    float bodyBand = saturate(bodyRaw - coreMask);
    float inkBand  = saturate(inkRaw - bodyRaw);

    float outerMask = 1.0 - smoothstep(0.90, 0.99, r);
    float fade = 1.0 - smoothstep(0.50, 1.0, uProgress);
    float env = inSpan * step(0.02, tipTaper) * outerMask * fade;

    float3 rgb = uColHot * (coreMask * (1.15 + 0.35 * uFlash))
               + uColBright * (bodyBand * 1.05)
               + uColDeep * (inkBand * 0.35 + bodyBand * 0.18);

    float alpha = saturate(max(coreMask, max(bodyRaw * 0.94, inkRaw * 0.78)))
                * env * uOpacity * input.Color.a;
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
