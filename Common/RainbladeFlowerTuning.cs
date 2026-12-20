using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class RainbladeFlowerTuning
{
    internal const float MinDiameter = 48f;
    internal const float MaxDiameter = 160f;
    internal const float TargetDiameterScale = 1.25f;
    internal const float RevealSeconds = 0.08f;
    internal const float BreakupSeconds = 0.60f;
    internal const float PetalTailSeconds = 0.86f;
    internal const float CoreTailSeconds = 0.96f;
    internal const float CoreFadeSeconds = 0.30f;
    internal const float PetalReleaseDistance = 13f;
    internal const float PetalDriftSpeed = 9f;
    internal const float CoreRadiusScale = 0.075f;
    internal const float PetalReleaseCurl = 0.08f;
    internal const float PetalWidthScale = 0.27f;
    internal const float PetalVariantHeight = 128f;
    internal const float CoreTextureSize = 128f;
    internal const float CoreTextureDiameterScale = 3.8f;
    internal const float PetalTextureLength = 240f;
    internal const float PetalTextureHalfWidth = 56.5f;
    internal const float PetalTextureRootX = 8f;
    internal const float PetalTextureRootY = 64f;
    internal const float PetalLengthShrink = 0.18f;
    internal const float PetalWidthShrink = 0.24f;
    internal const float PetalHoldExtension = 0.04f;
    internal const float CoreRevealSeconds = 0.025f;
    internal const float CoreHaloScale = 1.45f;
    internal const float CoreGlowRise = 1.8f;
    internal const float Rainblade1DiameterScale = 1f;
    internal const float Rainblade2DiameterScale = 1f;
    internal const float Rainblade3DiameterScale = 1f;
    internal const float Rainblade1RevealScale = 1f;
    internal const float Rainblade2RevealScale = 1f;
    internal const float Rainblade3RevealScale = 1f;
    internal const float Rainblade1HoldScale = 1f;
    internal const float Rainblade2HoldScale = 1f;
    internal const float Rainblade3HoldScale = 1f;
    internal static readonly float[] PetalAngles =
    {
        MathHelper.ToRadians(-90f),
        MathHelper.ToRadians(-18f),
        MathHelper.ToRadians(54f),
        MathHelper.ToRadians(126f),
        MathHelper.ToRadians(-162f),
    };
    internal static readonly int[] PetalOrder = { 3, 1, 4, 2, 0 };
    internal static readonly int[] PetalVariants = { 0, 1, 2, 1, 0 };
    internal static readonly bool[] PetalFlip = { false, false, true, true, true };
    internal static readonly float[] PetalLengths = { 1.04f, 0.98f, 1.00f, 0.98f, 1.00f };
    internal static readonly float[] PetalWidths = { 1.00f, 0.98f, 1.02f, 0.98f, 1.02f };

    internal static float DiameterScale(byte variant) =>
        variant switch
        {
            1 => Rainblade1DiameterScale,
            2 => Rainblade2DiameterScale,
            3 => Rainblade3DiameterScale,
            _ => 1f,
        };

    internal static float RevealScale(byte variant) =>
        variant switch
        {
            1 => Rainblade1RevealScale,
            2 => Rainblade2RevealScale,
            3 => Rainblade3RevealScale,
            _ => 1f,
        };

    internal static float HoldScale(byte variant) =>
        variant switch
        {
            1 => Rainblade1HoldScale,
            2 => Rainblade2HoldScale,
            3 => Rainblade3HoldScale,
            _ => 1f,
        };
}
