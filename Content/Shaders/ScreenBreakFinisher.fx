sampler2D uPrimary : register(s0);
sampler2D uSecondary : register(s1);
sampler2D uMask : register(s2);
sampler2D uFourth : register(s3);

float2 uFocal;
float2 uScreenSize;
float4 uSplitLine;
float4 uBreakParams;
float uCrimsonStart;
float uCraterStart;
float uProgress;
float uTime;
float uSoften;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uHotMix;
float uMelt;
float uPulse;
float uSnap1Advance;
float uPhase6;
float uTension;
float uHdrEncodeScale;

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

float InBounds(float2 art)
{
    return step(0.0, art.x) * step(art.x, 1.0) * step(0.0, art.y) * step(art.y, 1.0);
}

float3 EvalDynRimSpec(float hot)
{
    return float3(1.45 + 3.05 * hot, 0.045 + 3.35 * pow(hot, 1.35), 0.065 + 3.60 * pow(hot, 1.35));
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
    float4 inner = tex2D(uSecondary, art) * InBounds(art);
    float4 warp = tex2D(uMask, art) * InBounds(art);
    float4 shade = tex2D(uFourth, art) * InBounds(art);
    float paneEnv = InBounds(art) * step(uCraterStart, uProgress) * smoothstep(12.562, 12.665, uTime) * (1.0 - 0.85 * 0.82 * uMelt);
    float2 refUV = saturate(uv + (inner.rg - 0.5) * float2(48.0 / uScreenSize.x, 48.0 / uScreenSize.y) * paneEnv);
    float4 scene = tex2D(uPrimary, refUV);
    float luma = dot(scene.rgb, float3(0.299, 0.587, 0.114));
    float ringProtect = 1.0 - 0.72 * smoothstep(0.75, 1.15, luma);
    float pane = smoothstep(0.02, 0.15, inner.a) * paneEnv;
    float sheen = inner.b * 0.30 * ringProtect;
    scene.rgb = lerp(scene.rgb, scene.rgb * (1.0 - inner.a * 0.35 * ringProtect) + float3(0.92, 0.94, 0.98) * sheen, pane);
    float plate = shade.a * smoothstep(12.562, 12.72, uTime) * (1.0 - 0.82 * uMelt);
    float delay = saturate((uTime - 12.562 - warp.b * 0.24) / 0.52);
    plate *= 1.0 - (1.0 - delay) * (1.0 - delay);
    float2 warped = saturate(uv + (warp.rg - 0.5) * 96.0 / uScreenSize);
    float3 reflected = tex2D(uPrimary, warped).rgb;
    float gradient = saturate(shade.r * 2.0 - 1.0);
    float3 charcoal = lerp(float3(0.025, 0.022, 0.026), float3(0.115, 0.12, 0.14), gradient);
    float lower = smoothstep(0.40, 0.54, art.y);
    float category = floor(warp.a * 6.0 + 0.5);
    float silver = (category == 3.0 ? 1.0 : 0.0) * lower;
    float tilt_ang = (shade.g * 2.0 - 1.0) * 3.14159265;
    float red_catch = shade.b;
    float specSweep = exp(-(((tilt_ang + 0.25 - 0.3 * sin(uTime * 2.0)) / 0.34) * ((tilt_ang + 0.25 - 0.3 * sin(uTime * 2.0)) / 0.34)));
    float3 slab = reflected * lerp(0.48, 0.76, lower) + charcoal;
    slab += float3(0.93, 0.95, 0.98) * silver * (0.08 + 0.18 * specSweep * uTension);
    float flash0 = exp(-0.5 * (((uTime - 12.73) / 0.14) * ((uTime - 12.73) / 0.14)));
    float flash1 = exp(-0.5 * (((uTime - 12.83) / 0.10) * ((uTime - 12.83) / 0.10)));
    float flash2 = exp(-0.5 * (((uTime - 13.16) / 0.15) * ((uTime - 13.16) / 0.15)));
    float flash = (category == 4.0 ? 0.32 * flash0 : 0.0) + (category == 5.0 ? 0.42 * flash1 : 0.0) + (category == 6.0 ? 0.49 * flash2 : 0.0);
    slab += float3(1.0, 0.95, 0.97) * flash + float3(1.0, 0.04, 0.06) * red_catch * plate * 0.22;
    float slabProtect = 1.0 - 0.75 * smoothstep(0.78, 1.12, luma);
    scene.rgb = lerp(scene.rgb, slab, plate * slabProtect);
    return float4(scene.rgb, 1.0);
}

float4 PS_TrenchesAndBase(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 cavity = tex2D(uSecondary, art) * InBounds(art) * step(uCraterStart, uProgress);
    float4 emit = tex2D(uMask, art) * InBounds(art);
    float4 trench = tex2D(uFourth, art) * InBounds(art);
    float4 scene = tex2D(uPrimary, uv);
    bool preSnap2 = uProgress < uCraterStart;
    float2 emission = emit.rg * 4.0;
    float stress = emit.b * 2.5;
    float arrival = saturate(-0.35 + 2.35 * trench.b);
    float reveal = 1.0 - smoothstep(uSnap1Advance - 0.14, uSnap1Advance + 0.16, arrival);
    if (preSnap2)
    {
        float seed = smoothstep(0.0, 0.4, uSnap1Advance);
        float snap = smoothstep(0.8, 1.0, uSnap1Advance);
        float occ = lerp(trench.a * seed, trench.r * reveal, snap);
        scene.rgb = lerp(scene.rgb, float3(0.020, 0.002, 0.004), saturate(occ));
        scene.rgb += lerp(float3(1.0, 0.036, 0.054) * stress * seed * 0.72,
            float3(emission.r, emission.g, emission.g) * reveal, snap);
        return scene;
    }
    float snap1 = 1.0;
    float2 d = art - float2(0.5, 0.5);
    float radial = length(d);
    float surge = InBounds(art) * uPhase6 * (1.0 - smoothstep(0.12, 0.42, abs(radial - 0.39)));
    float fault_occ = preSnap2 ? 0.0 : emit.a;
    float trench_alpha = preSnap2 ? 0.0 : trench.r;
    float r_front = preSnap2 ? 0.0 : trench.a * 3.2;
    float occ = saturate(cavity.r * (1.0 - 0.80 * uMelt) + fault_occ * snap1 * 0.65);
    scene.rgb = lerp(scene.rgb, float3(0.020, 0.002, 0.004), occ);
    float ruby = cavity.g * 2.0 * (0.42 + 0.22 * uPulse + 0.16 * surge) * (1.0 - 0.35 * uMelt);
    scene.rgb += float3(1.35, 0.042, 0.060) * ruby;
    float stub = saturate((uTime - 12.562) / (12.575 - 12.562));
    float crackAdvance = saturate((uTime - 12.575) / (12.665 - 12.575));
    float front = uTime < 12.575 ? 1.06 + 0.16 * stub : 1.22 + 1.72 * (1.0 - pow(1.0 - crackAdvance, 2.4));
    float opacity = uTime < 12.575 ? 0.68 + 0.20 * stub : 0.88 + 0.12 * smoothstep(12.575, 12.615, uTime);
    float radialFront = (1.0 - smoothstep(front - 0.14, front + 0.04, r_front)) * opacity * (1.0 - 0.18 * uMelt);
    float trenchMask = preSnap2 ? 0.0 : trench_alpha * radialFront;
    scene.rgb *= 1.0 - trenchMask * 0.88;
    float lips = (preSnap2 ? 0.0 : trench.g * radialFront) * 1.65 * (0.42 + 0.16 * uPulse + 0.28 * surge);
    scene.rgb += float3(1.0, 0.036, 0.054) * lips;
    scene.rgb += float3(0.92, 0.94, 0.98) * (preSnap2 ? emission.g : trench.b) * (0.22 + 0.42 * uTension);
    scene.rgb += float3(1.0, 0.04, 0.06) * surge * 0.26;
    return scene;
}

float4 PS_CompositeShards(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 scene = tex2D(uPrimary, uv);
    float4 encoded = tex2D(uSecondary, art) * InBounds(art);
    float4 bloom = tex2D(uMask, art) * InBounds(art);
    float4 cavity = tex2D(uFourth, art) * InBounds(art);
    float3 shard = encoded.rgb * uHdrEncodeScale;
    float obsidianProtect = 1.0 - 0.85 * cavity.r;
    float melt = saturate(uMelt);
    float shardAlpha = saturate(encoded.a);
    float3 shardMelted = lerp(shard, float3(1.55, 0.28, 0.31), melt);
    scene.rgb = lerp(scene.rgb, shardMelted, shardAlpha);
    scene.rgb += float3(1.0, 0.036, 0.054) * bloom.r * uHdrEncodeScale * obsidianProtect;
    scene.rgb += float3(0.92, 0.94, 0.98) * bloom.g * 0.45;
    float hot = saturate(uHotMix);
    float3 dynRimCore = float3(1.10 + 0.55 * hot, 0.032 + 0.095 * pow(hot, 1.4), 0.048 + 0.125 * pow(hot, 1.4));
    float3 dynRimSpec = EvalDynRimSpec(hot);
    scene.rgb += dynRimCore * cavity.b * 2.0 * (0.42 + 0.58 * hot) + dynRimSpec * cavity.a * hot;
    return scene;
}

float4 PS_CracksAndFilmic(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 origScene = tex2D(uPrimary, uv);
    float4 scene = origScene;
    float4 crack = tex2D(uSecondary, art) * InBounds(art) * step(uCraterStart, uProgress);
    float occ = crack.r;
    float protect = 1.0 - 0.88 * occ;
    scene.rgb *= 1.0 - occ * 0.82;
    scene.rgb += float3(1.0, 0.036, 0.054) * crack.g * 2.5 * protect;
    float dynSpec = lerp(0.18, 1.0, saturate(uHotMix));
    float hot = saturate(uHotMix);
    float3 dynRimSpec = EvalDynRimSpec(hot);
    scene.rgb += dynRimSpec * crack.b * dynSpec * protect;
    scene.rgb += float3(0.92, 0.94, 0.98) * crack.a;
    float pulse = 0.28 * uPulse;
    float redExcess = max(scene.r - 1.0, 0.0);
    scene.r = min(scene.r, 1.0) + redExcess / (1.0 + redExcess / (2.35 + pulse + 0.85 * smoothstep(2.70, 4.2, scene.r) + 1.40 * uMelt));
    scene.rgb = lerp(scene.rgb, min(scene.rgb, float3(0.68, 0.68, 0.68)), saturate(uSoften) * 0.30);
    float3 audienceScene = uAudienceActive > 0.5
        ? lerp(tex2D(uMask, uv).rgb, scene.rgb, AudienceMask(uv))
        : scene.rgb;
    return float4(audienceScene, 1.0);
}

float4 FinishOverlay(float4 color, float2 uv)
{
    color.rgb = lerp(color.rgb, min(color.rgb, 0.68 * color.a), saturate(uSoften) * 0.30);
    return color * AudienceMask(uv);
}

float4 PS_Aftermath(float2 uv : TEXCOORD0) : COLOR0
{
    float3 vortex = tex2D(uPrimary, uv).rgb;
    float smoke = tex2D(uSecondary, uv + float2(uTime * 0.003, 0.0)).r;
    float alpha = (1.0 - smoothstep(0.68, 1.0, uProgress)) * 0.84;
    return FinishOverlay(float4(lerp(vortex, float3(0.75, 0.74, 0.74), smoothstep(0.16, 0.68, uProgress) * smoke) * alpha, alpha), uv);
}

float4 PS_ImpactAtlas(float2 uv : TEXCOORD0) : COLOR0
{
    float frame = min(floor(saturate((uProgress - uCrimsonStart) / (1.0 - uCrimsonStart)) * 6.0), 5.0);
    float2 cell = float2(fmod(frame, 3.0), floor(frame / 3.0));
    float2 atlasUV = (cell + clamp(uv, 0.001, 0.999)) / float2(3.0, 2.0);
    return FinishOverlay(float4(tex2D(uPrimary, atlasUV).rgb, 1.0), uv);
}

float4 PS_Fallback(float2 uv : TEXCOORD0) : COLOR0
{
    float2 art = ScreenUV(uv);
    float4 cavity = tex2D(uPrimary, art) * InBounds(art);
    float4 crack = tex2D(uSecondary, art) * InBounds(art);
    float alpha = saturate(max(cavity.r, crack.r));
    float3 rgb = lerp(crack.rgb, float3(0.02, 0.002, 0.004), cavity.r);
    return FinishOverlay(float4(rgb * alpha, alpha), uv);
}

technique RefractAndCavity { pass P0 { PixelShader = compile ps_3_0 PS_RefractAndCavity(); } }
technique TrenchesAndBase { pass P0 { PixelShader = compile ps_3_0 PS_TrenchesAndBase(); } }
technique CompositeShards { pass P0 { PixelShader = compile ps_3_0 PS_CompositeShards(); } }
technique CracksAndFilmic { pass P0 { PixelShader = compile ps_3_0 PS_CracksAndFilmic(); } }
technique ImpactAtlas { pass P0 { PixelShader = compile ps_3_0 PS_ImpactAtlas(); } }
technique Aftermath { pass P0 { PixelShader = compile ps_3_0 PS_Aftermath(); } }
technique Technique1 { pass P0 { PixelShader = compile ps_3_0 PS_Fallback(); } }
