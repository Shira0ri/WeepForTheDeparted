using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class RainbladeFlowerTuning
{
    internal const float MinDiameter = 48f;
    internal const float MaxDiameter = 160f;
    internal const float TargetDiameterScale = 1.25f;

    // Exact approved v11 2.50s (150t @ 60 tps) choreography baseline.
    internal const float TicksPerSecond = 60f;
    internal const float TotalTicks = 150f;
    internal const float TotalSeconds = TotalTicks / TicksPerSecond;
    internal const float DiamondPopPeakTick = 6f;
    internal const float PetalGrowEndTick = 16f;
    internal const float PetalFadeStartTick = 16f;
    internal const float PetalHalfGoneTick = 30f;
    internal const float DiamondPinchStartTick = 86f;
    internal const float DiamondNeedleAtTick = 126f;
    internal const float DiamondEndTick = 134f;
    internal const float PetalAlphaFadeStartTick = 140f;
    internal const float LightningEndTick = PetalHalfGoneTick;

    // Normalized phase ratios (scale proportionally with TotalDuration / animation speed).
    internal const float RevealRatio = PetalGrowEndTick / TotalTicks;
    internal const float BreakupRatio = PetalFadeStartTick / TotalTicks;
    internal const float LightningEndRatio = LightningEndTick / TotalTicks;
    internal const float DiamondEndRatio = DiamondEndTick / TotalTicks;

    // Seconds derived from the 1.0x (2.50s) baseline.
    internal const float RevealSeconds = PetalGrowEndTick / TicksPerSecond;
    internal const float BreakupSeconds = PetalFadeStartTick / TicksPerSecond;
    internal const float PetalTailSeconds = (TotalTicks - PetalFadeStartTick) / TicksPerSecond;
    internal const float CoreTailSeconds = (DiamondEndTick - PetalFadeStartTick) / TicksPerSecond;
    internal const float CoreFadeSeconds = (DiamondEndTick - DiamondNeedleAtTick) / TicksPerSecond;
    internal const float LightningEndSeconds = LightningEndTick / TicksPerSecond;

    // Petal scale, erosion & curl keyframes (v11).
    internal const float PetalStartScale = 0.72f;
    internal const float PetalDriftScale = 0.07f;
    internal const float PetalFadeInTicks = 1.5f;
    internal const float PetalBurnRampTicks = 2.0f;
    internal const float ErodeIdleFront = -0.10f;
    internal const float ErodeOpenStart = 0.18f;
    internal const float ErodeHalfGoneFront = 0.44f;
    internal const float ErodeEndFront = 1.04f;
    internal const float PetalCurlEarlyDegrees = 4.0f;
    internal const float PetalCurlLateDegrees = 6.5f;
    internal const float PetalBaseTiltDegrees = 18.0f;

    // Diamond pop, recoil, pinch & snap keyframes (v11).
    internal const float DiamondStartScale = 0.08f;
    internal const float DiamondPopPeakScale = 2.35f;
    internal const float DiamondPopGrowPower = 2.1f;
    internal const float DiamondRecoilPower = 2.2f;
    internal const float DiamondAlphaFadeInTicks = 0.8f;
    internal const float DiamondFlashPeakStart = 0.50f;
    internal const float DiamondFlashPeakDrop = 0.40f;
    internal const float DiamondFlashRecoilStart = 0.70f;
    internal const float DiamondFlashRecoilPower = 1.6f;
    internal const float DiamondPinchSmoothWeight = 0.35f;
    internal const float DiamondPinchPower = 1.85f;
    internal const float DiamondPinchMinX = 0.045f;
    internal const float DiamondPinchStretchY = 0.30f;
    internal const float DiamondPinchStretchPower = 1.2f;
    internal const float DiamondSnapMinX = 0.001f;
    internal const float DiamondSnapMinY = 0.02f;
    internal const float DiamondSnapShrinkY = 0.80f;

    // Backing void halo (v11).
    internal const float HaloFadeInTicks = 2.5f;
    internal const float HaloPeakAlpha = 0.76f;
    internal const float BackingScale = 1.38f;

    internal const float LockStartRadius = 1.25f;
    internal const float LockEndRadius = 0.45f;
    internal const float LockWidth = 1.1f;
    internal const int LockSegments = 48;
    internal const float SeamIntensity = 0.4f;

    // Texture metrics matching Tools/generate_rainblade_petal.py output dimensions.
    internal const float CoreRadiusScale = 0.075f;
    internal const float CoreHaloScale = 1.45f;
    internal const float CoreTextureSize = 256f;
    internal const float CoreDiameterRatio = 0.42f;
    internal const float CoreFlashDrawThreshold = 0.02f;
    internal const float CoreFlashAlphaScale = 0.95f;
    internal const float PetalVariantHeight = 210f;
    internal const float PetalTextureLength = 233f;
    internal const float PetalTextureRootX = 13f;
    internal const float PetalTextureRootY = 105f;
    internal const float PetalGlowAlpha = 0.88f;

    // All 5 petals draw at equal 1.0x scale on a subtle slash-compressed plane.
    internal const float PlaneCompression = 0.94f;
    internal const float PetalDepthShade = 0f;
    internal const int BackPetalCount = 0;
    internal const float BackPetalScale = 1f;
    internal const float BackPetalValue = 1f;
    internal const float BackPetalGlow = 1f;

    // Per-petal organic dissolve stagger & noise seed offsets (matches render_pacing_preview.py).
    internal static readonly float[] PetalErodeOffsets =
    {
        -0.055f,
        0.045f,
        -0.025f,
        0.060f,
        -0.040f,
    };
    internal static readonly float[] PetalNoiseSeeds = { 0.11f, 0.37f, 0.63f, 0.89f, 1.17f };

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
    internal const float TendrilExitStart = 0.35f;
    internal const float TendrilWhipAngle = 0.18f;
    internal const float TendrilWhipReach = 0.32f;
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
    internal static readonly float FlowerTiltMax = MathHelper.ToRadians(8f);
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
    internal const float TendrilDurationSeconds = PetalTailSeconds,
        TendrilMinDurationSeconds = 0.06f,
        TendrilSproutStartScale = 0.65f;
    internal const float TendrilRoot = 0.42f,
        TendrilDetachedRoot = 1.15f;
    internal const float RootDetachStart = 0.25f,
        RootDetachEnd = 0.85f;
    internal const float TendrilExpand = 1f,
        TendrilExpandRise = 0.25f;
    internal const float TendrilMinKink = 0.08f,
        TendrilMaxKink = 0.18f,
        TendrilTremor = 0.026f,
        TendrilTremorSpeed = 78f,
        TendrilTremorStep = 2.3f;
    internal const float TendrilMinWidth = 0.065f,
        TendrilMaxWidth = 0.105f,
        TendrilTipTaper = 0.80f;
    internal const float TendrilSproutEnd = 0.12f;
    internal const float TendrilErosionStart = 0.42f,
        TendrilErosionEnd = 0.90f,
        TendrilErosionPositionBias = 0.25f;
    internal const float TendrilFadeStart = 0.45f,
        InkFadeStart = 0.45f;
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
    internal const float LightningFadeOutStart = 0.72f;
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
