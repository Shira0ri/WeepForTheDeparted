using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class NihilityDomainVisualTuning
{
    internal static readonly Vector2 BlackHoleCenter = new(0.65f, HorizonY);
    internal const float HorizonY = 0.45f;
    internal static readonly Vector4 HorizonShape = new(0.33f, 230f, 65f, 0.24f);
    internal static readonly Vector4 RingGlow = new(1.70f, 0.30f, 0.10f, 0.085f);
    internal static readonly Vector4 OuterRing = new(0.038f, 0.012f, 0.000024f, 0.06f);
    internal static readonly Vector4 DiskShape = new(0.990216f, 0.139543f, 3.85f, 0.90f);
    internal static readonly Vector4 DiskBands = new(64f, 50f, 0.42f, 0.18f);
    internal static readonly Vector4 DiskFlow = new(0.025f, 0.018f, 0.25f, 0.65f);
    internal static readonly Vector4 DiskFilaments = new(155f, 0.32f, 150f, 0.22f);
    internal static readonly Vector4 WaterShape = new(0.90f, 0.004f, 110f, 0.30f);
    internal static readonly Vector4 WaterLight = new(0.36f, 1.30f, 0.035f, 240f);
    internal static readonly Vector4 WaterDetail = new(135f, 0.22f, 4f, 0.012f);
    internal static readonly Vector3 Crimson = new(0.90f, 0.025f, 0.09f);
    internal static readonly Color CrimsonStar = new(255, 55, 85);
    internal const float AccentShare = 0.25f;
    internal const float DiskRedShare = 0.5f;
    internal static readonly Vector2 DiskOcclusion = new(0.025f, 0.30f);
    internal const float WhiteStarShare = 0.5f;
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
