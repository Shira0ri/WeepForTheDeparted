using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class CrimsonKnotVisualTuning
{
    internal const float DisplaySize = 62f;
    internal const float BossScale = 1.2f;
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
    internal const float StackOffsetX = 25f;
    internal const float StackOffsetY = 22f;
    internal const float StackGlowBaseAlpha = 0.35f;

    internal static Vector2 StackCountOffset => new(StackOffsetX, StackOffsetY);
}
