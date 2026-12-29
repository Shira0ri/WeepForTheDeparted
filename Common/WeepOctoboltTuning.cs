using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Single source of truth for Octobolt Flash RMB visual palette, timings,
/// clone pose presets, and Cross-Rift scaling constants.
/// </summary>
internal static class WeepOctoboltTuning
{
    // Pure Octobolt Violet-Indigo-White Palette (HDR linear vectors for shaders + SDR Colors for particles/rims)
    public static readonly Vector3 ColHotVec = new(1.70f, 1.55f, 2.00f);
    public static readonly Vector3 ColBrightVec = new(0.92f, 0.28f, 1.80f);
    public static readonly Vector3 ColDeepVec = new(0.38f, 0.06f, 0.90f);
    public static readonly Vector3 ColAbyssVec = new(0.03f, 0.008f, 0.09f);

    public static readonly Vector3 LightningHotVec = new(1.00f, 0.95f, 1.00f);
    public static readonly Vector3 LightningBrightVec = new(0.76f, 0.32f, 1.00f);
    public static readonly Vector3 LightningDeepVec = new(0.36f, 0.10f, 0.88f);
    public static readonly Vector3 LightningDarkVec = new(0.06f, 0.02f, 0.16f);
    public static readonly Vector3 LightningGlintVec = new(0.92f, 0.72f, 1.00f);

    public static readonly Vector3 DomainLightningHotVec = new(1.00f, 0.94f, 0.95f);
    public static readonly Vector3 DomainLightningBrightVec = new(1.00f, 0.18f, 0.34f);
    public static readonly Vector3 DomainLightningDeepVec = new(0.62f, 0.04f, 0.16f);
    public static readonly Vector3 DomainLightningDarkVec = new(0.14f, 0.01f, 0.04f);
    public static readonly Vector3 DomainLightningGlintVec = new(1.00f, 0.58f, 0.66f);

    public static readonly Color HotLavender = new(246, 224, 255);
    public static readonly Color ElectricViolet = new(182, 72, 255);
    public static readonly Color DeepIndigo = new(42, 16, 112);
    public static readonly Color CloneRimColor = new(246, 224, 255);
    public static readonly Color CloneBodyInk = new(42, 16, 112);
    public static readonly Color ChromaticMagenta = new(217, 70, 239);
    public static readonly Color ChromaticCyan = new(96, 165, 250);
    public static readonly Color DomainCloneBodyInk = new(92, 10, 26);
    public static readonly Color DomainChromaticCrimson = new(255, 42, 85);
    public static readonly Color DomainChromaticBone = new(255, 220, 228);

    public static Color GetCloneBodyInk(bool domainRed) =>
        domainRed ? DomainCloneBodyInk : CloneBodyInk;

    public static Color GetHotRim(bool domainRed) =>
        domainRed ? NaughtDomainAttackTuning.WhiteHot : HotLavender;

    public static void GetChromaticSplitColors(bool domainRed, out Color left, out Color right)
    {
        left = domainRed ? DomainChromaticCrimson : ChromaticMagenta;
        right = domainRed ? DomainChromaticBone : ChromaticCyan;
    }

    // Phase A: Dash & Tsuba Glint (F31-F38)
    public const int DashDuration = 7;
    public const int DashTrailLifetime = 20;
    public const int StarGlintDuration = 10;
    public const float StarGlintHalfSize = 62f;
    public const float DashBeamHalfWidth = 17f;

    // Phase B: Suspended Clones (F38-F55)
    public const int ClonePoseCount = 6;
    public const int CloneSpawnChromaticTicks = 14;
    public const float CloneSpawnChromaticOffsetPx = 14f;
    public const float CloneBodyAlpha = 0.78f;
    public const float CloneRimAlpha = 0.88f;
    public const float CloneRimOffsetPx = 1.35f;
    public const float CloneTintStrength = 0.80f;
    public const int CloneCollectionPulseTicks = 12;
    public const int CloneCollectionPopTicks = 12;
    public const int CloneCollectionFlashTicks = 3;
    public const int CloneCollectionSplitTicks = 9;
    public const float CloneCollectionSplitOffsetPx = 28f;
    public const int CloneShatterSparkCount = 16;
    public const int CloneLaunchSparkCount = 10;
    public const float CloneCollectionStarHalfSize = 72f;
    public const float CloneCollectionCrescentRadius = 78f;
    public const float CloneCollectionCrescentArcSpan = 3.8f;
    public const float CloneCollectionCrescentThick = 0.22f;
    public const float CloneCollectionCrescentEllipseY = 0.42f;

    // Phase C: Continuous-Flow First-Clone Collection
    public const int CollectorInitialHoldTicks = 60;
    public const int CollectorFlowTravelTicks = 15;
    public const int CollectorOpenSlashTicks = 12;
    public const int FinaleTensionTicks = 8;
    public const int CollectorCloneBufferTicks = 36;
    public const int CollectorAfterimageCount = 4;
    public const int CollectorLaunchFlashTicks = 2;
    public const int CollectorLaunchGlintTicks = 9;
    public const float CollectorLaunchStarHalfSize = 66f;
    public const int CollectorLightningFadeTicks = 6;
    public const float CollectorLightningHalfWidth = 9.0f;
    public const float CollectorLightningBranchHalfWidth = 5.4f;
    public const float CollectorArcCompanionHalfWidth = 5.2f;
    public const float LightningCoreWidth = 0.21f;
    public const float LightningCrackAmp = 0.11f;
    public const float LightningDarkEdge = 0.78f;
    public const float LightningMiterLimit = 1.85f;
    public const float LightningJitterRatio = 0.21f;
    public const float LightningMinAmpPx = 11f;
    public const float LightningMaxAmpPx = 46f;
    public const float LightningJitterDecay = 0.56f;
    public const float CollectorTargetCutHalfLen = 155f;
    public const float CollectorTargetCutMaxHalfLen = 240f;
    public const float CollectorTargetCutHalfWidth = 13.5f;
    public const float CollectorTargetCutMaxHalfWidth = 17.5f;
    public const int CollectorTargetGlintTicks = 9;
    public const float CollectorTargetGlintMinHalfSize = 50f;
    public const float CollectorTargetGlintMaxHalfSize = 80f;
    public const int CollectorFinalCrescentTicks = 12;
    public const float CollectorFinalCrescentRadius = 185f;
    public const float CollectorFinalCrescentArcSpan = 4.45f;
    public const float CollectorFinalCrescentThick = 0.16f;
    public const float CollectorFinalCrescentEllipseY = 0.42f;
    public const int CollectorSeamSnapTicks = 8;
    public const float CollectorFlowEasePower = 2.8f;
    public const float CollectorChromaticMergeStartU = 0.58f;
    public const float CollectorChromaticMergeOffsetPx = 15f;
    public const float CollectorFollowThroughDriftPx = 18f;

    // Phase D: Boss-Scale Shattered Cross-Rift Finale & Floating Portal Shards
    public const int RiftImpactTicks = 6;
    public const int RiftPortalStartTick = 5;
    public const int RiftRipOpenEndTick = 18;
    public const int RiftCollapseStartTick = 94;
    public const int RiftLifetime = 120;
    public const int RiftShockwaveStartTick = 6;
    public const int RiftShockwaveDuration = 20;
    public const int RiftCollapseGlintStartTick = 110;
    public const float RiftShardImplodeDuration = 15f;
    public const float RiftShardImplodeStagger = 3.5f;
    public const int RiftVignetteTicks = 5;
    public const float RiftVignetteMaxAlpha = 0.44f;
    public const float RiftDomainFadeRate = 0.14f;
    public static readonly float[] RiftVisualHalfSizes = [260f, 330f, 410f];
    public static readonly int[] RiftShardCounts = [10, 13, 16];
    public static readonly int[] RiftShardArcCounts = [2, 3, 4];
    public const float RiftPrimaryArmAngle = 0.62f;
    public const float RiftSecondaryArmAngle = -0.92f;
    public static readonly float[] RiftArmTipRatios = [0.98f, 0.89f, 0.91f, 0.93f];
    public const float RiftParallaxFactor = 0.30f;
    public const float RiftParallaxMaxShiftX = 0.28f;
    public const float RiftParallaxMaxShiftY = 0.16f;
    public const float RiftShardShadowPadPx = 3.5f;
    public const float RiftLightningTipHalfWidth = 8.4f;
    public const float RiftLightningArcHalfWidth = 6.8f;
    public const float RiftLightningBranchHalfWidth = 4.6f;
    public const float RiftLightningArcBranchHalfWidth = 3.8f;
    public static readonly float[] RiftCameraPunches = [4.5f, 7.0f, 10.0f];
    public const float RiftCameraPunchMaxPx = 11f;
    public const int RiftCameraRumbleTicks = 14;
    public const float RiftCameraTaperStartPx = 450f;
    public const float RiftCameraTaperEndPx = 1500f;

    public static OctoboltClonePosePreset GetClonePose(byte variant, int direction, float gravDir)
    {
        float d = direction >= 0 ? 1f : -1f;
        float g = gravDir >= 0f ? 1f : -1f;
        int idx = variant % ClonePoseCount;
        return idx switch
        {
            // 0: Low crouch-draw stance
            0 => new(
                4,
                9,
                -d * 0.92f * g,
                Player.CompositeArmStretchAmount.Full,
                d * 0.58f * g,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                d * 0.22f,
                d * 0.14f,
                1.05f,
                0.92f,
                -0.62f * d,
                58f
            ),
            // 1: Mid-air reverse cross-slash stance
            1 => new(
                2,
                5,
                -d * 2.15f * g,
                Player.CompositeArmStretchAmount.Full,
                -d * 0.32f * g,
                Player.CompositeArmStretchAmount.Quarter,
                -d * 0.14f,
                -d * 0.16f,
                1.02f,
                1.00f,
                0.42f * d,
                64f
            ),
            // 2: High forward blitz lunge stance
            2 => new(
                5,
                14,
                -d * 1.48f * g,
                Player.CompositeArmStretchAmount.Full,
                d * 0.95f * g,
                Player.CompositeArmStretchAmount.Full,
                d * 0.28f,
                d * 0.18f,
                1.08f,
                0.95f,
                -0.08f * d,
                68f
            ),
            // 3: Low sweeping backhand stance
            3 => new(
                3,
                12,
                d * 0.65f * g,
                Player.CompositeArmStretchAmount.Full,
                -d * 1.25f * g,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                -d * 0.26f,
                -d * 0.12f,
                1.06f,
                0.90f,
                0.92f * d,
                62f
            ),
            // 4: Overhead descending cleave stance
            4 => new(
                1,
                7,
                -d * 2.75f * g,
                Player.CompositeArmStretchAmount.Full,
                -d * 2.10f * g,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                d * 0.12f,
                -d * 0.10f,
                0.98f,
                1.06f,
                -1.18f * d,
                70f
            ),
            // 5: Airborne drop-slash stance
            _ => new(
                5,
                5,
                d * 1.35f * g,
                Player.CompositeArmStretchAmount.Full,
                -d * 0.85f * g,
                Player.CompositeArmStretchAmount.Full,
                d * 0.32f,
                d * 0.22f,
                1.04f,
                0.96f,
                1.42f * d,
                66f
            ),
        };
    }
}
