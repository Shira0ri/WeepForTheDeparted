sampler2D Source : register(s0);

float2 uResolution;
float uTime;
float uSurfaceY;
float uOpacity;
float uFade;
float uRipple;
float uFrequency;
float uSpeed;
float uEdgeFade;
float uPurpleResonance;
float2 uResWaveCenter;
float uResWaveRadius;
float uResWaveActive;
float uAudienceActive;
float2 uAudienceCenter;
float uAudienceRadius;
float uRippleActive;
float2 uRippleCenter;
float uRippleRadius;
float uCinematicLight;
float2 uLightCenter;

float DistanceInScreenHeights(float2 a, float2 b)
{
    float2 delta = a - b;
    delta.x *= uResolution.x / uResolution.y;
    return length(delta);
}

float4 WaterReflection(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float depth = uv.y - uSurfaceY;
    if (depth < 0.0)
        return 0;

    // Mirror only the isolated visible source, not the terrain or this water pass.
    // Ripple displacement grows with depth so the contact silhouette stays readable.
    float phase = depth * uFrequency - uTime * uSpeed;
    float ripple = sin(phase) + sin(phase * 1.73 + uv.x * 31.0) * 0.35;
    float2 sourceUV = float2(uv.x + ripple * uRipple * depth, uSurfaceY - depth);
    float2 edge = min(sourceUV, 1.0 - sourceUV);
    float coverage = saturate(min(edge.x, edge.y) / uEdgeFade);
    float attenuation = exp(-depth / uFade) * (1.0 - saturate(depth));
    float breakup = lerp(1.0, 0.55 + 0.45 * sin(phase * 2.3), saturate(depth * 2.0));
    float4 reflected = tex2D(Source, saturate(sourceUV));
    reflected *= coverage * attenuation * breakup;

    // Cinematic rectangles are never captured. Their intensity instead produces
    // a narrow light spill on the water around the local player's contact line.
    float2 lightDelta = uv - uLightCenter;
    lightDelta.x *= uResolution.x / uResolution.y;
    float spill = exp(-abs(lightDelta.x) * 8.0 - depth * 18.0) * uCinematicLight;
    reflected.rgb += float3(1.0, 0.91, 0.95) * spill;

    float resonance = uPurpleResonance;
    if (uResWaveActive > 0.5)
    {
        float distance = DistanceInScreenHeights(uv, uResWaveCenter);
        resonance *= (1.0 - smoothstep(uResWaveRadius - 0.025, uResWaveRadius + 0.045, distance))
                   * smoothstep(0.0, 0.08, uResWaveRadius);
    }
    float luminance = dot(reflected.rgb, float3(0.299, 0.587, 0.114));
    float3 violet = luminance * float3(0.90, 0.38, 1.32);
    reflected.rgb = lerp(reflected.rgb, violet, saturate(resonance));

    float mask = uOpacity;
    if (uRippleActive > 0.5)
        mask *= 1.0 - smoothstep(uRippleRadius - 0.02, uRippleRadius + 0.04,
                                DistanceInScreenHeights(uv, uRippleCenter));
    if (uAudienceActive > 0.5)
        mask *= 1.0 - smoothstep(uAudienceRadius - 2.0 / uResolution.y, uAudienceRadius,
                                DistanceInScreenHeights(uv, uAudienceCenter));

    // Keep premultiplied alpha, including zero-alpha additive Naught glows.
    return reflected * mask * color;
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 WaterReflection();
    }
}
