using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class NihilityDomainVisualTuning
{
    internal static readonly Vector2 BlackHoleCenter = new(0.65f, HorizonY);
    internal const float HorizonY = 0.45f;
    internal static readonly Vector4 HorizonShape = new(0.33f, 48f, 15.5f, 0.5f);
    internal static readonly Vector4 RingGlow = new(1.92f, 0.78f, 0.44f, 0.62f);
    internal static readonly Vector4 OuterRing = new(0.10f, 0.04f, 0.00025f, 0.44f);
    internal static readonly Vector4 RingDetail = new(720f, 0.10f, 0.08f, 3f);
    internal static readonly Vector4 RingMotion = new(0.012f, 0.75f, 2.5f, 0.07f);
    internal static readonly Vector4 DiskShape = new(0.990216f, 0.139543f, 3.85f, 0.90f);
    internal static readonly Vector4 DiskOrbit = new(0.045f, 1.5f, 0.65f, 0.75f);
    internal static readonly Vector4 DiskPlasma = new(155f, 9f, 6f, 0.40f);
    internal static readonly Vector2 DiskMaterial = new(0.15f, 0.55f);
    internal static readonly Vector3 Crimson = new(0.90f, 0.025f, 0.09f);
    internal static readonly Color CrimsonStar = new(255, 55, 85);
    internal const float AccentShare = 0.25f;
    internal const float DiskRedShare = 0.5f;
    internal static readonly Vector2 DiskOcclusion = new(0.025f, 0.30f);
    internal const float WhiteStarShare = 0.5f;
    internal static readonly Vector3 StarLensingBand = new(0.005f, 0.08f, 0.24f);
    internal const float StarLensingOffset = 0.018f;
    internal static readonly Vector3 StarLensingStreak = new(6f, 0.65f, 0.30f);
    internal static readonly Vector4 WaterSurface = new(0.90f, 8f, 0.18f, 3f);
    internal static readonly Vector3 WaterUndulation = new(24f, 0.32f, 0.018f);
    internal static readonly Vector4 WaterRipple = new(460f, 0.60f, 0.0027f, 18f);
    internal const int ReflectionDownsample = 2;
    internal const float ReflectionOpacity = 0.42f;
    internal const float ReflectionFade = 0.65f;
    internal const float ReflectionRipple = 0.009f;
    internal const float ReflectionFrequency = 95f;
    internal const float ReflectionSpeed = 2.4f;
    internal const float SurfaceSettle = 0.18f;
    internal const float GroundProbe = 2f;
    internal const float TeleportDistance = 960f;
    internal const float CameraCutDistance = 640f;
    internal const float VisibilityThreshold = 0.005f;
    internal const float EdgeFade = 0.035f;
    internal const float CinematicLight = 0.16f;
    internal static readonly Vector2 DustOrigin = new(4f);
    internal const int TileSize = 16;
}
