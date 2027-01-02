// ============================================================================
// NihilityDismember.fx — Clean-Room Severed NPC Snapshot & Rail-Band Shader
//
// Samples pre-captured pixel-art NPC RenderTarget with POINT clamping.
// Two composable modes operate in snapshot-local pixel coordinates (pxLocal):
//   1. Sever Planes (uActiveCuts > 0): chilled spatial-stasis desaturation +
//      branchless twin-lobe crimson-white incision glow along active sever planes.
//   2. Void-Rending Slash Rail Band (uRailParams.z > 0 on uBasePass):
//      Evaluates the exact union SDF of the forward railgun corridor
//      (|dot(rel, normal)| <= halfWidth && dot(rel, aim) >= 0) and point-blank
//      grace circle (length(rel) <= pointBlank). Strictly inside the intersected
//      enemy silhouette band, grades pixels into the Nihility Domain monochrome
//      contrast curve with selective crimson highlights, an inner glowing crimson
//      corridor border, and silhouette rim accent (amplified inside Domain).
//      Pixels outside the band keep 100% normal color when uColdDesat == 0.
//
// Output is premultiplied alpha for AlphaBlend; all additive glow is masked by
// texel.a so zero color leaks onto transparent background pixels.
// ps_3_0 / vs_3_0
// ============================================================================

#define MAX_SEVER_PLANES 16

float4x4 uMatrix;
float2 uSnapDims;
float4 uCutGeom[MAX_SEVER_PLANES];   // xy = plane origin (center-relative px), zw = unit normal
float4 uCutStyle[MAX_SEVER_PLANES];  // x = glow energy, y = falloff half-width px, z = seam intensity
int uActiveCuts;
float uBasePass;                     // 1.0 = draw body + rail band + cuts; 0.0 = extra cut-glow batch
float uColdDesat;                    // 0..1 stasis desaturation factor (0 when no sever chill)
float uBodyShade;                    // brightness multiplier on severed body (1 when unchilled)
float3 uCoreColor;                   // white-hot incision line color
float3 uRimColor;                    // scarlet-crimson bleed color

// Void-Rending Slash enemy-only rail-band parameters (center-relative pxLocal space)
float2 uRailOrigin;                  // rail origin offset from NPC snapshot pivot (px)
float2 uRailAim;                     // unit rail aim direction
float4 uRailParams;                  // x = halfWidthPx, y = pointBlankPx, z = intensity [0..1], w = inDomainFlag
float uRailSoften;                   // initial snap flash amplitude [0..1], pre-capped when SoftenScreenBreakFlashes is set
float uRailReducedQuality;           // 1.0 = DomainVfxQuality.Reduced (disable animated border shimmer), 0.0 = Full
float uRailTime;                     // wrapped clock seconds for full-quality border shimmer

texture uSnapshotTex;
sampler snapSampler = sampler_state
{
    texture = <uSnapshotTex>;
    magfilter = POINT;
    minfilter = POINT;
    mipfilter = POINT;
    AddressU = clamp;
    AddressV = clamp;
};

struct VSInput
{
    float4 Position  : POSITION0;
    float2 TexCoords : TEXCOORD0;
    float4 Color     : COLOR0;
};

struct PSInput
{
    float4 Position  : POSITION0;
    float4 Color     : COLOR0;
    float2 TexCoords : TEXCOORD0;
};

PSInput VS_Sever(VSInput v)
{
    PSInput o;
    o.Position  = mul(v.Position, uMatrix);
    o.Color     = v.Color;
    o.TexCoords = v.TexCoords;
    return o;
}

float4 PS_Sever(PSInput input) : COLOR0
{
    float4 texel = tex2D(snapSampler, input.TexCoords) * input.Color;
    float2 pxLocal = (input.TexCoords - 0.5) * uSnapDims;

    // Stasis chill: shift severed body toward cool desaturated ash (no-op when uColdDesat == 0)
    float lum = dot(texel.rgb, float3(0.2126, 0.7152, 0.0722));
    float3 body = lerp(texel.rgb, float3(lum, lum, lum), uColdDesat) * uBodyShade;

    // Void-Rending Slash enemy-only Domain-graded rail band (base pass only)
    float railIntensity = saturate(uRailParams.z) * uBasePass;
    float3 railGlow = float3(0.0, 0.0, 0.0);
    if (railIntensity > 0.001)
    {
        // Branchless union SDF of forward half-corridor and point-blank grace circle
        float2 rel = pxLocal - uRailOrigin;
        float2 railNormal = float2(-uRailAim.y, uRailAim.x);
        float along = dot(rel, uRailAim);
        float perp = abs(dot(rel, railNormal));

        float2 q = float2(max(-along, 0.0), max(perp - uRailParams.x, 0.0));
        float corridorSdf = length(q) + min(max(-along, perp - uRailParams.x), 0.0);
        float circleSdf = length(rel) - uRailParams.y;
        float railSdf = min(corridorSdf, circleSdf);

        // Crisp sprite-aligned mask: strictly <= 0 inside the intersected corridor/grace zone
        float bandMask = 1.0 - smoothstep(-1.25, 1.25, railSdf);
        float innerDepth = max(-railSdf, 0.0);
        float innerBorder = bandMask * (1.0 - smoothstep(0.0, 4.5, innerDepth));

        // Unpremultiply sprite color to evaluate NihilityDomain.fx contrast curve accurately
        float safeA = max(texel.a, 0.0001);
        float3 straight = saturate(texel.rgb / safeA);
        float dLuma = dot(straight, float3(0.299, 0.587, 0.114));
        float contrastLuma = saturate((dLuma - 0.42) * 1.48 + 0.40);
        float3 mono = contrastLuma.xxx * float3(0.94, 0.96, 1.0);

        // Selective crimson retention + highlight crimson accent matching Nihility Domain palette
        float greenRatio = straight.g / max(straight.r, 0.001);
        float redDom = straight.r - max(straight.g * 1.45, straight.b * 1.30);
        float redMask = smoothstep(0.06, 0.25, redDom) * saturate(1.0 - (greenRatio - 0.28) / 0.16);
        float3 redBoost = float3(saturate(straight.r * 1.38 + 0.12), straight.gb * 0.76);
        float3 graded = lerp(mono, redBoost, saturate(redMask * 1.25));

        float inDomain = saturate(uRailParams.w);
        float hiMask = smoothstep(0.62, 0.95, contrastLuma);
        graded = lerp(graded, float3(1.0, 0.16, 0.24), hiMask * lerp(0.30, 0.58, inDomain));

        // 4-tap silhouette rim detection inside band (tex2Dlod avoids branch-gradient warnings)
        float2 texelStep = 1.5 / max(uSnapDims, float2(1.0, 1.0));
        float aL = tex2Dlod(snapSampler, float4(saturate(input.TexCoords + float2(-texelStep.x, 0.0)), 0.0, 0.0)).a;
        float aR = tex2Dlod(snapSampler, float4(saturate(input.TexCoords + float2(texelStep.x, 0.0)), 0.0, 0.0)).a;
        float aU = tex2Dlod(snapSampler, float4(saturate(input.TexCoords + float2(0.0, -texelStep.y)), 0.0, 0.0)).a;
        float aD = tex2Dlod(snapSampler, float4(saturate(input.TexCoords + float2(0.0, texelStep.y)), 0.0, 0.0)).a;
        float minNeighborA = min(min(aL, aR), min(aU, aD)) * input.Color.a;
        float silRim = saturate((texel.a - minNeighborA) * 1.45) * bandMask;

        // Subtle animated edge shimmer in Full quality; steady solid border in Reduced quality
        float shimmerWave = 0.86 + 0.14 * sin(along * 0.14 - uRailTime * 22.0 + perp * 0.08);
        float shimmer = lerp(shimmerWave, 1.0, saturate(uRailReducedQuality));

        // Inside Domain, amplify crimson border & silhouette rim to pop over world monochrome
        float domainBoost = lerp(1.0, 1.55, inDomain);
        float rimWeight = lerp(0.42, 1.05, inDomain);
        float3 crimsonBorder = float3(1.05, 0.10, 0.20) * (innerBorder * 0.95 + silRim * rimWeight) * domainBoost * shimmer;
        float3 snapFlash = float3(1.0, 0.34, 0.38) * saturate(uRailSoften) * (0.24 * bandMask + 0.55 * innerBorder);

        body = lerp(body, graded * texel.a, bandMask * railIntensity);
        railGlow = (crimsonBorder + snapFlash) * railIntensity * texel.a;
    }

    // Closest sever plane glow (broad scarlet aura + narrow white-hot seam)
    float peakAura = 0.0;
    float peakCore = 0.0;
    int cutCount = clamp(uActiveCuts, 0, MAX_SEVER_PLANES);
    [loop]
    for (int i = 0; i < cutCount; i++)
    {
        float dist   = abs(dot(pxLocal - uCutGeom[i].xy, uCutGeom[i].zw));
        float radius = max(uCutStyle[i].y, 0.001);
        float intensity = saturate(uCutStyle[i].z);
        float energy = uCutStyle[i].x * intensity;
        float ratio  = dist / radius;
        float aura   = exp(-ratio * ratio * 1.15) * energy;
        // Dimmed cuts suppress the white core more than the crimson rim.
        float core   = exp(-ratio * ratio * 4.20) * energy * intensity;
        peakAura = max(peakAura, aura);
        peakCore = max(peakCore, core);
    }

    float3 incision = (uRimColor * peakAura + uCoreColor * peakCore) * texel.a;
    return float4(body * uBasePass + railGlow + incision, texel.a * uBasePass);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Sever();
        PixelShader  = compile ps_3_0 PS_Sever();
    }
}
