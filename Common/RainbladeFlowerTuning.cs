using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class RainbladeFlowerTuning
{
    internal const float MinDiameter = 48f;
    internal const float MaxDiameter = 160f;
    internal const float TargetDiameterScale = 1.25f;

    // 2.50s (150t @ 60 tps) choreography baseline.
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
    internal const float PostDiamondLockoutSeconds = 0.30f;
    internal const float PostDiamondLockoutTicks = PostDiamondLockoutSeconds * TicksPerSecond;
    internal const float BladesongDurationScale = 0.65f;
    internal const float PetalAlphaFadeStartTick = 140f;
    internal const float LightningEndTick = PetalHalfGoneTick;
    internal const float TendrilEndTick = PetalHalfGoneTick;

    // Petal scale, erosion & curl keyframes.
    internal const float PetalStartScale = 0.72f;
    internal const float PetalDriftScale = 0.07f;
    internal const float PetalFadeInTicks = 1.5f;
    internal const float PetalBurnRampTicks = 2.0f;
    internal const float ErodeOpenStart = 0.18f;
    internal const float ErodeHalfGoneFront = 0.44f;
    internal const float ErodeEndFront = 1.04f;
    internal const float PetalCurlEarlyDegrees = 4.0f;
    internal const float PetalCurlLateDegrees = 6.5f;
    internal const float PetalBaseTiltDegrees = 18.0f;

    // Diamond pop, recoil, pinch & snap keyframes.
    internal const float DiamondStartScale = 0.08f;
    internal const float DiamondPopPeakScale = 2.35f;
    internal const float DiamondPopGrowPower = 2.1f;
    internal const float DiamondRecoilPower = 2.2f;
    internal const float DiamondAlphaFadeInTicks = 0.8f;
    internal const float DiamondFlashPeakStart = 0.50f;
    internal const float DiamondFlashPeakDrop = 0.60f;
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

    // Backing void halo.
    internal const float HaloFadeInTicks = 2.5f;
    internal const float HaloPeakAlpha = 0.76f;
    internal const float BackingScale = 1.38f;
    internal const float MinDrawAlpha = 0.01f;

    // Directional sumi-e ink splash behind the flower along SlashAngle.
    internal const float InkSplashTextureWidth = 384f;
    internal const float InkSplashTextureHeight = 224f;
    internal const float InkSplashOriginX = 107.52f;
    internal const float InkSplashOriginY = 112f;
    internal const int InkSplashVariants = 3;
    internal const float InkSplashLengthScale = 3.85f;
    internal const float InkSplashFadeInTicks = 1.2f;
    internal const float InkSplashBurstEndTick = 5f;
    internal const float InkSplashFadeStartTick = 26f;
    internal const float InkSplashFadeEndTick = 115f;
    internal const float InkSplashPeakAlpha = 0.92f;
    internal const float InkSplashStartScaleX = 0.24f;
    internal const float InkSplashStartScaleY = 0.62f;
    internal const float InkSplashDriftScaleX = 0.14f;
    internal const float InkSplashForwardOffset = 0.14f;
    internal static readonly float InkSplashAngleJitter = MathHelper.ToRadians(4f);
    internal const int InkDropletMinCount = 6;
    internal const int InkDropletMaxCount = 9;
    internal static readonly float InkDropletConeHalfAngle = MathHelper.ToRadians(30f);
    internal const float InkDropletStartRadius = 0.36f;
    internal const float InkDropletMinReach = 1.45f;
    internal const float InkDropletMaxReach = 2.75f;
    internal const float InkDropletMinRadius = 0.028f;
    internal const float InkDropletMaxRadius = 0.062f;
    internal const float InkDropletMinSpeedBias = 0.85f;
    internal const float InkDropletMaxSpeedBias = 1.25f;
    internal const float InkDropletBurstEndTick = 18f;
    internal const float InkDropletRimOpacity = 0.26f;
    internal const float InkDropletRimScale = 1.45f;

    internal const float LockStartRadius = 1.25f;
    internal const float LockEndRadius = 0.45f;
    internal const float LockWidth = 1.1f;
    internal const int LockSegments = 48;
    internal const float SeamIntensity = 0.4f;

    // Texture metrics matching Tools/generate_rainblade_petal.py output dimensions.
    internal const float CoreHaloScale = 1.45f;
    internal const float CoreTextureSize = 256f;
    internal const float CoreDiameterRatio = 0.42f;
    internal const float CoreDiamondHalfWidthRatio = 0.50f;
    internal const float CoreFlashDrawThreshold = 0.02f;
    internal const float CoreFlashAlphaScale = 0.95f;
    internal const float PetalVariantHeight = 210f;
    internal const float PetalTextureLength = 233f;
    internal const float PetalTextureRootX = 13f;
    internal const float PetalTextureRootY = 105f;
    internal const float PetalGlowAlpha = 0.88f;

    internal const float PlaneCompression = 0.94f;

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
    internal const float Rainblade1HoldScale = 1f;
    internal const float Rainblade2HoldScale = 1f;
    internal const float Rainblade3HoldScale = 1f;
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
    internal const float TendrilForkMinAngle = 0.35f,
        TendrilForkMaxAngle = 0.65f;
    internal const float BoltForkMinAngle = 0.30f,
        BoltForkMaxAngle = 0.60f;
    internal const float ForkMinLength = 0.22f,
        ForkMaxLength = 0.42f;
    internal const float NeedleMinEndRadius = 1.6f,
        NeedleMaxEndRadius = 2.4f;
    internal const float ValleyAngle = 36f,
        ValleyJitter = 12f;

    // Fast anchored black-crimson lightning tendrils (grow out & retract from root by halfway).
    internal const float TendrilMinReach = 1.55f,
        TendrilMaxReach = 2.35f;
    internal const float TendrilRoot = 0.42f;
    internal const float TendrilStartDelayMax = 0.10f;
    internal const float TendrilMinEndPhase = 0.72f,
        TendrilMaxEndPhase = 1.00f;
    internal const float TendrilGrowEnd = 0.18f;
    internal const float TendrilRetractStart = 0.32f;
    internal const float TendrilForkGrowSpan = 0.34f,
        TendrilForkRetractSpan = 0.25f;
    internal const float TendrilMinKink = 0.08f,
        TendrilMaxKink = 0.18f,
        TendrilTremor = 0.018f,
        TendrilJitterHz = 32f,
        TendrilTremorStep = 2.3f;
    internal const float TendrilMinWidth = 0.062f,
        TendrilMaxWidth = 0.098f,
        TendrilTipTaper = 0.80f,
        TendrilAgeTaper = 0.40f;
    internal const float TendrilFadeStart = 0.70f,
        InkFadeStart = 0.72f;
    internal const float ForkWidth = 0.55f;
    internal const float BloomWidth = 1.8f,
        BloomOpacity = 0.38f;
    internal const float RimWidth = 1.30f,
        InkWidth = 0.72f,
        InkOpacity = 1f;

    // Fast anchored electric bolts (grow out & retract from root by halfway).
    internal const float BoltMinRoot = 0.44f,
        BoltMaxRoot = 0.58f;
    internal const float BoltMinReach = 1.75f,
        BoltMaxReach = 2.50f;
    internal const float BoltStartDelayMax = 0.08f;
    internal const float BoltMinEndPhase = 0.62f,
        BoltMaxEndPhase = 0.94f;
    internal const float BoltGrowEnd = 0.16f;
    internal const float BoltRetractStart = 0.28f;
    internal const float BoltForkGrowSpan = 0.32f,
        BoltForkRetractSpan = 0.24f;
    internal const float BoltMinKink = 0.07f,
        BoltMaxKink = 0.15f,
        BoltCurve = 0.10f;
    internal const float BoltTremor = 0.015f,
        BoltJitterHz = 36f,
        BoltTremorStep = 2.1f;
    internal const float BoltFlickerSpeed = 130f,
        BoltFlickerMin = 0.72f;
    internal const float BoltWidth = 0.018f,
        BoltTaper = 0.72f,
        BoltAgeTaper = 0.45f;
    internal const float BoltMinimumWidth = 1.25f,
        BoltGlowWidth = 3.2f;
    internal const float LightningFadeOutStart = 0.68f;
    internal const float ColorWarmEnd = 0.22f,
        ColorRedEnd = 0.60f;
    internal const float NeedleEnd = 0.18f,
        NeedleStartRadius = 0.50f;
    internal const float NeedleWidth = 0.012f;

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

    internal static float DiameterScale(byte variant) =>
        variant switch
        {
            1 => Rainblade1DiameterScale,
            2 => Rainblade2DiameterScale,
            3 => Rainblade3DiameterScale,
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
