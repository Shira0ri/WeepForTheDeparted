using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Tuning constants for the out-of-domain Beat 3 Sure-Hit raycasted monochrome bleach sector.
/// </summary>
internal static class SureHitSectorTuning
{
    public const int RayCount = 72;
    public const float RenderPassWeight = 0.92f;

    public const float GatherFadeInTicks = 4f;
    public const float GatherStartAlpha = 0.35f;
    public const float DissolveTicks = 12f;
    public const float DomainFadeOutTicks = 7f;
    public const float FlashDecayTicks = 10f;
    public const float MaxGatherFallbackTicks = 45f;

    public const float DomainSuppressThreshold = 0.05f;
    public const float MinVisibleOpacity = 0.005f;

    public const float MinIntensity = 0.2f;
    public const float MaxIntensity = 1.5f;

    public const float BleachStrength = 0.88f;
    public const float EdgeFeatherWidth = 0.14f;
    public const float InnerFadeRadiusFrac = 0.045f;
    public const float HorizonRimStartFrac = 0.945f;

    public static readonly Vector3 VioletTint = new(0.95f, 0.85f, 1.12f);
    public static readonly Vector3 HorizonFlashColor = new(1.0f, 0.14f, 0.28f);

    public const float TileSizePx = 16f;
    public const float RayEpsilon = 1e-6f;
}
