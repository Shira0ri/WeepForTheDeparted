// ============================================================================
// OctoboltSlash.fx
// Crisp anime ink-and-razor cel-shaded shaders for Acheron Octobolt Flash RMB:
//   - StarGlintTech          (F31-F33, F57+): Tilted razor 4-point cross-star glint
//   - RazorBeamTech          (F36-F37, F57-F67, lightning): Cel-stepped razor cut beam
//   - CrescentArcTech        (F38-F43, F61-F62): Cel-shaded crescent & tilted 3D oval
//   - DomainSingularityTech  (Domain RMB finale): Void core + photon ring + tilted accretion flare + dual shockwave rings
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
    float wH = (0.045 * pow(max(saturate(1.0 - abs(pr.x) / reachH), 1e-4), 1.8) + 0.003) * pinch;
    float wV = (0.040 * pow(max(saturate(1.0 - abs(pr.y) / reachV), 1e-4), 1.8) + 0.003) * pinch;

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
    float endTaper = smoothstep(0.0, 0.16, u) * (1.0 - smoothstep(0.84, 1.0, u));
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
    float theta = atan2(pe.y, (abs(pe.x) + abs(pe.y) < 1e-5) ? 1e-5 : pe.x);

    float halfSpan = max(uArcSpan * 0.5, 0.05);
    float angNorm = theta / halfSpan;
    float inSpan = 1.0 - smoothstep(0.92, 1.02, abs(angNorm));

    // Sharp scythe horn taper toward both ends
    float arcU = saturate(angNorm * 0.5 + 0.5);
    float tipTaper = pow(max(saturate(sin(arcU * PI)), 1e-4), 0.78);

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

// ----------------------------------------------------------------------------
// DomainSingularityTech: Nihility Domain Octobolt RMB Crimson Singularity
//   - uProgress : 0..1 burst lifetime
//   - uAngle    : +atan2(DiskShape.Y, DiskShape.X) (~+8.02 deg CW, matching BlackHoleSky.fx)
//   - uThick    : normalized void core radius in [-1, 1] quad space
//   - uOpacity  : void core & halo opacity (holds solid, then fades during collapse)
//   - uFlash    : accretion flare boost (1 at impact -> 0 decay)
//   Premultiplied alpha output: solid #000000 void core masks additive/world behind it.
// ----------------------------------------------------------------------------
float3 RotateSlash3D(float3 v, float3 axis, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

float4 DomainSingularityPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    float edgeGuard = 1.0 - smoothstep(0.92, 1.0, r);

    // Seamless polar noise for subtle turbulent plasma on the halo & shockwave rings
    float2 dir = p / max(r, 1e-4);
    float n1 = tex2D(noiseSamp, dir * 0.26 + 0.5 + float2(r * 0.32 - uTime * 0.18 + uSeed, uTime * 0.08)).r;
    float n2 = tex2D(noiseSamp, float2(-dir.y, dir.x) * 0.22 + 0.5 - float2(r * 0.25 + uTime * 0.14, uSeed)).r;
    float noise = lerp(n1, n2, 0.5);

    float coreR = max(uThick, 0.001);
    float coreVis = smoothstep(0.006, 0.028, uThick) * saturate(uOpacity);

    // 1) Primary blazing crimson-white shockwave ring expanding from coreR -> 0.90
    float ease1 = 1.0 - pow(max(saturate(1.0 - uProgress), 1e-4), 3.3);
    float ringR1 = lerp(max(coreR, 0.14), 0.90, ease1);
    float ringFade1 = pow(max(saturate(1.0 - uProgress), 1e-4), 1.4);
    float dRing1 = r - ringR1;
    float wCrimson1 = lerp(0.056, 0.018, uProgress);
    float wWhite1 = lerp(0.013, 0.0055, uProgress);
    float ringCrimson1 = exp(-(dRing1 * dRing1) / (wCrimson1 * wCrimson1)) * (0.78 + 0.38 * noise) * ringFade1;
    float ringWhite1 = exp(-(dRing1 * dRing1) / (wWhite1 * wWhite1)) * ringFade1;

    // 2) Delayed trailing crimson echo ring
    float p2 = saturate((uProgress - 0.06) / 0.94);
    float ease2 = 1.0 - pow(max(1.0 - p2, 1e-4), 3.0);
    float ringR2 = lerp(max(coreR, 0.12), 0.68, ease2);
    float ringFade2 = pow(max(1.0 - p2, 1e-4), 1.55) * smoothstep(0.06, 0.13, uProgress);
    float dRing2 = r - ringR2;
    float wEcho = lerp(0.022, 0.009, p2);
    float ringEcho = exp(-(dRing2 * dRing2) / (wEcho * wEcho)) * ringFade2 * 0.68;

    float3 ringsRgb = uColBright * (ringCrimson1 * 0.96 + ringEcho * 0.85)
                    + uColDeep * (ringCrimson1 * 0.35 + ringEcho * 0.25)
                    + uColHot * (ringWhite1 * 1.15);
    float ringsAlpha = saturate(ringCrimson1 * 0.92 + ringWhite1 * 0.96 + ringEcho * 0.60);

    // 3) 16-step 3D curved-ray raymarched black hole + tilted volumetric accretion torus
    float c = cos(uAngle);
    float s = sin(uAngle);
    float2 d = float2(p.x * c + p.y * s, -p.x * s + p.y * c);
    float3 tiltAxis = float3(1.0, 0.0, 0.0);
    float3 rp = RotateSlash3D(float3(d / coreR, -4.6), tiltAxis, 0.26);
    float3 rd = RotateSlash3D(float3(0.0, 0.0, 1.0), tiltAxis, 0.26);
    float jitter = frac(sin(dot(float3(input.TexCoords, uTime), float3(12.9898, 78.233, 51.9852))) * 43758.5453);
    rp += rd * (jitter * 0.32);

    float captured = 0.0;
    float3 torusRgb = 0.0;
    float torusDens = 0.0;
    [loop] for (int i = 0; i < 16; i++)
    {
        float rr = max(length(rp), 0.001);
        captured = max(captured, 1.0 - smoothstep(0.90, 1.06, rr));
        float3 pull = -rp / rr * min(1.30 / (rr * rr), 0.16) * (1.0 - captured);
        rp += pull + rd * (0.46 * (1.0 - captured));

        float3 q = rp / float3(1.0, 0.20, 1.0);
        float torus = length(float2(length(q.xz) - 2.15, q.y)) - 0.72;
        float dens = saturate(-torus * 1.85) * (1.0 - captured);
        float fil = 0.62 + 0.38 * sin(atan2(q.x, (abs(q.x) + abs(q.z) < 1e-5) ? 1e-5 : q.z) * 6.0 + length(q.xz) * 4.5 - uTime * 3.0 + uSeed);
        torusRgb += lerp(uColDeep, uColBright, fil) * (dens * fil * 0.16) + uColHot * (dens * dens * 0.08);
        torusDens += dens * 0.14;
    }

    float outDist = max(0.0, r - coreR);
    float haloTight = exp(-outDist / max(coreR * 0.48, 0.02)) * (0.75 + 0.32 * noise);
    float3 bgRgb = ringsRgb + (uColBright * (haloTight * 0.72) + torusRgb * (0.90 + 0.45 * uFlash)) * coreVis;
    float bgAlpha = saturate(max(ringsAlpha, max(haloTight * 0.72, torusDens)) * coreVis);

    // 4) Solid pitch-black event horizon shadow (curved-ray captured core)
    float voidMask = max(captured, 1.0 - smoothstep(coreR - 0.010, coreR + 0.004, r)) * coreVis;
    float3 colRgb = bgRgb * (1.0 - voidMask);
    float colAlpha = saturate(bgAlpha * (1.0 - voidMask) + voidMask);

    // 5) Razor-sharp white-hot photon ring right on the event horizon
    float dPhoton = r - coreR;
    float photonW = 0.011 + 0.004 * uFlash;
    float photonRing = exp(-(dPhoton * dPhoton) / (photonW * photonW)) * coreVis;
    colRgb += uColHot * (photonRing * 1.20) + uColBright * (photonRing * 0.35);
    colAlpha = saturate(max(colAlpha, photonRing * 0.96));

    // 6) Crisp tilted accretion flare streak crossing IN FRONT of the black void core
    float diskLen = max(coreR * (3.6 + 2.6 * uFlash), 0.02);
    float xFrac = saturate(abs(d.x) / diskLen);
    float xTaper = pow(max(saturate(1.0 - xFrac), 1e-4), 1.35) * (1.0 - smoothstep(0.86, 1.0, xFrac));
    float yOuterW = max(0.004, (0.020 + 0.028 * uFlash) * (0.18 + 0.82 * xTaper));
    float yCoreW = max(0.002, yOuterW * 0.34);
    float diskOuter = exp(-(d.y * d.y) / (yOuterW * yOuterW)) * xTaper * coreVis;
    float diskCore = exp(-(d.y * d.y) / (yCoreW * yCoreW)) * xTaper * coreVis;

    colRgb += uColBright * (diskOuter * 0.95) + uColHot * (diskCore * 1.25);
    colAlpha = saturate(max(colAlpha, max(diskOuter * 0.85, diskCore * 0.98)));

    float finalAlpha = saturate(colAlpha * edgeGuard * input.Color.a);
    return float4(colRgb * edgeGuard * input.Color.a, finalAlpha);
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

technique DomainSingularityTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 DomainSingularityPS();
    }
}
