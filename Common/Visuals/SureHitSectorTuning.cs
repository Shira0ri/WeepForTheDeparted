namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Tuning constants for the out-of-domain Beat 3 Sure-Hit raycasted monochrome bleach sector.
/// </summary>
internal static class SureHitSectorTuning
{
    public const string FilterName = "WeepForTheDeparted:SureHitSector";

    public const int RayCount = 127;
    public const int RayLutWidth = RayCount + 1;

    public const float GatherFadeInTicks = 4f;
    public const float GatherStartAlpha = 0.35f;
    public const float DissolveTicks = 12f;
    public const float DomainFadeOutTicks = 7f;
    public const float MaxGatherFallbackTicks = 45f;

    public const float DomainSuppressThreshold = 0.05f;
    public const float MinVisibleOpacity = 0.005f;

    public const float MinIntensity = 0.2f;
    public const float MaxIntensity = 1.5f;

    public const float BleachStrength = 0.92f;
    public const float EdgeFeatherWidth = 0.14f;
    public const float InnerFadeRadiusFrac = 0.045f;
    public const float OuterFadeStartFrac = 0.92f;

    public const float TileSizePx = 16f;
    public const float RayEpsilon = 1e-6f;
}
