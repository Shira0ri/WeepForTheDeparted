namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Tuning constants for the out-of-domain Beat 3 Sure-Hit raycasted monochrome bleach sector.
/// </summary>
internal static class SureHitSectorTuning
{
    public const string FilterName = "WeepForTheDeparted:SureHitSector";

    public const int RayCount = 127;
    public const int RayLutWidth = RayCount + 1;

    public const float DissolveTicks = 12f;
    public const float DomainFadeOutTicks = 7f;
    public const float MaxSweepFallbackTicks = 45f;

    public const float DomainSuppressThreshold = 0.05f;
    public const float MinVisibleOpacity = 0.005f;
    public const float MinVisibleHalfAngleRad = 0.01f;

    public const float BladeArcMinU = 0.06f;
    public const float BladeArcMaxU = 0.94f;
    public const float BladeSweepLeadFactor = 1.04f;

    public const float MinIntensity = 0.2f;
    public const float MaxIntensity = 1.5f;

    public const float BleachStrength = 0.92f;
    public const float EdgeFeatherWidth = 0.14f;
    public const float MaxFeatherRad = 0.07f;
    public const float InnerFadeRadiusFrac = 0.045f;
    public const float OuterFadeStartFrac = 0.92f;

    public const float BgDiffMin = 0.008f;
    public const float BgDiffMax = 0.025f;
    public const int OccupancyMarginTiles = 2;
    public const int MaxOccupancyWidthTiles = 320;
    public const int MaxOccupancyHeightTiles = 200;

    public const float TileSizePx = 16f;
    public const float RayEpsilon = 1e-6f;
}
