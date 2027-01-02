using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class PassingShoreAnomalyTuning
{
    internal const int OuterOceanTriggerTiles = 280;
    internal const int SurfaceBandPaddingTiles = 90;
    internal const int OceanScanMinFromEdgeTiles = 95;
    internal const int OceanScanMaxFromEdgeTiles = 125;
    internal const int PlayableEdgeMarginTiles = 45;
    internal const int SurfaceScanMinTileY = 45;
    internal const int SurfaceScanExtraDepthTiles = 120;

    internal const float HoverAboveWaterTiles = 13f;
    internal const float HoverAboveWaterPx = HoverAboveWaterTiles * 16f;
    internal const int ClearanceHalfWidthTiles = 2;
    internal const int ClearanceHalfHeightTiles = 2;
    internal const int MaxObstructionLiftTiles = 24;

    internal const float InteractRadiusPx = 17f * 16f;
    internal const float HoverHitRadiusPx = 76f;
    internal const float DiscoveryRadiusPx = 45f * 16f;
    internal const float AtmosphereOuterRadiusPx = 45f * 16f;
    internal const float AtmosphereInnerRadiusPx = 16f * 16f;
    internal const float ServerProximityGracePx = 22f * 16f;
    internal const float RiteAbortDistancePx = 28f * 16f;

    internal const int FirstClaimDurationTicks = 270;
    internal const int Phase1EndTick = 84;
    internal const int Phase2EndTick = 186;
    internal const int Phase3EndTick = 216;
    internal const int ClaimGrantTick = 192;

    internal const int ReclaimDurationTicks = 48;
    internal const int ReclaimGrantTick = 28;
    internal const int RiteLeaseTimeoutTicks = 330;
    internal const int MpLeaseConfirmTimeoutTicks = 60;
    internal const int JoinWhisperDelayTicks = 90;
    internal const int OwnershipScanIntervalTicks = 15;
    internal const int DispersionDurationTicks = 54;
    internal const int RiteImmunityGraceTicks = 2;
    internal const int MaxOwnerIdLength = 64;

    internal const float HorizontalDecelFactor = 0.86f;
    internal const float CameraFocusWeightMax = 0.50f;
    internal const float CameraLerpSpeed = 0.10f;

    internal const float AnomalyQuadHalfSizePx = 148f;
    internal const float LensingBaseRadiusPx = 148f;
    internal const float LensingMaxRadiusPx = 256f;
    internal const float LensingIdleStrength = 0.28f;
    internal const float LensingPeakStrength = 0.72f;

    internal const float SunTileBlendMax = 0.42f;
    internal const float SunBgBlendMax = 0.52f;
    internal const float ReducedSunScale = 0.60f;

    internal const int FullRainCount = 26;
    internal const int ReducedRainCount = 12;
    internal const float RainAreaHalfWidthPx = 260f;
    internal const float RainAreaHalfHeightPx = 190f;

    internal const float MapMarkerOuterRadiusPx = 8f;
    internal const float MapMarkerHoverRadiusPx = 14f;

    internal static readonly Color SunTileTintTarget = new(158, 152, 174);
    internal static readonly Color SunBgTintTarget = new(132, 126, 150);
    internal static readonly Color WhisperColor = new(214, 156, 224);
    internal static readonly Color PromptColor = new(242, 232, 248);
    internal static readonly Color PromptHoverColor = new(255, 134, 168);
    internal static readonly Vector3 ShaderCrimson = new(0.86f, 0.18f, 0.34f);
    internal static readonly Vector3 ShaderViolet = new(0.62f, 0.34f, 0.96f);
}
