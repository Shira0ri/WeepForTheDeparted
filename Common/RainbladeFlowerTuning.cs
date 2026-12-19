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
    internal const float PetalWidthScale = 0.15f;
    internal const float PetalAsymmetryBase = 0.78f;
    internal const float PetalAsymmetryTaper = 0.12f;
    internal const float PetalLengthShrink = 0.18f;
    internal const float PetalWidthShrink = 0.24f;
    internal const int PetalCurveSegments = 12;
    internal const float PetalHoldExtension = 0.04f;
    internal const float PetalFillWidthScale = 0.9f;
    internal const float PetalBridgeOverlap = 1.25f;
    internal const float PetalRimWidthScale = 0.012f;
    internal const float PetalSpineWidthScale = 0.018f;
    internal const float CoreRevealSeconds = 0.025f;
    internal const float CoreHaloScale = 1.45f;
    internal const float CoreDiamondScale = 1.3f;
    internal const float CoreCompactScale = 0.3f;
    internal const float CoreDiamondVerticalScale = 1.45f;
    internal const float CoreInnerDiamondScale = 0.62f;
    internal const float CoreEdgeWidthScale = 0.10f;
    internal const float CoreInnerWidthScale = 0.035f;
    internal const float CoreGlowRadiusScale = 0.42f;
    internal const float CoreGlowRise = 1.8f;
    internal const float PetalRimRevealDelay = 0.15f;
    internal const float PetalRimRevealWindow = 0.85f;
    internal const float MinPetalStrokeWidth = 2f;
    internal const float MinRimWidth = 1.2f;
    internal const float MinCoreStrokeWidth = 1.4f;
    internal const float MinCoreInnerWidth = 1f;
    internal const float MinPetalBridgeWidth = 2f;
    internal const float MinPetalSpineWidth = 1f;
    internal const int CoreHaloSegments = 20;
    internal const int CoreSoftLayers = 6;
    internal const float CoreSoftLayerOpacity = 0.18f;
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
        MathHelper.ToRadians(-132f),
        MathHelper.ToRadians(-48f),
        MathHelper.ToRadians(25f),
        MathHelper.ToRadians(90f),
        MathHelper.ToRadians(160f),
    };
    internal static readonly Color PetalFill = new(96, 4, 24, 205);
    internal static readonly Color PetalRim = new(255, 205, 220);
    internal static readonly Color PetalSpine = new(210, 30, 66);
    internal static readonly Color CoreHalo = new(95, 6, 23, 120);
    internal static readonly Color CoreEdge = new(255, 220, 231);
    internal static readonly Color CoreInner = new(255, 115, 152);
    internal static readonly Color ReleasedCore = new(255, 195, 215);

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
