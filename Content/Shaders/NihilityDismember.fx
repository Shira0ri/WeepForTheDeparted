// ============================================================================
// NihilityDismember.fx — Clean-Room Severed NPC Snapshot Shader
// Samples pre-captured pixel-art NPC RenderTarget with POINT clamping, applies
// chilled spatial-stasis desaturation, and renders twin-lobe crimson-white
// incision glow along active sever planes in snapshot-local pixel coords.
// Branchless loop over uActiveCuts; premultiplied alpha output for AlphaBlend.
// ps_3_0 / vs_3_0
// ============================================================================

#define MAX_SEVER_PLANES 16

float4x4 uMatrix;
float2 uSnapDims;
float4 uCutGeom[MAX_SEVER_PLANES];   // xy = plane origin (center-relative px), zw = unit normal
float4 uCutStyle[MAX_SEVER_PLANES];  // x = glow energy, y = falloff half-width px, z = seam intensity
int uActiveCuts;
float uBasePass;                     // 1.0 = draw chilled body + cuts; 0.0 = extra cut-glow batch only
float uColdDesat;                    // 0..1 desaturation factor
float uBodyShade;                    // brightness multiplier on severed body
float3 uCoreColor;                   // white-hot incision line color
float3 uRimColor;                    // scarlet-crimson bleed color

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

    // Stasis chill: shift body toward cool desaturated ash
    float lum = dot(texel.rgb, float3(0.2126, 0.7152, 0.0722));
    float3 chilled = lerp(texel.rgb, float3(lum, lum, lum), uColdDesat) * uBodyShade;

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
    return float4(chilled * uBasePass + incision, texel.a * uBasePass);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Sever();
        PixelShader  = compile ps_3_0 PS_Sever();
    }
}
