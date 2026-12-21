sampler2D uPrimary : register(s0);
sampler2D uSecondary : register(s1);
sampler2D uMask : register(s2);
sampler2D uFourth : register(s3);

float2 uFocal;
float2 uScreenSize;
float4 uSplitLine;
float4 uBreakParams;
float uCrimsonStart;
float uPhase;
float uProgress;
float uTime;
float uSoften;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uHdrEncodeScale;
float uBloomThreshold;
float2 uTexelSize;
float uHotMix;
float uMelt;
float uPulse;
float uSnap1Advance;
float uPhase6;
float uTension;
float4x4 uWorldViewProjection;

float2 ScreenUV(float2 uv)
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 delta = uv - uSplitLine.xy;
    delta.x *= aspect;
    float2 dir = uSplitLine.zw;
    float2 local = float2(dot(delta, dir), dot(delta, float2(-dir.y, dir.x)));
    float coverScale = min(1.0, (16.0 / 9.0) / max(aspect, 0.001));
    return float2(local.x / aspect, local.y) * coverScale + 0.5;
}

float AudienceMask(float2 uv)
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 d = uv - uAudienceCenter;
    d.x *= aspect;
    float edge = 2.0 / max(uScreenSize.y, 1.0);
    return lerp(1.0, 1.0 - smoothstep(uAudienceRadius - edge, uAudienceRadius, length(d)), saturate(uAudienceActive));
}

float4 PS_RefractAndCavity(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 inner = tex2D(uSecondary, art);
    float4 warp = tex2D(uMask, art);
    float4 shade = tex2D(uFourth, art);
    float2 refUV = saturate(uv + (inner.rg - 0.5) * float2(24.0 / uScreenSize.x, 24.0 / uScreenSize.y));
    float4 scene = tex2D(uPrimary, refUV);
    float luma = dot(scene.rgb, float3(0.299, 0.587, 0.114));
    float ringProtect = 1.0 - 0.72 * smoothstep(0.75, 1.15, luma);
    float pane = smoothstep(0.02, 0.15, inner.a);
    float sheen = inner.b * 0.30 * ringProtect;
    scene.rgb = lerp(scene.rgb, scene.rgb * (1.0 - inner.a * 0.35 * ringProtect) + float3(0.92, 0.94, 0.98) * sheen, pane);
    float plate = shade.a * smoothstep(12.562, 12.72, uTime) * (1.0 - 0.82 * uMelt);
    float delay = saturate((uTime - 12.562 - warp.b * 0.24) / 0.52);
    plate *= 1.0 - (1.0 - delay) * (1.0 - delay);
    float2 warped = saturate(uv + warp.rg * 96.0 / uScreenSize);
    float3 reflected = tex2D(uPrimary, warped).rgb;
    float gradient = saturate(shade.r * 2.0 - 1.0);
    float3 charcoal = lerp(float3(0.025, 0.022, 0.026), float3(0.115, 0.12, 0.14), gradient);
    float lower = smoothstep(0.40, 0.54, art.y);
    float category = floor(warp.a * 6.0 + 0.5);
    float silver = (category == 3.0 ? 1.0 : 0.0) * lower;
    float tilt_ang = (shade.g * 2.0 - 1.0) * 3.14159265;
    float red_catch = shade.b;
    float specSweep = exp(-pow((tilt_ang + 0.25 - 0.3 * sin(uTime * 2.0)) / 0.34, 2.0));
    float3 slab = reflected * lerp(0.48, 0.76, lower) + charcoal;
    slab += float3(0.93, 0.95, 0.98) * silver * (0.08 + 0.18 * specSweep * uTension);
    float flash0 = exp(-0.5 * pow((uTime - 12.73) / 0.14, 2.0));
    float flash1 = exp(-0.5 * pow((uTime - 12.83) / 0.10, 2.0));
    float flash2 = exp(-0.5 * pow((uTime - 13.16) / 0.15, 2.0));
    float flash = (category == 4.0 ? 0.32 * flash0 : 0.0) + (category == 5.0 ? 0.42 * flash1 : 0.0) + (category == 6.0 ? 0.49 * flash2 : 0.0);
    slab += float3(1.0, 0.95, 0.97) * flash + float3(1.0, 0.04, 0.06) * red_catch * plate * 0.22;
    float slabProtect = 1.0 - 0.75 * smoothstep(0.78, 1.12, luma);
    scene.rgb = lerp(scene.rgb, slab, plate * slabProtect);
    return float4(scene.rgb, 1.0);
}

float4 PS_TrenchesAndBase(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 cavity = tex2D(uSecondary, art);
    float4 emit = tex2D(uMask, art);
    float4 trench = tex2D(uFourth, art);
    float4 scene = tex2D(uPrimary, uv);
    bool preSnap2 = uProgress < 0.45;
    float snap1 = saturate((uSnap1Advance + 0.16 - emit.b) / 0.30);
    float claws = (1.0 - smoothstep(0.02, 0.12, emit.a)) * (1.0 - smoothstep(0.84, 1.0, uProgress));
    float phase2 = (1.0 - smoothstep(0.40, 0.45, uProgress)) * claws;
    float2 d = art - float2(0.5, 0.5);
    float radial = length(d);
    float surge = uPhase6 * (1.0 - smoothstep(0.12, 0.42, abs(radial - 0.39)));
    float arrival = preSnap2 ? -0.35 + 2.35 * trench.b : 0.0;
    float stress_core = preSnap2 ? trench.a : 0.0;
    float fault_occ = preSnap2 ? 0.0 : emit.a;
    float trench_alpha = preSnap2 ? 0.0 : trench.r;
    float r_front = preSnap2 ? 0.0 : trench.a * 3.2;
    float occ = saturate(cavity.r * (1.0 - 0.80 * uMelt) + fault_occ * snap1 * 0.65 + stress_core * 0.58 + phase2 * 0.58);
    scene.rgb = lerp(scene.rgb, float3(0.020, 0.002, 0.004), occ);
    float ruby = cavity.g * 2.0 * (0.42 + 0.22 * uPulse + 0.16 * surge) * (1.0 - 0.35 * uMelt);
    scene.rgb += float3(1.35, 0.042, 0.060) * ruby;
    float trenchMask = preSnap2 ? 0.0 : trench_alpha * (0.68 + 0.32 * uProgress);
    float radialFront = smoothstep(0.0, 1.0, r_front - radial);
    scene.rgb *= 1.0 - trenchMask * 0.88;
    scene.rgb += float3(0.020, 0.002, 0.004) * arrival * (1.0 - radialFront);
    float lips = (preSnap2 ? 0.0 : trench.g) * 1.65 * (0.42 + 0.16 * uPulse + 0.28 * surge);
    scene.rgb += float3(1.0, 0.036, 0.054) * lips;
    scene.rgb += float3(0.92, 0.94, 0.98) * trench.b * (0.22 + 0.42 * uTension);
    scene.rgb += float3(1.0, 0.04, 0.06) * surge * 0.26;
    return scene;
}

float4 PS_CompositeShards(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 scene = tex2D(uPrimary, uv);
    float4 encoded = tex2D(uSecondary, art);
    float4 bloom = tex2D(uMask, art);
    float4 cavity = tex2D(uFourth, art);
    float3 shard = encoded.rgb * uHdrEncodeScale;
    float obsidianProtect = 1.0 - 0.85 * cavity.r;
    float melt = saturate(uMelt);
    scene.rgb = lerp(scene.rgb, scene.rgb * (1.0 - melt) + float3(1.55, 0.28, 0.31) * melt, melt);
    scene.rgb += shard * (1.0 - melt);
    scene.rgb += float3(1.0, 0.036, 0.054) * bloom.r * uHdrEncodeScale * obsidianProtect;
    scene.rgb += float3(0.92, 0.94, 0.98) * bloom.g * 0.45;
    float hot = saturate(uHotMix);
    float3 rimColor = lerp(float3(0.55, 0.012, 0.025), float3(3.30, 2.28, 2.52), hot);
    scene.rgb += rimColor * cavity.b * 2.0 * (0.42 + 0.58 * hot) + float3(0.92, 0.94, 0.98) * cavity.a * hot;
    return scene;
}

float4 PS_CracksAndFilmic(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 scene = tex2D(uPrimary, uv);
    float4 crack = tex2D(uSecondary, art);
    float occ = crack.r;
    float protect = 1.0 - 0.88 * occ;
    scene.rgb *= 1.0 - occ * 0.82;
    scene.rgb += float3(1.0, 0.036, 0.054) * crack.g * 2.5 * protect;
    float dynSpec = lerp(0.18, 1.0, saturate(uHotMix));
    scene.rgb += lerp(float3(0.55, 0.012, 0.025), float3(3.30, 2.28, 2.52), uHotMix) * crack.b * dynSpec * protect;
    scene.rgb += float3(0.92, 0.94, 0.98) * crack.a * 0.42;
    float pulse = 0.28 * uPulse;
    scene.r = scene.r / (1.0 + scene.r / (2.35 + pulse + 0.85 * smoothstep(2.70, 4.2, scene.r) + 1.40 * uMelt));
    scene.rgb = lerp(scene.rgb, min(scene.rgb, float3(0.68, 0.68, 0.68)), saturate(uSoften) * 0.30);
    return scene * AudienceMask(uv);
}

float4 PS_ScreenBreak(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float inside = step(0.0, art.x) * step(art.x, 1.0) * step(0.0, art.y) * step(art.y, 1.0);
    float4 color;
    if (uPhase > 0.5)
    {
        float3 vortex = tex2D(uPrimary, uv).rgb;
        float smoke = tex2D(uSecondary, uv + float2(uTime * 0.003, 0.0)).r;
        float alpha = (1.0 - smoothstep(0.68, 1.0, uProgress)) * 0.84;
        color = float4(lerp(vortex, float3(0.75, 0.74, 0.74), smoothstep(0.16, 0.68, uProgress) * smoke) * alpha, alpha);
    }
    else if (uProgress >= uCrimsonStart)
    {
        float frame = min(floor(saturate((uProgress - uCrimsonStart) / (1.0 - uCrimsonStart)) * 6.0), 5.0);
        float2 cell = float2(fmod(frame, 3.0), floor(frame / 3.0));
        float2 atlasUV = (cell + clamp(uv, 0.001, 0.999)) / float2(3.0, 2.0);
        color = float4(tex2D(uPrimary, atlasUV).rgb, 1.0);
    }
    else
    {
        float4 cavity = tex2D(uPrimary, art);
        color = float4(lerp(tex2D(uSecondary, uv).rgb, float3(0.02, 0.002, 0.004), cavity.r), 1.0) * inside;
    }
    return color * AudienceMask(uv);
}

struct ShardVSIn { float4 position : POSITION0; float4 color : COLOR0; };
struct ShardVSOut { float4 position : POSITION0; float4 color : COLOR0; };
ShardVSOut VS_Shard(ShardVSIn input)
{
    ShardVSOut output;
    output.position = mul(input.position, uWorldViewProjection);
    output.color = input.color;
    return output;
}
float4 PS_Shard(ShardVSOut input) : COLOR0 { return input.color; }

float4 PS_BloomH(float2 uv : TEXCOORD0) : COLOR0
{
    float4 value = tex2D(uPrimary, uv) * 0.227027;
    value += (tex2D(uPrimary, uv + float2(uTexelSize.x * 1.384615, 0)) + tex2D(uPrimary, uv - float2(uTexelSize.x * 1.384615, 0))) * 0.316216;
    value += (tex2D(uPrimary, uv + float2(uTexelSize.x * 3.230769, 0)) + tex2D(uPrimary, uv - float2(uTexelSize.x * 3.230769, 0))) * 0.070270;
    value.r = max(value.r - uBloomThreshold / max(uHdrEncodeScale, 0.001), 0);
    return float4(value.r, value.a, 0, 1);
}
float4 PS_BloomV(float2 uv : TEXCOORD0) : COLOR0
{
    float4 value = tex2D(uPrimary, uv) * 0.227027;
    value += (tex2D(uPrimary, uv + float2(0, uTexelSize.y * 1.384615)) + tex2D(uPrimary, uv - float2(0, uTexelSize.y * 1.384615))) * 0.316216;
    value += (tex2D(uPrimary, uv + float2(0, uTexelSize.y * 3.230769)) + tex2D(uPrimary, uv - float2(0, uTexelSize.y * 3.230769))) * 0.070270;
    return value;
}

technique Shard3D { pass P0 { VertexShader = compile vs_3_0 VS_Shard(); PixelShader = compile ps_3_0 PS_Shard(); } }
technique ShardBloomH { pass P0 { PixelShader = compile ps_3_0 PS_BloomH(); } }
technique ShardBloomV { pass P0 { PixelShader = compile ps_3_0 PS_BloomV(); } }
technique RefractAndCavity { pass P0 { PixelShader = compile ps_3_0 PS_RefractAndCavity(); } }
technique TrenchesAndBase { pass P0 { PixelShader = compile ps_3_0 PS_TrenchesAndBase(); } }
technique CompositeShards { pass P0 { PixelShader = compile ps_3_0 PS_CompositeShards(); } }
technique CracksAndFilmic { pass P0 { PixelShader = compile ps_3_0 PS_CracksAndFilmic(); } }
technique ImpactAtlas { pass P0 { PixelShader = compile ps_3_0 PS_ScreenBreak(); } }
technique Aftermath { pass P0 { PixelShader = compile ps_3_0 PS_ScreenBreak(); } }
technique Technique1 { pass P0 { PixelShader = compile ps_3_0 PS_ScreenBreak(); } }
