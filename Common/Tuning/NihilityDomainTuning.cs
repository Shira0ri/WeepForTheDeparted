using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class NihilityDomainVisualTuning
{
    internal static readonly ChrysosThresholdBloomParams CoreBloom = new(
        0.88f,
        0.035f,
        0.45f,
        1.1f,
        Color.White,
        0.5f
    );
    internal static readonly Vector2 BlackHoleCenter = new(0.65f, HorizonY);
    internal const float HorizonY = 0.45f;
    internal static readonly Vector4 HorizonShape = new(0.265f, 48f, 15.5f, 0.5f);
    internal static readonly Vector4 DiskShape = new(0.990216f, 0.139543f, 3.85f, 0.90f);
    internal static readonly Vector3 Crimson = new(0.90f, 0.025f, 0.09f);
    internal static readonly Color CrimsonStar = new(255, 55, 85);
    internal const float AccentShare = 0.25f;
    internal static readonly Vector2 DiskOcclusion = new(0.025f, 0.30f);
    internal const float WhiteStarShare = 0.5f;
    internal static readonly Vector3 StarLensingBand = new(0.06f, 0.14f, 0.34f);
    internal const float StarLensingOffset = 0.018f;
    internal static readonly Vector3 StarLensingStreak = new(7.5f, 0.48f, 0.42f);
    internal static readonly Vector4 WaterSurface = new(0.90f, 8f, 0.18f, 3f);
    internal static readonly Vector3 WaterUndulation = new(24f, 0.32f, 0.018f);
    internal static readonly Vector4 WaterRipple = new(460f, 0.60f, 0.0027f, 18f);
    internal const int CapillarySamplerSlot = 2;
    internal const int WakeSamplerSlot = 3;
    internal const float ForegroundWaterOpacity = 0.62f;
    internal const int ReflectionDownsample = 2;
    internal const float ReflectionOpacity = 0.42f;
    internal const float ReflectionFade = 0.65f;
    internal const float CameraCutDistance = 640f;
    internal const float VisibilityThreshold = 0.005f;
    internal const float RevealSurgeStart = 0.78f;
    internal const float RevealSurgeDistance = 140_000f;
    internal const float EdgeFade = 0.035f;
    internal const float CinematicLight = 0.16f;
    internal static readonly Vector2 DustOrigin = new(4f);
    internal const int TileSize = 16;
}

internal static class DomainStarTuning
{
    internal const int GlowTextureSize = 32;
    internal const float GlowRadiusScale = 2.2f;
    internal const float BloomScale = 3.5f;
    internal const float BloomOpacity = 0.22f;
    internal const float HaloScale = 2f;
    internal const float HaloOpacity = 0.45f;
}

internal static class DomainWaveTuning
{
    internal const float MaxDomainRadius = 2800f;
    internal const ushort BaseOpenDurationTicks = 300;
    internal const ushort BaseCloseDurationTicks = 150;
    internal const ushort BaseUltWaveOpenDurationTicks = 180;
    internal const ushort BaseUltWaveCloseDurationTicks = 154;
}

internal static class NaughtDomainAttackTuning
{
    public static readonly Vector3 Hot = new(1.70f, 1.60f, 1.55f);
    public static readonly Vector3 Bright = new(1.80f, 0.10f, 0.20f);
    public static readonly Vector3 Deep = new(0.80f, 0.015f, 0.045f);
    public static readonly Vector3 Dark = new(0.09f, 0.001f, 0.004f);
    public static readonly Vector3 CloneLight = new(0.35f, 0.025f, 0.055f);
    public static readonly Color WhiteHot = new(255, 242, 235);
    public static readonly Color Crimson = new(255, 26, 55);
    public const float SaturationGain = 2f;
    public const int FinaleVisualTicks = 38;
    public const float FinaleSingularityQuadScale = 1.18f;
    public const float FinaleSingularityCoreNormRadius = 0.175f;
    public const float FinaleSingularityPopTicks = 3f;
    public const float FinaleSingularityPopMinScale = 0.72f;
    public const float FinaleSingularityHoldTicks = 12f;
    public const float FinaleSingularityCollapsePower = 1.45f;
    public const float FinaleSingularityCollapseFloor = 0.04f;
    public const float FinaleSingularityAlphaPower = 1.55f;
    public const float FinaleSingularityAccretionDecay = 1.65f;
    public const float FinaleSingularityAccretionPower = 1.6f;
    public const int FinaleSparkCount = 30;
    public const int FinaleSparkLifetime = 28;
    public const float FinaleSparkMinSpeed = 6f;
    public const float FinaleSparkMaxSpeed = 15.5f;
}

public enum DomainEligibilityParams
{
    None,
    Partial,
    Full,
}

internal static class RedBladeLightningTuning
{
    internal static readonly ChrysosLightningPalette Palette = new(
        Hot: new Color(255, 242, 245),
        Bright: new Color(255, 26, 55),
        Deep: new Color(168, 8, 32),
        Dark: new Color(22, 2, 8),
        Glint: new Color(255, 107, 132)
    );

    internal static readonly Color SparkHot = new(255, 242, 245);
    internal static readonly Color SparkCrimson = new(255, 26, 55);

    internal const float CoreWidth = 0.24f;
    internal const float CrackAmp = 0.16f;
    internal const float DarkEdge = 0.70f;
    internal const float TaperEnds = 0.90f;

    internal const float SubtleFlash = 0.75f;
    internal const float DefaultFlash = 0.85f;
    internal const float PeakFlash = 1.0f;
    internal const float SoftenedFlashCap = 0.35f;
    internal const float SoftenedOpacityScale = 0.85f;

    internal const int MaxStackPolylinePoints = 8;
    internal const float MinBoltLengthPx = 4f;
    internal const float SeedMax = 100f;

    internal const float HeldMinOpacity = 0.25f;
    internal const float HeldBehindDepthThreshold = -0.15f;
    internal const int HeldCoilCooldownMin = 6;
    internal const int HeldCoilCooldownMax = 9;
    internal const int HeldCoilPointsMin = 5;
    internal const int HeldCoilPointsMax = 7;
    internal const float HeldCoilOffsetMinPx = 8f;
    internal const float HeldCoilOffsetMaxPx = 14f;
    internal const float HeldCoilTipOvershootFrac = 0.08f;
    internal const float HeldCoilHalfWidth = 4.5f;
    internal const int HeldCoilDurationMin = 3;
    internal const int HeldCoilDurationMax = 4;
    internal const int HeldCoilFadeDelay = 1;
    internal const float HeldCoilOpacity = 0.92f;
    internal const int HeldBurstSparkCountMin = 1;
    internal const int HeldBurstSparkCountMax = 2;
    internal const float HeldBurstSparkMinSpeed = 2.4f;
    internal const float HeldBurstSparkMaxSpeed = 4.8f;
    internal const float HeldBurstSparkScale = 0.72f;

    internal const float NormalRimTriggerSweepP = 0.52f;
    internal const int NormalRimPointCount = 5;
    internal const float NormalRimSpanMin = 0.28f;
    internal const float NormalRimSpanMax = 0.42f;
    internal const float NormalRimJitterMinPx = 6f;
    internal const float NormalRimJitterMaxPx = 10f;
    internal const float NormalRimHalfWidth = 5.0f;
    internal const int NormalRimDurationMin = 4;
    internal const int NormalRimDurationMax = 5;
    internal const int NormalRimFadeDelay = 1;
    internal const float NormalRimOpacity = 0.85f;

    internal const float OctoboltRimSpanFrac = 0.82f;
    internal const float OctoboltRimMinHalfSpanPx = 16f;
    internal const float OctoboltRimBowPx = 12f;

    internal const int ExWaveChordIntervalTicks = 7;
    internal const int ExWaveChordPointCount = 5;
    internal const float ExWaveChordHalfWidth = 4.5f;
    internal const int ExWaveChordDuration = 4;
    internal const int ExWaveChordFadeDelay = 1;
    internal const float ExWaveChordOpacity = 0.85f;
    internal const float ExWaveChordLeadOffsetPx = 30f;
    internal const float ExWaveChordEdgeSpanScale = 0.85f;
    internal const float ExWaveChordMinHalfSpanPx = 20f;
    internal const float ExWaveChordBowPx = 16f;
    internal const float ExWaveChordJitterMinPx = 5f;
    internal const float ExWaveChordJitterMaxPx = 9f;

    internal const int Beat4RimPointCount = 6;
    internal const float Beat4RimSpanMin = 0.34f;
    internal const float Beat4RimSpanMax = 0.46f;
    internal const float Beat4RimJitterMinPx = 8f;
    internal const float Beat4RimJitterMaxPx = 14f;
    internal const float Beat4RimHalfWidth = 6.8f;
    internal const int Beat4RimDurationMin = 6;
    internal const int Beat4RimDurationMax = 7;
    internal const int Beat4RimFadeDelay = 1;
    internal const float Beat4RimOpacity = 1.0f;

    internal const float Beat4TipDischargeHalfWidth = 5.5f;
    internal const int Beat4TipDischargeDurationMin = 5;
    internal const int Beat4TipDischargeDurationMax = 6;
    internal const int Beat4TipDischargeFadeDelay = 1;
    internal const float Beat4TipDischargeOpacity = 0.96f;
    internal const float Beat4TipDischargeLengthPx = 92f;
    internal const float Beat4TipDischargeJitterPx = 18f;
    internal const int Beat4TipDischargeSubdivisions = 3;
    internal const int Beat4TipDischargeForkMin = 1;
    internal const int Beat4TipDischargeForkMax = 2;

    internal const int HitDirectionalSparkCountMin = 3;
    internal const int HitDirectionalSparkCountMax = 5;
    internal const float HitDirectionalSparkMinSpeed = 6.5f;
    internal const float HitDirectionalSparkMaxSpeed = 11.5f;
    internal const float HitDirectionalSparkSpreadRad = 0.32f;
    internal const float HitDirectionalSparkScale = 0.92f;
    internal const float HitFinisherArcHalfWidth = 4.5f;
    internal const int HitFinisherArcDuration = 4;
    internal const int HitFinisherArcFadeDelay = 1;
    internal const float HitFinisherArcOpacity = 0.92f;
    internal const float HitFinisherArcLengthPx = 68f;
    internal const float HitFinisherArcAngleJitterRad = 0.35f;
    internal const float HitFinisherArcJitterPx = 14f;
    internal const int HitFinisherArcSubdivisions = 2;
    internal const int HitFinisherArcForkCount = 1;

    internal const float UltMinGlowIntensity = 0.20f;
    internal const float UltBehindPlayerZOffset = 6f;
    internal const int UltCoilCooldownMin = 5;
    internal const int UltCoilCooldownMax = 7;
    internal const float UltCoilHalfWidth = 4.8f;
    internal const int UltCoilDurationMin = 3;
    internal const int UltCoilDurationMax = 4;
    internal const int UltCoilFadeDelay = 1;
    internal const float UltCoilMinOpacity = 0.72f;
    internal const float UltCoilOpacity = 0.95f;
    internal const float UltCoilOffsetMinPx = 8f;
    internal const float UltCoilOffsetMaxPx = 15f;
    internal const float UltPeakBurstHalfWidth = 6.5f;
    internal const int UltPeakBurstDurationMin = 5;
    internal const int UltPeakBurstDurationMax = 6;
    internal const int UltPeakBurstFadeDelay = 1;
    internal const float UltPeakBurstOpacity = 1.0f;
    internal const float UltPeakBurstJitterPx = 16f;
    internal const int UltPeakBurstSubdivisions = 3;
    internal const int UltPeakBurstForkMin = 1;
    internal const int UltPeakBurstForkMax = 2;
    internal const float UltPeakBurstTipOvershootFrac = 0.16f;

    internal const float CloneMicroArcHalfWidth = 3.5f;
    internal const int CloneMicroArcDuration = 3;
    internal const int CloneMicroArcFadeDelay = 0;
    internal const float CloneMicroArcOpacity = 0.50f;
    internal const float CloneMicroArcHalfLengthPx = 44f;
    internal const float CloneMicroArcJitterPx = 8f;
    internal const int CloneMicroArcSubdivisions = 2;
}
