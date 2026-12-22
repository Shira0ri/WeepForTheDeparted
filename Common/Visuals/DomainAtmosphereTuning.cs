using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal static class DomainAtmosphereTuning
{
    internal const int Capacity = 192;
    internal const int RainInterval = 18;
    internal const int AshInterval = 24;
    internal const int FogInterval = 90;
    internal const int SprayCount = 7;
    internal const int RainLife = 110;
    internal const int AshLife = 180;
    internal const int FogLife = 260;
    internal const int SprayLife = 28;
    internal const float SuspendedSpeed = 0.45f;
    internal const float PassWeight = 1.4f;
    internal const float RainSpeed = 7f;
    internal const float RainDrift = -0.1f;
    internal const float AshDrift = 0.3f;
    internal const float SprayPositionScale = 0.5f;
    internal const float FadeTicks = 12f;
    internal const float AshSpeed = 0.8f;
    internal const float FogSpeed = 0.35f;
    internal const float SpraySpeed = 9f;
    internal const float RainLength = 16f;
    internal const float FogLength = 150f;
    internal const float SprayLength = 24f;
    internal const float FogThickness = 2f;
    internal const float Width = 1f;
    internal const float RainAlpha = 0.48f;
    internal const float AshAlpha = 0.35f;
    internal const float FogAlpha = 0.10f;
    internal const float SprayAlpha = 0.55f;
    internal const float FogHorizonRange = 15f;
    internal const float SurfaceRange = 8f;
    internal const float SpraySpread = 0.35f;
    internal const float ParallaxMin = 0.65f;
    internal const float ParallaxMax = 1.2f;
    internal const int CrimsonChance = 12;
    internal static readonly Color Silver = new(205, 218, 230);
    internal static readonly Color Crimson = new(215, 30, 52);
    internal static readonly Color Ash = new(95, 100, 110);
}
