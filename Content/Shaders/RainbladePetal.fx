// RainbladePetal.fx — Crimson Knot petal dissolve & rim-preserving burn shader (ps_3_0 / FNA)
//
// Dissipation behavior:
//   - Petals remain intact during the 0..16t burst (uBurnFade = 0, uErodeFront = 0.18).
//   - Starting at 16t, a live outward-scrolling anisotropic ink-tear noise field erodes
//     each petal from root (u=0) toward the clockwise-hooked flame tip (u=1).
//   - Center-before-rim hollowing lets outer rims and lotus cheeks linger slightly longer
//     than the softer center vein while per-petal stagger/seed offsets shred all 5 petals
//     organically out of phase.
//   - Body pass outputs premultiplied alpha (BlendState.AlphaBlend).
//   - Glow pass outputs unpremultiplied RGB + final alpha (FNA BlendState.Additive uses SrcAlpha),
//     sharing the EXACT same erosion coverage so halo and body never separate.
//   - 100% branchless ps_3_0 for FNA3D / MojoShader safety.

sampler2D uImage0 : register(s0);
sampler2D uNoise  : register(s1);

float uPlasma;       // Brief impact flash (0..1) on early slash burst
float uErodeFront;   // Root-to-tip dissolve front (0.18 open .. 0.44 halfway .. 1.04 gone)
float uBurnFade;     // Ramp 0..1 over 16..18t so the tear edge appears cleanly with zero snap
float uTime;         // Flower-local elapsed time (seconds) driving live outward ink scroll
float uGlowPass;     // 0 = premultiplied body pass, 1 = additive rim/halo glow pass
float uPetalOffset;  // Per-petal erosion phase stagger (-0.055 .. +0.060)
float uPetalSeed;    // Per-petal noise UV offset so the 5 petals shred uniquely

// Atlas layout constants matching Tools/generate_rainblade_petal.py (256x210 per row, 3 rows).
static const float kRootU = 13.0 / 256.0;
static const float kSpanU = 233.0 / 256.0;
static const float kAspectLOverH = 233.0 / 210.0;
static const float kInvHalfWidthNorm = 210.0 / (233.0 * 0.30);

float4 PetalPS(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    // Normalize atlas row coordinates: p.x in [0,1], p.y in [0,1] per petal row.
    float2 p = float2(uv.x, frac(uv.y * 3.0));
    float u = saturate((p.x - kRootU) / kSpanU);

    // Follow the petal's clockwise-hooked cubic spine so center-before-rim bias stays aligned.
    float spineP = 0.5 + kAspectLOverH * 0.175 * pow(max(u, 0.0001), 2.4);
    float v = (p.y - spineP) * kInvHalfWidthNorm;
    float vNorm = p.y - 0.5;

    // Distinct per-petal noise seed offset + outward (+u) scrolling anisotropic FBM ink tear.
    float2 seedUv = float2(uPetalSeed * 1.37, uPetalSeed * 2.13);
    float n1 = tex2D(uNoise, float2(u * 0.85 - uTime * 0.34, vNorm * 1.90) + seedUv).r;
    float n2 = tex2D(uNoise, float2(u * 1.90 - uTime * 0.50, vNorm * 4.20) + seedUv * 1.73).r;
    float wispN = tex2D(uNoise, float2(u * 3.10 - uTime * 0.62, vNorm * 6.50) + seedUv * 2.41).r;
    float fbm = ((n1 * 0.65 + n2 * 0.35) - 0.5) * 2.0;
    float wisps = (wispN - 0.5) * 2.0;

    // Center vein erodes slightly ahead of outer lotus flanks/rims so silhouette shreds gracefully.
    float vCenter = v / 0.35;
    float edgeBias = 0.055 * exp(-(vCenter * vCenter)) - 0.055 * smoothstep(0.32, 0.72, abs(v));

    // Shared organic erosion coverage (identical across body and glow passes).
    float localFront = uErodeFront + uPetalOffset + 0.19 * fbm + 0.08 * wisps + edgeBias;
    float erodeRaw = smoothstep(localFront - 0.038, localFront + 0.058, u);
    float erode = 1.0 - uBurnFade * (1.0 - erodeRaw);

    // Blazing crimson-rose burn ribbon riding right along the receding root tear front.
    float dFront = (u - localFront) / 0.038;
    float burn = exp(-(dFront * dFront)) * uBurnFade * (0.65 + 0.55 * max(fbm, 0.0));

    // Uploaded mod PNG/.rawimg texels carry straight RGB; vertex color (Color.White * alpha) is premultiplied.
    float4 raw = tex2D(uImage0, uv);
    float outAlpha = raw.a * color.a;

    // Body pass (BlendState.AlphaBlend = One, InvSrcAlpha): premultiply straight texel RGB by raw.a once.
    float3 bodyRgb = raw.rgb * color.rgb * raw.a + float3(0.78, 0.24, 0.30) * (burn * outAlpha);
    bodyRgb = lerp(bodyRgb, float3(1.0, 0.56, 0.60) * outAlpha, saturate(uPlasma) * 0.32);
    float4 bodyOut = float4(saturate(bodyRgb) * erode, outAlpha * erode);

    // Glow pass (SrcAlpha, One additive): keep straight RGB straight so hardware applies outAlpha * erode once.
    float3 glowRgb = saturate(raw.rgb + float3(0.30, 0.30, 0.32) * burn);
    float4 glowOut = float4(glowRgb, outAlpha * erode);

    return lerp(bodyOut, glowOut, uGlowPass);
}

technique RainbladePetal
{
    pass P0
    {
        PixelShader = compile ps_3_0 PetalPS();
    }
}
