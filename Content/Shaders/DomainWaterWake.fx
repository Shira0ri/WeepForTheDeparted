// ============================================================================
// DomainWaterWake.fx — Dynamic Water Wake Impulse Accumulator (HalfVector4 RT)
//
// Sampler bindings:
//   None (100% procedural; additively blended into the wake field RT).
//
// Coordinate space:
//   uv (TEXCOORD0) in [0, 1]^2 mapped into screen-pixel coordinates via uRect
//   (xy = origin, zw = size) relative to impulse center uCenter.
//
// Parameters:
//   uRect / uCenter / uDirection : Screen rect, impulse origin, and slash axis
//   uRadius / uStrength / uAge   : Ring/slash extent, amplitude, and normalized age
//   uSquash / uMode / uDouble    : Perspective Y squash, 0=slash/1=ring, echo ring
//
// Output channels:
//   RG = signed water slope impulse, B = crest energy, A = trough/trench shear.
//
// Techniques:
//   - Wake (P0): ps_3_0 additive impulse writer
// ============================================================================

float4 uRect;
float2 uCenter;
float2 uDirection;
float uRadius;
float uStrength;
float uAge;
float uSquash;
float uMode;
float uDouble;

float bell(float x, float width)
{
    float v = x / width;
    return exp(-v * v);
}

float4 WakePS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uRect.xy + uv * uRect.zw - uCenter;
    float2 direction = uDirection;
    float2 normal = float2(-direction.y, direction.x);
    float along = dot(p, direction);
    float across = dot(p, normal);
    // Elliptical distance is measured in the un-squashed water-plane space.
    float safeSquash = max(abs(uSquash), 1e-5);
    float2 ellipse = float2(p.x, p.y / safeSquash);
    float dist = length(ellipse);
    float2 radial = ellipse / max(dist, 0.001);
    radial = normalize(float2(radial.x, radial.y / safeSquash) + float2(0.00001, 0));
    float ringCoord = dist - uRadius;
    float slashCoord = across - uAge * 20.0;
    float coord = lerp(slashCoord, ringCoord, uMode);
    float extent = lerp(bell(along, max(uRadius, 1.0)), 1.0, uMode);
    // Narrow positive leading crest and a wider, deeper negative trough.
    float crest = bell(coord - 2.0, 3.0);
    float trough = bell(coord + 5.0, 6.0);
    // Three fixed, rapidly damped harmonics behind the shock front.
    float ripple = bell(coord + 14.0, 3.8) * 0.38
        - bell(coord + 21.0, 4.2) * 0.22
        + bell(coord + 29.0, 4.8) * 0.12;
    float second = uDouble * bell(coord + 17.0, 3.0);
    float trench = (1.0 - uMode) * bell(across, 8.0) * (1.0 - uAge);
    float decay = (1.0 - uAge) * (1.0 - uAge) * uStrength * extent;
    float2 slopeDir = lerp(normal, radial, uMode);
    float slope = crest - trough * 0.85 + ripple + second * 0.45;
    float shear = (trough + trench * 0.65) * (1.0 + 1.5 * saturate(1.0 - uAge * 3.0));
    return float4(slopeDir * slope * decay, (crest + second) * decay, shear * decay);
}

technique Wake
{
    pass P0
    {
        PixelShader = compile ps_3_0 WakePS();
    }
}
