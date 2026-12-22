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
