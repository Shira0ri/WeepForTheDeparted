using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class CrimsonKnotVisualTuning
{
    internal const float DisplaySize = 62f;
    internal const float BossScale = 1.2f;
    internal const float MaxHalfHeightOffset = 90f;
    internal const float VerticalClearance = 36f;
    internal const float BossScreenMarginX = 40f;
    internal const float BossScreenMarginY = 48f;
    internal const int ScreenRectPadding = 100;
    internal const int AmbientDustChanceDenominator = 6;
    internal const float AmbientDustMinRadiusScale = 0.45f;
    internal const float AmbientDustMaxRadiusScale = 1.05f;
    internal const float AmbientDustOutwardSpeedMin = 0.12f;
    internal const float AmbientDustOutwardSpeedMax = 0.35f;
    internal const float AmbientDustUpwardSpeedMin = 0.45f;
    internal const float AmbientDustUpwardSpeedMax = 1.0f;
    internal const int AmbientDustAlpha = 120;
    internal const float AmbientDustScale = 0.9f;
    internal const int GainSparkBaseCount = 6;
    internal const int GainSparkPerStackCount = 2;
    internal const float GainSparkMinRadiusScale = 0.25f;
    internal const float GainSparkMaxRadiusScale = 0.7f;
    internal const float GainSparkSpeedMin = 2.2f;
    internal const float GainSparkSpeedMax = 5.0f;
    internal const float GainSparkScale = 0.85f;
    internal const int GainPetalMinStacks = 6;
    internal const int GainPetalCount = 3;
    internal const float GainPetalMinRadiusScale = 0.55f;
    internal const float GainPetalMaxRadiusScale = 0.95f;
    internal const float GainPetalOutwardSpeedMin = 1.2f;
    internal const float GainPetalOutwardSpeedMax = 2.8f;
    internal const float GainPetalUpwardBias = 1.5f;
    internal const float GainPetalScale = 0.75f;
    internal const int PrimaryFlashTicks = 12;
    internal const int StackPulseTicks = 10;
    internal const float SpriteOpacity = 0.96f;
    internal const float CoreHazeIntensity = 0.38f;
    internal const float AmbientGlow = 0.02f;
    internal const float PulseGlow = 0.08f;
    internal const float FlashGlow = 0.32f;
    internal const int PurpleGlowRed = 172;
    internal const int PurpleGlowGreen = 64;
    internal const int PurpleGlowBlue = 255;
    internal const int RedGlowRed = 235;
    internal const int RedGlowGreen = 20;
    internal const int RedGlowBlue = 42;
    internal const int PrimaryGlowRed = 245;
    internal const int PrimaryGlowGreen = 36;
    internal const int PrimaryGlowBlue = 62;
    internal static readonly Color GainSparkVioletColor = new(185, 45, 255);
    internal static readonly Color GainSparkCrimsonColor = new(255, 30, 60);
    internal static readonly Color GainPetalColor = new(245, 30, 55, 220);
    internal const float StackOffsetX = 25f;
    internal const float StackOffsetY = 22f;
    internal const float StackGlowBaseAlpha = 0.35f;

    internal static Vector2 StackCountOffset => new(StackOffsetX, StackOffsetY);
}
