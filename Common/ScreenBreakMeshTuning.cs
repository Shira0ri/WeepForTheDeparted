using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class ScreenBreakMeshTuning
{
    internal const int ShardCount = 33;
    internal const float SuckPower = 1.35f;
    internal const float JitterStart = 0.82f;
    internal const float DynWallBase = 0.70f;
    internal const float DynWallDelta = 0.30f;
    internal const float DynBevelBase = 0.18f;
    internal const float DynBevelDelta = 0.82f;
    internal const float FrontSubsurface = 1.15f;
    internal const float FrontSpecularScale = 0.9f;
    internal const float FaceSpecularGain = 0.8f;
    internal static readonly Vector3 LightDirection = new(0.28f, -0.34f, -0.9f);
    internal static readonly Vector3 CoreLightPosition = new(0f, 0f, 12.8f);
    internal static readonly Vector3 ObsidianTint = new(0.045f, 0.003f, 0.005f);
    internal static readonly Vector3 WallColor = new(3.65f, 0.044f, 0.066f);
    internal static readonly Vector3 BevelColor = new(3.85f, 2.15f, 2.4f);
    internal static readonly Vector3 SheenColor = new(0.92f, 0.94f, 0.98f);
    internal static readonly Vector3 GlintColor = new(0.92f, 0.94f, 0.98f);
    internal static readonly Vector3 CoreGlintColor = new(1.55f, 0.28f, 0.31f);
}
