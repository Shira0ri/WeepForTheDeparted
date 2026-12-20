using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class WeepMistTuning
{
    internal const float DomainDensity = 0.35f;
    internal const float DomainBandHeight = 0.18f;
    internal const float FissureDensity = 0.3f;
    internal const float FissureRadiusScale = 1.2f;
    internal const float WorldLighting = 0.8f;
    internal const int MaskStrips = 32;
    internal static readonly Vector3 DomainColor = new(0.6f, 0.08f, 0.15f);
    internal static readonly Vector3 FissureColor = new(0.45f, 0.08f, 0.7f);
    internal static readonly Vector3 LightDirection = new(0.2f, -0.8f, 0.5f);
}
