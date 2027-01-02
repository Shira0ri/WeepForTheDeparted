// ============================================================================
// ThunderCoreLightning.fx
// Custom procedural chain-lightning & node impact flash shader for A6: Thunder Core
// Tuned to Naught's crimson/void-violet palette.
//
// BoltTech:
//   - Dual-frequency jagged trunk pinned cleanly at BOTH endpoints (v = 0 source -> v = 1 target)
//   - Segmented side branches tapered near endpoints so short & long arcs stay crisp
//   - Electric bloom + high-frequency flicker + 3-tier crimson/violet/white-hot palette
//   - Smooth flash -> main discharge -> afterglow fade curve driven by uAge (0..1)
//
// NodeFlashTech:
//   - Compact un-flattened circular electric core flash on impacted target nodes
//
// Premultiplied alpha output for BlendState.AlphaBlend (works inside & outside Nihility Domain)
// vs_3_0 / ps_3_0
// ============================================================================

float4x4 transformMatrix;
float uTime;        // seconds (flicker)
float uSeed;        // per-arc random seed (0..1)
float uAge;         // 0..1 normalized lifetime progress
float uJitter;      // trunk displacement amplitude in UV space
float uBranch;      // 0..1 side branch intensity
float uOpacity;     // overall opacity

float3 uColHot;     // white-hot overexposed core
float3 uColCrimson; // Naught crimson body
float3 uColViolet;  // void-violet electric bloom & afterglow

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

// Jagged trunk offset along arc coordinate v (0 = source node, 1 = target node)
float TrunkOffset(float v)
{
    float n1 = tex2D(noiseSamp, float2(v * 2.6 + uSeed * 1.7, 0.17 + uSeed * 0.5)).r - 0.5;
    float n2 = tex2D(noiseSamp, float2(v * 7.2 - uSeed * 0.9, 0.63 + uSeed * 0.3)).r - 0.5;
    // Pin both endpoints (v = 0 and v = 1) cleanly onto their node centers (guard pow(0, y) NaN on FNA/GLSL)
    float endSin = saturate(sin(v * 3.14159265));
    float endPin = pow(max(endSin, 1e-4), 0.72) * saturate(endSin * 1000.0);
    return (n1 * 0.65 + n2 * 0.35) * uJitter * endPin;
}

float4 BoltPS(PSInput input) : COLOR0
{
    float u = input.TexCoords.x;
    float v = saturate(input.TexCoords.y);
    float x = (u - 0.5) * 2.0;

    // Three-stage lifecycle: arc flash -> main discharge -> void-violet/crimson afterglow
    float flash = 1.0 - smoothstep(0.0, 0.16, uAge);
    float decay = smoothstep(0.42, 1.0, uAge);
    float live = 1.0 - decay;

    // High-frequency electric flicker during active discharge
    float flicker = 0.86 + 0.14 * sin(uTime * 54.0 + uSeed * 37.0 + v * 11.0);

    float trunk = TrunkOffset(v);
    float d = abs(x - trunk);

    // Core & body tighten during main discharge, bloom slightly in afterglow
    float halfWidth = lerp(0.28, 0.08, smoothstep(0.0, 0.32, uAge)) + flash * 0.28 + decay * 0.05;
    float core = saturate(1.0 - d / max(halfWidth * 0.34, 1e-4));
    float body = saturate(1.0 - d / max(halfWidth, 1e-4));
    float bloom = exp(-(d * d) / max(halfWidth * halfWidth * 2.4, 1e-4)) * 0.65;

    // Jagged side branches shooting off the main trunk (tapered near both endpoints)
    float branch = 0.0;
    if (uBranch > 0.001)
    {
        float branchEnv = saturate(sin(v * 3.14159265) * 1.45);
        [unroll]
        for (int i = 0; i < 3; i++)
        {
            float fi = (float)i;
            float freq = 3.0 + fi * 1.15;
            float seg = frac(v * freq + uSeed * 3.1 + fi * 0.37);
            float pick = tex2D(noiseSamp, float2(floor(v * freq) * 0.23 + uSeed, 0.38 + fi * 0.21)).r;
            // Branchless mask avoids varying continue before tex2D in subsequent unrolled iterations.
            float active = step(0.50, pick);

            float dir = (frac(pick * 13.37 + fi * 0.5) > 0.5) ? 1.0 : -1.0;
            float grow = saturate(uAge / 0.26) * (1.0 - decay);
            float reach = dir * (pick - 0.48) * 1.75 * grow * branchEnv;
            float bx = trunk + reach * seg;
            float bw = 0.045 * (1.0 - seg) + 0.007;
            branch += saturate(1.0 - abs(x - bx) / max(bw, 1e-4)) * (1.0 - seg) * uBranch * active * branchEnv;
        }
        branch = saturate(branch);
    }

    // Both endpoints remain anchored with zero sky fade
    float alpha = saturate((body * body + core + bloom + branch * 0.90) * flicker);
    if (alpha <= 0.004)
        return float4(0, 0, 0, 0);

    // Naught palette: void-violet outer bloom -> crimson discharge -> white-hot core
    float3 col = uColViolet;
    col = lerp(col, uColCrimson, saturate(body * 1.25 + branch * 0.55));
    col = lerp(col, uColHot, saturate(core * 1.45 + flash * 0.85));
    // Afterglow cools into void-violet & deep crimson
    col = lerp(col, lerp(uColCrimson, uColViolet, 0.55), decay * 0.72);

    alpha *= uOpacity * saturate(live * 0.88 + flash * 0.90 + 0.08) * input.Color.a;
    return float4(col * alpha, alpha);
}

// Compact circular electric core micro-flash at impacted target nodes
float4 NodeFlashPS(PSInput input) : COLOR0
{
    float2 p = (input.TexCoords - 0.5) * 2.0;
    float r = length(p);
    if (r > 1.0)
        return float4(0, 0, 0, 0);

    float noise = tex2D(noiseSamp, input.TexCoords * 2.2 + float2(uSeed, uTime * 0.45)).r;
    float core = saturate(1.0 - r * (0.94 + 0.18 * noise));

    float flash = 1.0 - smoothstep(0.0, 0.24, uAge);
    float decay = smoothstep(0.30, 1.0, uAge);

    float3 col = lerp(uColViolet, uColCrimson, saturate(core * 1.15));
    col = lerp(col, uColHot, saturate(pow(max(core, 1e-4), 3.2) * (1.0 - decay) + flash * 0.72));

    float alpha = pow(max(core, 1e-4), 2.4) * uOpacity * (1.0 - decay * 0.90) * input.Color.a;
    return float4(col * alpha, alpha);
}

technique BoltTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 BoltPS();
    }
}

technique NodeFlashTech
{
    pass P0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 NodeFlashPS();
    }
}
