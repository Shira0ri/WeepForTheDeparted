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
    internal const float CoreTailSeconds = 0.344f;
    internal const float CoreFadeSeconds = 0.20f;
    internal const float BloomOvershoot = 0.12f;
    internal const float SettleRadians = 0.122173f;
    internal const float LockStartRadius = 1.25f;
    internal const float LockEndRadius = 0.45f;
    internal const float LockWidth = 1.1f;
    internal const int LockSegments = 48;
    internal const float ReleaseRadiusFraction = 0.25f;
    internal const float CoreRadiusScale = 0.075f;
    internal const float PetalWidthScale = 0.30f;
    internal const float PetalVariantHeight = 128f;
    internal const float CoreTextureSize = 128f;
    internal const float CoreTextureDiameterScale = 4.2f;
    internal const float PetalTextureLength = 240f;
    internal const float PetalTextureHalfWidth = 56.5f;
    internal const float PetalTextureRootX = 8f;
    internal const float PetalTextureRootY = 64f;
    internal const float CoreRevealSeconds = 0.025f;
    internal const float CoreHaloScale = 1.45f;
    internal const float PlaneCompression = 0.94f;
    internal const float PetalDepthShade = 0.08f;
    internal const int BackPetalCount = 2;
    internal const float BackPetalScale = 0.93f;
    internal const float BackPetalValue = 0.80f;
    internal const float BackPetalGlow = 0.72f;
    internal const float BackingScale = 1.8f;
    internal const float SeamIntensity = 0.4f;
    internal const int ShredInterval = 3;
    internal const int ShredLifetime = 28;
    internal const float ShredSpeed = 2.5f;
    internal const float ShredDrift = 1.2f;
    internal const float ShredScale = 0.42f;
    internal const float ShredDrag = 0.96f;
    internal const float ShredSpin = 0.09f;
    internal const float ShredWidth = 0.18f;
    internal const float ShredLength = 0.65f;
    internal static readonly Color ShredColor = new(120, 7, 17, 220);
    internal const float ReleaseCurl = 0.15f;
    internal const float ReleasePinch = 0.65f;
    internal const float ReleaseWind = 0.10f;
    internal const float TendrilExitStart = 0.93f;
    internal const float TendrilWhipAngle = 0.20f;
    internal const float TendrilWhipReach = 0.25f;
    internal const float TendrilKinkMemory = 0.45f;
    internal const float TendrilMinStep = 0.55f;
    internal const float TendrilMaxStep = 1.45f;
    internal const float TendrilCurveDrift = 0.10f;
    internal const float InkWispScale = 0.24f;
    internal const float InkWispWidth = 0.08f;
    internal const float InkWispLength = 0.9f;
    internal static readonly Color InkWispColor = new(5, 1, 3, 180);
    internal const float Rainblade1DiameterScale = 1f;
    internal const float Rainblade2DiameterScale = 1f;
    internal const float Rainblade3DiameterScale = 1f;
    internal const float Rainblade1RevealScale = 1f;
    internal const float Rainblade2RevealScale = 1f;
    internal const float Rainblade3RevealScale = 1f;
    internal const float Rainblade1HoldScale = 1f;
    internal const float Rainblade2HoldScale = 1f;
    internal const float Rainblade3HoldScale = 1f;
    internal const float AuraLifeScale = 1.08f;
    internal const uint AuraSeedFallback = 0x9E3779B9u;
    internal const int AuraShiftA = 13,
        AuraShiftB = 17,
        AuraShiftC = 5;
    internal const float AuraRandomScale = 1f / 16777216f;
    internal const int AuraRandomDiscardBits = 8;
    internal const int TendrilMinCount = 4,
        TendrilMaxCount = 6,
        BoltMinCount = 5,
        BoltMaxCount = 7,
        ForkMinCount = 1,
        ForkMaxCount = 3,
        BoltForkMinSegment = 4,
        BoltForkMaxSegment = 8,
        TendrilSegments = 12,
        TendrilForkSegments = 3,
        TendrilForkMinSegment = 4,
        TendrilForkMaxSegment = 7,
        BoltSegments = 12;
    internal const int NeedleCount = 8;
    internal const uint HashSeed = 0x9E3779B9u,
        HashMulA = 0x85EBCA6Bu,
        HashMulB = 0xC2B2AE35u;
    internal const int HashShiftA = 16,
        HashShiftB = 13;
    internal static readonly float FlowerTiltMax = MathHelper.ToRadians(12f);
    internal static readonly float BoltJitter = MathHelper.ToRadians(22f);
    internal static readonly float NeedleJitter = MathHelper.ToRadians(14f);
    internal static readonly float SparkJitter = MathHelper.ToRadians(14f);
    internal const float TendrilForkMinAngle = 0.35f,
        TendrilForkMaxAngle = 0.65f;
    internal const float BoltForkMinAngle = 0.30f,
        BoltForkMaxAngle = 0.60f;
    internal const float BoltForkMinLength = 0.22f,
        BoltForkMaxLength = 0.42f;
    internal const float NeedleMinEndRadius = 1.6f,
        NeedleMaxEndRadius = 2.4f;
    internal const float SparkMinRadiusScale = 0.85f,
        SparkMaxRadiusScale = 1.15f;
    internal const float ValleyAngle = 36f,
        ValleyJitter = 12f;
    internal const float TendrilMinReach = 1.55f,
        TendrilMaxReach = 2.40f;
    internal const float TendrilRoot = 0.42f,
        TendrilDetachedRoot = 0.85f;
    internal const float RootDetachStart = 0.68f,
        RootDetachEnd = 0.96f;
    internal const float TendrilExpand = 1f,
        TendrilExpandRise = 0.05f;
    internal const float TendrilMinKink = 0.08f,
        TendrilMaxKink = 0.18f,
        TendrilTremor = 0.010f,
        TendrilTremorSpeed = 42f,
        TendrilTremorStep = 2.3f;
    internal const float TendrilMinWidth = 0.065f,
        TendrilMaxWidth = 0.105f,
        TendrilTipTaper = 0.80f;
    internal const float TendrilSproutEnd = 0.16f;
    internal const float TendrilFadeStart = 0.85f,
        InkFadeStart = 0.90f;
    internal const float ForkWidth = 0.55f;
    internal const float BloomWidth = 1.8f,
        BloomOpacity = 0.38f;
    internal const float RimWidth = 1.30f,
        InkWidth = 0.72f,
        InkOpacity = 1f;

    internal const float BoltMinRoot = 0.55f,
        BoltMaxRoot = 0.80f;
    internal const float BoltMinReach = 1.85f,
        BoltMaxReach = 2.65f;
    internal const float BoltSlide = 0.90f,
        BoltSlideRise = 0.22f;
    internal const float BoltMinKink = 0.06f,
        BoltMaxKink = 0.14f,
        BoltCurve = 0.12f;
    internal const float BoltTremor = 0.012f,
        BoltTremorSpeed = 45f,
        BoltTremorStep = 2.1f;
    internal const float BoltWidth = 0.018f,
        BoltTaper = 0.72f,
        BoltAgeTaper = 0.55f;
    internal const float BoltMinimumWidth = 1.25f,
        BoltGlowWidth = 3.2f;
    internal const float ErosionStart = 0.50f,
        ErosionEnd = 0.86f,
        ErosionPositionBias = 0.25f;
    internal const float ColorWarmEnd = 0.25f,
        ColorRedEnd = 0.65f;
    internal const float NeedleEnd = 0.20f,
        NeedleStartRadius = 0.50f;
    internal const float NeedleWidth = 0.012f,
        SparkStart = 0.15f,
        SparkEnd = 0.90f;
    internal const float SparkStartRadius = 0.8f,
        SparkEndRadius = 2.3f,
        SparkLength = 0.12f;
    internal static readonly Color AuraBloom = new(184, 8, 32);
    internal static readonly Color AuraRim = new(224, 12, 40);
    internal static readonly Color AuraInk = new(8, 2, 5);
    internal static readonly Color BoltWhite = new(255, 245, 247);
    internal static readonly Color BoltPink = new(255, 143, 163);
    internal static readonly Color BoltRed = new(255, 48, 80);
    internal static readonly Color BoltLate = new(217, 16, 46);
    internal static readonly float[] PetalAngles =
    {
        MathHelper.ToRadians(-126f),
        MathHelper.ToRadians(-54f),
        MathHelper.ToRadians(18f),
        MathHelper.ToRadians(90f),
        MathHelper.ToRadians(162f),
    };
    internal static readonly int[] PetalOrder = { 0, 1, 4, 2, 3 };
    internal static readonly int[] PetalVariants = { 0, 0, 0, 0, 0 };
    internal static readonly bool[] PetalFlip = { false, false, false, false, false };
    internal static readonly float[] PetalLengths = { 1f, 1f, 1f, 1f, 1f };
    internal static readonly float[] PetalWidths = { 1f, 1f, 1f, 1f, 1f };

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
