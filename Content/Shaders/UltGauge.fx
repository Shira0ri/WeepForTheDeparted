// =============================================================================
// UltGauge.fx — Acheron 9-Petal Radial Ultimate Gauge Shader (ps_3_0 / FNA)
// =============================================================================
// Four techniques:
//   1. PetalFlash  : Additive stack-gain flash sweep across a single petal.
//                    s0 = Petal_Mask.png (R=outer aura, G=radial 0..1, B=inner rim).
//   2. ReadyEnergy : Animated scrolling noise energy clipped strictly inside
//                    all 9 petals (violet at 9/9 Ready; crimson in Ult).
//                    s0 = Ring_FullMask.png, s1 = Core_Noise.png (LinearWrap).
//   3. VortexCore  : Polar inward-swirling Nihility singularity with glowing rim
//                    (violet normally; accelerated crimson when Domain/Ult open).
//                    s0 = Core_Noise.png (LinearWrap).
//   4. DomainArc   : High-contrast inner vortex rim duration arc drawn above
//                    petals and below the center emblem (dark obsidian groove +
//                    clockwise-depleting crimson-rose arc + hot leading bead).
//                    s0 = MagicPixel (procedural radial SDF).
// =============================================================================

sampler2D uImage0 : register(s0);
sampler2D uNoiseTex : register(s1);

float uTime;
float uProgress;      // 0..1 sweep progress for PetalFlash
float uIntensity;     // Overall brightness / crossfade weight
float uSwirlSpeed;    // Angular swirl rate for VortexCore
float3 uTintColor;    // Primary color (flash tint / energy tint / vortex mid)
float3 uHotColor;     // Secondary hot highlight / vortex rim color

static const float TWO_PI = 6.2831853;

// -----------------------------------------------------------------------------
// Technique 1: PetalFlash
// Sweeps a bright premultiplied-additive wave from petal base (G=0) to tip (G=1),
// emphasizing the sharp inner rim (B) and outer aura halo (R).
// Drawn with ChrysosRenderState.PremultipliedAdditive (One, One) so energy is
// never squared by SourceAlpha.
// -----------------------------------------------------------------------------
float4 PS_PetalFlash(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 mask = tex2D(uImage0, coords);
    float outerAura = mask.r;
    float radial = mask.g;
    float innerRim = mask.b;

    // Early out outside both aura and petal interior
    if (outerAura + innerRim <= 0.002)
        return float4(0, 0, 0, 0);

    // Envelope: fast pop-in (0..0.15), smooth tail fade (0.25..1.0)
    float env = smoothstep(0.0, 0.14, uProgress) * (1.0 - smoothstep(0.22, 1.0, uProgress));

    // Radial sweep band travelling from base (-0.15) past tip (1.15)
    float sweepCenter = lerp(-0.15, 1.15, uProgress);
    float band = exp(-(((radial - sweepCenter) / 0.24) * ((radial - sweepCenter) / 0.24)));

    // Combine sharp rim ignition + soft outer bloom + interior sweep flash
    float rimGlow = innerRim * (0.65 + 1.35 * band);
    float auraGlow = outerAura * (0.45 + 0.85 * band);
    float energy = (rimGlow * 1.35 + auraGlow * 0.75) * env * uIntensity;

    float3 col = lerp(uTintColor, uHotColor, saturate(innerRim * 0.8 + band * 0.5));
    float3 finalRgb = col * energy * sampleColor.rgb * sampleColor.a;
    return float4(finalRgb, 0.0);
}

// -----------------------------------------------------------------------------
// Technique 2: ReadyEnergy
// Clips dual-layer scrolling/polar noise strictly inside Ring_FullMask (s0).
// Drawn with ChrysosRenderState.PremultipliedAdditive (One, One) so violet (Ready)
// or crimson (Ult) energy flows cleanly without SourceAlpha alpha-squaring.
// -----------------------------------------------------------------------------
float4 PS_ReadyEnergy(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float silhouette = tex2D(uImage0, coords).r;
    float2 delta = coords - 0.5;
    float dist = length(delta);
    float angle = (dot(delta, delta) > 1e-10 ? atan2(delta.y, delta.x) : 0.0) / TWO_PI + 0.5;

    // Layer A: outward-flowing radial filaments (sampled outside early-out for ps_3_0 derivative safety).
    float2 uvA = float2(angle * 3.0 + uTime * 0.18, dist * 2.2 - uTime * 0.65);
    float nA = tex2D(uNoiseTex, uvA).r;

    // Layer B: counter-drifting fine energy veins
    float2 uvB = float2(coords.x * 2.1 - uTime * 0.22, coords.y * 2.1 + uTime * 0.31);
    float nB = tex2D(uNoiseTex, uvB).r;

    if (silhouette <= 0.004)
        return float4(0, 0, 0, 0);

    // Combine into high-contrast energy ribbons, brighter near the inner ring
    float ribbons = saturate((nA * 0.62 + nB * 0.58 - 0.28) * 1.9);
    float radialBoost = lerp(1.25, 0.55, saturate((dist - 0.14) / 0.34));
    float pulse = 0.84 + 0.16 * sin(uTime * 4.2 - dist * 10.0);

    float energy = silhouette * ribbons * radialBoost * pulse * uIntensity;
    float3 col = lerp(uTintColor, uHotColor, saturate(ribbons * 0.85));

    float3 finalRgb = col * energy * sampleColor.rgb * sampleColor.a;
    return float4(finalRgb, 0.0);
}

// -----------------------------------------------------------------------------
// Technique 3: VortexCore
// Converts UVs to polar coordinates around (0.5, 0.5), swirls Core_Noise (s0)
// inward toward a dark Nihility singularity, and frames it with a glowing rim.
// -----------------------------------------------------------------------------
float4 PS_VortexCore(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float2 delta = coords - 0.5;
    float dist = length(delta);

    // Circular outer mask (leaves small 0.02 AA pad inside quad edge)
    float outerAlpha = 1.0 - smoothstep(0.455, 0.495, dist);
    float angle = dot(delta, delta) > 1e-10 ? atan2(delta.y, delta.x) : 0.0;
    float normAngle = angle / TWO_PI + 0.5;

    // Logarithmic/spiral twist pulling filaments inward toward the event horizon
    float twist = dist * 5.2;
    float2 swirlUv1 = float2(
        normAngle * 2.0 + twist / TWO_PI - uTime * uSwirlSpeed * 0.16,
        dist * 1.6 + uTime * uSwirlSpeed * 0.26
    );
    float2 swirlUv2 = float2(
        normAngle * 3.0 - twist * 0.65 / TWO_PI - uTime * uSwirlSpeed * 0.24,
        dist * 2.3 + uTime * uSwirlSpeed * 0.18
    );

    // Sample outside early-out so implicit derivatives remain valid on ps_3_0.
    float n1 = tex2D(uImage0, swirlUv1).r;
    float n2 = tex2D(uImage0, swirlUv2).r;
    if (outerAlpha <= 0.002)
        return float4(0, 0, 0, 0);
    float swirl = saturate((n1 * 0.55 + n2 * 0.65 - 0.22) * 1.55);

    // Pitch-black singularity center fading into swirling mid-ring
    float horizon = smoothstep(0.10, 0.36, dist);
    float3 voidBg = float3(0.024, 0.012, 0.042);
    float3 midCol = lerp(voidBg, uTintColor * 0.72, horizon * (0.35 + 0.65 * swirl));

    // Glowing colored outer rim around the event horizon
    float rim = exp(-(((dist - 0.435) / 0.036) * ((dist - 0.435) / 0.036)));
    float rimFlicker = 0.85 + 0.15 * sin(uTime * 5.0 + angle * 3.0);
    float3 finalRgb = midCol + uHotColor * (rim * 1.15 * rimFlicker * uIntensity);
    finalRgb += uTintColor * (swirl * horizon * 0.42 * uIntensity);

    float alpha = outerAlpha * sampleColor.a;
    return float4(finalRgb * alpha, alpha);
}

// -----------------------------------------------------------------------------
// Technique 4: DomainArc
// High-contrast clockwise-depleting Nihility Domain timer ring centered on the
// inner vortex rim (r = 0.40 in quad UV space, leaving 0.10 pad for outer glow).
// Drawn with BlendState.AlphaBlend (premultiplied): dark obsidian backing track
// occludes bright petal roots behind it, while the crimson halo blooms on top.
//   uProgress  : 0..1 remaining domain duration fraction
//   uIntensity : 0..1 low-time pulse weight (0 normally & when paused in Ult)
//   uTintColor : primary crimson-rose arc color
//   uHotColor  : inner bright core, leading tip bead, & low-time highlight
// -----------------------------------------------------------------------------
float4 PS_DomainArc(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    if (uProgress <= 0.001)
        return float4(0, 0, 0, 0);

    float2 delta = coords - 0.5;
    float dist = length(delta);
    float aa = max(fwidth(dist), 0.010);

    // Centerline at r = 0.40 (~0.336 * OrbRadius at 0.84x draw diameter)
    float rCenter = 0.40;
    float dRing = abs(dist - rCenter);

    // Early out outside dark track + crimson outer halo envelope
    if (dRing > 0.115)
        return float4(0, 0, 0, 0);

    // Dark obsidian backing groove + subtle depleted-track hairline for contrast
    float trackMask = 1.0 - smoothstep(0.044, 0.044 + aa * 1.4, dRing);
    float hairlineMask = 1.0 - smoothstep(0.012, 0.012 + aa, dRing);
    float3 obsidian = float3(0.032, 0.012, 0.046);
    float3 depletedLine = float3(0.38, 0.09, 0.18);
    float3 trackRgb = lerp(obsidian, depletedLine, hairlineMask * 0.42);
    float trackA = trackMask * 0.88;

    // Clockwise angle [0..1) starting at 12 o'clock (delta = (0, -r))
    float cw = frac((atan2(delta.x, -delta.y + 1e-6) / TWO_PI) + 1.0);
    float angAA = aa / max(TWO_PI * rCenter, 0.01);
    float fullArc = step(0.998, uProgress);
    float arcMask = lerp(1.0 - smoothstep(uProgress - angAA, uProgress + angAA, cw), 1.0, fullArc);
    arcMask *= smoothstep(0.0, angAA * 1.5, uProgress);

    // Low-time urgency pulse in the final 2.5s (0 when paused during Ult)
    float pulse = 0.5 + 0.5 * sin(uTime * 12.0);
    float lowBoost = uIntensity * pulse;

    // Crisp arc body + bright inner core + soft radial bloom
    float arcBody = (1.0 - smoothstep(0.023, 0.023 + aa, dRing)) * arcMask;
    float arcCore = (1.0 - smoothstep(0.0085, 0.0085 + aa, dRing)) * arcMask;
    float arcGlow = exp(-((dRing / 0.046) * (dRing / 0.046))) * arcMask;

    // White-hot leading tip bead at the active depletion frontier
    float tipAngle = uProgress * TWO_PI;
    float2 tipPos = float2(sin(tipAngle), -cos(tipAngle)) * rCenter;
    float tipDist = length(delta - tipPos);
    float showTip = step(0.008, uProgress) * (1.0 - fullArc);
    float tipBead = (1.0 - smoothstep(0.021, 0.021 + aa, tipDist)) * showTip;
    float tipGlow = exp(-((tipDist / 0.045) * (tipDist / 0.045))) * showTip;

    float3 arcCol = lerp(uTintColor, uHotColor, saturate(arcCore * 0.65 + lowBoost * 0.55));
    float fgA = saturate(max(arcBody, tipBead));
    float outA = saturate(fgA + trackA * (1.0 - fgA)) * sampleColor.a;

    // Premultiplied composite: opaque dark groove under arc + additive crimson/hot bloom
    float3 baseRgb = lerp(trackRgb * trackA, arcCol, fgA);
    float3 bloomRgb = uTintColor * (0.38 + 0.36 * lowBoost) * arcGlow
                    + uHotColor * (0.65 + 0.35 * lowBoost) * (tipBead * 0.65 + tipGlow * 0.50);
    float3 finalRgb = (baseRgb + bloomRgb) * sampleColor.rgb * sampleColor.a;
    return float4(finalRgb, outA);
}

technique PetalFlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_PetalFlash();
    }
}

technique ReadyEnergy
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_ReadyEnergy();
    }
}

technique VortexCore
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_VortexCore();
    }
}

technique DomainArc
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_DomainArc();
    }
}
