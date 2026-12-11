using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct OctoboltClonePosePreset(
    int BodyFrameIndex,
    int LegFrameIndex,
    float FrontArmRot,
    Player.CompositeArmStretchAmount FrontArmStretch,
    float BackArmRot,
    Player.CompositeArmStretchAmount BackArmStretch,
    float LeanShear,
    float BodyTilt,
    float ScaleX,
    float ScaleY,
    float CrescentAngleOffset,
    float CrescentRadius
);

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

    public static readonly Color HotLavender = new(246, 224, 255);
    public static readonly Color ElectricViolet = new(182, 72, 255);
    public static readonly Color DeepIndigo = new(42, 16, 112);
    public static readonly Color CloneRimColor = new(246, 224, 255);
    public static readonly Color CloneBodyInk = new(42, 16, 112);

    // Phase A: Dash & Tsuba Glint (F31-F38)
    public const int DashTrailLifetime = 22;
    public const int StarGlintDuration = 10;
    public const float StarGlintHalfSize = 62f;
    public const float DashBeamHalfWidth = 13f;
    public const float DashEchoHalfWidth = 6.5f;
    public const float DashArrivalCrescentRadius = 68f;

    // Phase B: Suspended Clones (F38-F55)
    public const float CloneBodyAlpha = 0.78f;
    public const float CloneRimAlpha = 0.88f;
    public const float CloneRimOffsetPx = 1.35f;
    public const float CloneTintStrength = 0.80f;
    public const int CloneCollectionPulseTicks = 12;
    public const int CloneCollectionPopTicks = 10;
    public const float CloneCollectionStarHalfSize = 54f;

    // Phase C: Chained Collector & Sequential Consumption (F53-F67)
    public const int CollectorInitialHoldTicks = 18;
    public const int CollectorGatherTravelTicks = 12;
    public const int CollectorGatherPauseTicks = 4;
    public const int CollectorSlashGatherTravelTicks = 14;
    public const int CollectorSlashGatherPauseTicks = 5;
    public const int CollectorSpinLegTravelTicks = 14;
    public const int CollectorSpinLegPauseTicks = 6;
    public const int CollectorBonusTravelTicks = 11;
    public const int CollectorBonusPauseTicks = 3;
    public const int CollectorFinalLungeTravelTicks = 14;
    public const int CollectorIntervalTicks = 16;
    public const int FinaleTensionTicks = 14;
    public const int CollectorCloneBufferTicks = 36;
    public const int CollectorAfterimageCount = 3;
    public const float CollectorBeamHalfWidth = 8.0f;
    public const float CollectorSpinRingRadius = 78f;
    public const float CollectorSpinRingEllipseY = 0.42f;
    public const int CollectorSpinRingDuration = 20;
    public const float CollectorWaypointOvershootPx = 42f;

    // Phase D: Boss-Scale Shattered Cross-Rift Finale, Floating Portal Shards & Domain Resonance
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
    public const float RiftResonanceExpandTicks = 22f;
    public const float RiftResonanceCloseTicks = 24f;
    public const float RiftResonanceMaxRadius = 2600f;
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
    public const float RiftLightningTipHalfWidth = 3.2f;
    public const float RiftLightningArcHalfWidth = 2.4f;
    public const float RiftLightningBranchHalfWidth = 1.9f;
    public static readonly float[] RiftCameraPunches = [4.5f, 7.0f, 10.0f];
    public const float RiftCameraPunchMaxPx = 11f;
    public const float RiftCameraTaperStartPx = 450f;
    public const float RiftCameraTaperEndPx = 1500f;

    public static OctoboltClonePosePreset GetClonePose(byte variant, int direction, float gravDir)
    {
        float d = direction >= 0 ? 1f : -1f;
        float g = gravDir >= 0f ? 1f : -1f;
        return (variant % 3) switch
        {
            // 0: Low crouch-draw stance (F38-F43 lead-in)
            0 => new OctoboltClonePosePreset(
                BodyFrameIndex: 4,
                LegFrameIndex: 9,
                FrontArmRot: -d * 0.92f * g,
                FrontArmStretch: Player.CompositeArmStretchAmount.Full,
                BackArmRot: d * 0.58f * g,
                BackArmStretch: Player.CompositeArmStretchAmount.ThreeQuarters,
                LeanShear: d * 0.22f,
                BodyTilt: d * 0.14f,
                ScaleX: 1.05f,
                ScaleY: 0.92f,
                CrescentAngleOffset: -0.62f * d,
                CrescentRadius: 58f
            ),

            // 1: Mid-air reverse cross-slash stance
            1 => new OctoboltClonePosePreset(
                BodyFrameIndex: 2,
                LegFrameIndex: 5,
                FrontArmRot: -d * 2.15f * g,
                FrontArmStretch: Player.CompositeArmStretchAmount.Full,
                BackArmRot: -d * 0.32f * g,
                BackArmStretch: Player.CompositeArmStretchAmount.Quarter,
                LeanShear: -d * 0.14f,
                BodyTilt: -d * 0.16f,
                ScaleX: 1.02f,
                ScaleY: 1.00f,
                CrescentAngleOffset: 0.42f * d,
                CrescentRadius: 64f
            ),

            // 2: High forward blitz lunge stance
            _ => new OctoboltClonePosePreset(
                BodyFrameIndex: 5,
                LegFrameIndex: 14,
                FrontArmRot: -d * 1.48f * g,
                FrontArmStretch: Player.CompositeArmStretchAmount.Full,
                BackArmRot: d * 0.95f * g,
                BackArmStretch: Player.CompositeArmStretchAmount.Full,
                LeanShear: d * 0.28f,
                BodyTilt: d * 0.18f,
                ScaleX: 1.08f,
                ScaleY: 0.95f,
                CrescentAngleOffset: -0.08f * d,
                CrescentRadius: 68f
            ),
        };
    }
}
