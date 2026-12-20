sampler2D uPrimary : register(s0);
sampler2D uSecondary : register(s1);
sampler2D uMask : register(s2);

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

float4 PS_ScreenBreak(float2 uv : TEXCOORD0) : COLOR0
{
    float aspect = uScreenSize.x / max(uScreenSize.y, 1.0);
    float2 delta = uv - uSplitLine.xy;
    delta.x *= aspect;
    float2 dir = uSplitLine.zw;
    float2 local = float2(dot(delta, dir), dot(delta, float2(-dir.y, dir.x)));
    float2 artUV = float2(local.x / aspect, local.y) + 0.5;
    float inside = step(0.0, artUV.x) * step(artUV.x, 1.0)
                 * step(0.0, artUV.y) * step(artUV.y, 1.0);
    float2 audienceDelta = uv - uAudienceCenter;
    audienceDelta.x *= aspect;
    float audience = lerp(1.0, 1.0 - smoothstep(uAudienceRadius - 2.0 / max(uScreenSize.y, 1.0),
        uAudienceRadius, length(audienceDelta)), saturate(uAudienceActive));

    float4 color;
    if (uPhase > 0.5)
    {
        float3 vortex = tex2D(uPrimary, uv).rgb;
        float smoke = tex2D(uSecondary, uv + float2(uTime * 0.003, 0.0)).r;
        float3 haze = lerp(float3(0.722, 0.710, 0.710), float3(0.769, 0.769, 0.769), smoke);
        float fog = smoothstep(0.16, 0.68, uProgress);
        float alpha = (1.0 - smoothstep(0.68, 1.0, uProgress)) * 0.84;
        color = float4(lerp(vortex, haze, fog) * alpha, alpha);
    }
    else if (uProgress >= uCrimsonStart)
    {
        float frame = min(floor(saturate((uProgress - uCrimsonStart) / (1.0 - uCrimsonStart)) * 6.0), 5.0);
        float2 cell = float2(fmod(frame, 3.0), floor(frame / 3.0));
        float2 pad = float2(0.5 / 512.0, 0.5 / 512.0);
        float2 atlasUV = (cell + clamp(uv, pad, 1.0 - pad)) / float2(3.0, 2.0);
        float3 impact = tex2D(uPrimary, atlasUV).rgb;
        impact = lerp(impact, lerp(0.5, impact, 0.68), saturate(uSoften));
        float alpha = lerp(1.0, 0.70, saturate(uSoften));
        color = float4(impact * alpha, alpha);
    }
    else
    {
        float4 seam = tex2D(uPrimary, artUV);
        float4 crater = tex2D(uSecondary, artUV);
        float4 reveal = tex2D(uMask, artUV);
        float growth = smoothstep(-0.08, 0.08, uBreakParams.y * 2.0 - length(local));
        float craterMix = uBreakParams.y * growth;
        seam.rgb *= seam.a;
        crater.rgb *= crater.a;
        seam *= uBreakParams.x * (1.0 - reveal.g * craterMix);
        crater *= craterMix;
        color = (crater + seam * (1.0 - crater.a)) * inside;
    }
    return color * audience;
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_ScreenBreak();
    }
}
