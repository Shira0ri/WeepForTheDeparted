// ============================================================================
// VoidHorizonPortal.fx
// Dimensional Void Fissure portal shader for VoidHorizon (Charm 15)
// Features polar swirl UV distortion, dark event-horizon core, jagged
// crimson/violet rift rim, and smooth open/close scale-in and collapse.
// Premultiplied alpha output for BlendState.AlphaBlend.
// ps_3_0 / vs_3_0
// ============================================================================

float4x4 transformMatrix;
float uTime;
float uOpen;     // 0..1 opening / collapsing scale factor
float uFade;     // 0..1 overall alpha envelope
float uAspect;   // Y/X elliptical aspect ratio (e.g. 0.78)
float uSeed;     // Per-portal phase seed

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

// Axis-angle rotation for tilted 3D void accretion disk.
float3 RotateVoid(float3 v, float3 axis, float angle)
{
    float s = sin(angle);
    float c = cos(angle);
    return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

float4 PixelShaderFunction(PSInput input) : COLOR0
{
    if (uOpen <= 0.005 || uFade <= 0.005)
        return float4(0, 0, 0, 0);

    // Map UV 0..1 to centered coordinates -1..1, scaled by open/close envelope & elliptical aspect
    float2 p = (input.TexCoords - 0.5) * 2.0;
    p.y /= max(uAspect, 0.25);
    p /= max(uOpen, 0.01);

    float r = length(p);
    float2 dir = p / max(r, 1e-4);
    float theta = atan2(p.y, (abs(p.x) + abs(p.y) < 1e-5) ? 1e-5 : p.x);

    // Polar swirl UV distortion for jagged rift rim & plasma halo
    float swirlAngle = (1.0 - saturate(r)) * 3.4 + uTime * 1.55 + uSeed;
    float s = sin(swirlAngle);
    float c = cos(swirlAngle);
    float2 swirlDir = float2(dir.x * c - dir.y * s, dir.x * s + dir.y * c);

    float2 noiseUV1 = swirlDir * 0.26 + 0.5 + float2(r * 0.45 + uTime * 0.22, uSeed * 0.37);
    float2 noiseUV2 = float2(-swirlDir.y, swirlDir.x) * 0.34 + 0.5 + float2(r * 0.30 - uTime * 0.16, uSeed * 0.71);
    float n1 = tex2D(noiseSamp, noiseUV1).r;
    float n2 = tex2D(noiseSamp, noiseUV2).r;

    if (r > 1.15)
        return float4(0, 0, 0, 0);

    // Jagged dimensional tear boundary
    float harmonic = 0.035 * cos(5.0 * theta + uTime * 1.8 + uSeed * 6.28)
                   + 0.022 * sin(9.0 * theta - uTime * 2.4 + uSeed * 3.14);
    float rimRadius = 0.68 + (n1 - 0.5) * 0.15 + (n2 - 0.5) * 0.09 + harmonic;
    float d = r - rimRadius;

    float inside = 1.0 - smoothstep(-0.045, 0.025, d);
    float depth = saturate(1.0 - r / max(rimRadius, 0.01));

    // 16-step 3D curved-ray raymarching for the interior void singularity & accretion torus
    float3 tiltAxis = float3(1.0, 0.0, 0.0);
    float tilt = 0.38 + 0.10 * sin(uTime * 0.6 + uSeed);
    float3 rp = RotateVoid(float3(p / 0.24, -4.6), tiltAxis, tilt);
    float3 rd = RotateVoid(float3(0.0, 0.0, 1.0), tiltAxis, tilt);
    float jitter = frac(sin(dot(float3(input.TexCoords, uTime), float3(12.9898, 78.233, 51.9852))) * 43758.5453);
    rp += rd * (jitter * 0.35);

    float3 colAbyss = float3(0.018, 0.004, 0.032);
    float3 colVoidViolet = float3(0.68, 0.14, 1.15);
    float3 colCrimson = float3(1.35, 0.09, 0.24);
    float3 colWhiteHot = float3(1.85, 1.32, 1.50);

    float captured = 0.0;
    float3 rayEmission = 0.0;
    [loop] for (int i = 0; i < 16; i++)
    {
        float rr = max(length(rp), 0.001);
        captured = max(captured, 1.0 - smoothstep(0.88, 1.05, rr));
        float3 pull = -rp / rr * min(1.25 / (rr * rr), 0.16) * (1.0 - captured);
        rp += pull + rd * (0.48 * (1.0 - captured));

        float3 q = rp / float3(1.0, 0.24, 1.0);
        float torus = length(float2(length(q.xz) - 1.95, q.y)) - 0.68;
        float dens = saturate(-torus * 1.9) * (1.0 - captured);
        float fil = 0.60 + 0.40 * sin(atan2(q.x, (abs(q.x) + abs(q.z) < 1e-5) ? 1e-5 : q.z) * 5.0 + length(q.xz) * 4.2 - uTime * 2.6 + uSeed);
        rayEmission += lerp(colVoidViolet, colCrimson, saturate(fil * 0.7)) * (dens * fil * 0.13);
    }

    float3 coreCol = (colAbyss * (1.0 - captured * 0.85) + rayEmission) * (0.25 + 0.75 * (1.0 - smoothstep(0.0, 0.65, depth)));
    float aCore = inside * (0.95 - 0.10 * (1.0 - depth));

    // Jagged crimson/violet rift rim & outer plasma halo
    float violetHalo = exp(-(d * d) / (0.075 * 0.075)) * (0.55 + 0.50 * n1);
    float crimsonRim = exp(-abs(d) * (d > 0.0 ? 42.0 : 24.0)) * (0.90 + 0.35 * n2);
    float hotSpark = exp(-abs(d) * 95.0) * saturate(n1 * 1.35);

    float3 rimCol = colVoidViolet * (violetHalo * 0.75)
                  + colCrimson * (crimsonRim * 1.15)
                  + colWhiteHot * (hotSpark * 0.75);

    float openSat = saturate(uOpen);
    float3 finalRgb = coreCol * aCore + rimCol * openSat;
    float finalAlpha = saturate(aCore + (violetHalo * 0.45 + crimsonRim * 0.85 + hotSpark * 0.55) * openSat);

    finalRgb *= uFade;
    finalAlpha *= uFade;

    return float4(finalRgb, finalAlpha) * input.Color;
}

technique Technique1
{
    pass VoidHorizonPortalPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
