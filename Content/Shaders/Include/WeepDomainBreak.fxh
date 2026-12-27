// ============================================================================
// WeepDomainBreak.fxh — Shared Screen-Break Fault Mask & Domain Split Helpers
//
// Consumers:
//   - WeepForTheDeparted/Content/Shaders/NihilityDomain.fx
//   - WeepForTheDeparted/Content/Shaders/BlackHoleSky.fx
//
// Coordinate space:
//   uv         : screen UV in [0, 1]^2
//   resolution : viewport size in pixels (width, height)
//   splitLine  : xy = projected fault center UV, zw = unit fault direction
//   breakParams: x = primary tear weight, y = secondary tear weight, w = active gate
//
// Target: ps_3_0 (FNA3D / MojoShader safe).
// ============================================================================

#ifndef WEEP_DOMAIN_BREAK_FXH
#define WEEP_DOMAIN_BREAK_FXH

// Samples the projected screen-space fracture mask along uSplitLine using isotropic 16:9 cover
// scaling and horizontal facing mirror (uSplitLine.z < 0 mirrors X for facing left).
// Returns (tearR, tearG, neutral/encoded BA) masked to [0, 1]^2.
float4 WeepBreakSample(sampler2D breakMaskTex, float2 uv, float2 resolution, float4 splitLine)
{
    float safeY = max(resolution.y, 1.0);
    float aspect = resolution.x / safeY;
    float coverScale = min(1.0, (16.0 / 9.0) / max(aspect, 0.001));
    float flipX = splitLine.z < 0.0 ? -1.0 : 1.0;
    float2 delta = uv - splitLine.xy;
    float2 maskUV = float2(delta.x * flipX * (aspect * (9.0 / 16.0)), delta.y) * coverScale + 0.5;
    float inside = step(0.0, maskUV.x) * step(maskUV.x, 1.0)
                 * step(0.0, maskUV.y) * step(maskUV.y, 1.0);
    float4 sampled = tex2D(breakMaskTex, saturate(maskUV));
    return float4(sampled.rg * inside, lerp(float2(0.5, 0.5), sampled.ba, inside));
}

// Evaluates the domain split retention factor: x = 1 - tear (0 inside broken cavity, 1 intact), y = 0.
// Uniform branch on breakParams.w avoids sampling breakMaskTex when Screen-Break is inactive.
float2 WeepDomainSplit(
    sampler2D breakMaskTex,
    float2 uv,
    float2 resolution,
    float4 splitLine,
    float4 breakParams)
{
    if (breakParams.w <= 0.001)
        return float2(1.0, 0.0);
    float4 mask = WeepBreakSample(breakMaskTex, uv, resolution, splitLine);
    float tear = saturate(max(mask.r * breakParams.x, mask.g * breakParams.y));
    return float2(1.0 - tear, 0.0);
}

#endif // WEEP_DOMAIN_BREAK_FXH
