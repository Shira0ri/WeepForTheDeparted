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
