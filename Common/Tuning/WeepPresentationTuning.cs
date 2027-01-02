using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common;

internal static class WeepAudioTuning
{
    internal const float MultiplayerCycleWhooshBasePitch = -0.05f;
    internal const float MultiplayerCycleWhooshVariantPitch = 0.014f;
    internal const float MultiplayerCycleWhooshVolume = 0.55f;
    internal const float MultiplayerCycleHitPitch = 0.02f;
    internal const float MultiplayerCycleHitVolume = 0.5f;
    internal const float CycleWhooshBasePitch = 0.05f;
    internal const float CycleWhooshEscalationPitch = 0.16f;
    internal const float CycleWhooshVolume = 0.55f;
    internal const float CycleTraversalPitch = 0.22f;
    internal const float CycleTraversalVolume = 0.42f;
    internal const float CycleHitBasePitch = 0.05f;
    internal const float CycleHitEscalationPitch = 0.10f;
    internal const float CycleHitVolume = 0.48f;
    internal const float DashHitBasePitch = -0.05f;
    internal const float DashHitChargePitch = 0.08f;
    internal const float ThunderStrikeBasePitch = 0.15f;
    internal const float ThunderStrikePitchJitterMin = -0.10f;
    internal const float ThunderStrikePitchJitterMax = 0.15f;
    internal const float ThunderStrikeVolume = 0.80f;
    internal const float ThunderChainCrackleBasePitch = 0.35f;
    internal const float ThunderChainCracklePitchStep = 0.14f;
    internal const float ThunderChainCrackleVolume = 0.34f;
}

internal static class WeepDistortionTuning
{
    internal const int RingSegments = 24;
    internal const float RingThickness = 18f;
    internal const float ScreenBreakRadiusScale = 0.65f;
    internal const float ScreenBreakThickness = 5f;
    internal const float Strength = 0.32f;
    internal const float PlayerRadius = 55f;
    internal const float UltimateRadius = 100f;
    internal const float KnotRadius = 64f;
    internal const float Half = 0.5f;
    internal const float Diameter = 2f;
}

internal static class WeepEntityChainTuning
{
    internal const int HighKnotStacks = 6;
    internal const float KnotStrength = 0.7f;
}

internal static class WeepMistTuning
{
    internal const float DomainDensity = 0.35f;
    internal const float DomainBandHeight = 0.18f;
    internal const float FissureDensity = 0.3f;
    internal const float FissureRadiusScale = 1.2f;
    internal const float WorldLighting = 0.8f;
    internal const int MaskStrips = 32;
    internal static readonly Vector3 DomainColor = new(0.6f, 0.08f, 0.15f);
    internal static readonly Vector3 FissureColor = new(0.45f, 0.08f, 0.7f);
    internal static readonly Vector3 LightDirection = new(0.2f, -0.8f, 0.5f);
}

internal static class WeepPalette
{
    internal static readonly Color AcheronScarlet = new(238, 26, 56);
    internal static readonly Color NihilityViolet = new(165, 35, 235);
    internal static readonly Color HotWhite = new(255, 246, 242);
}

internal static class NaughtSureHitDebugTuning
{
    public static readonly Color RailDim = new(235, 235, 245, 245);
    public static readonly Color RailActive = new(255, 255, 255, 245);
    public static readonly Color PointBlank = new(255, 230, 80, 180);
    public static readonly Color PrecisionTarget = new(70, 255, 100, 230);
    public static readonly Color DomainTarget = new(40, 220, 255, 230);
    public static readonly Color RejectedTarget = new(255, 55, 55, 220);
    public static readonly Color HitTarget = new(155, 155, 155, 200);
    public const float DimAlpha = 0.32f;
    public const float CheckAgeTolerance = 0.01f;
    public const float RailLineWidth = 2f;
    public const float ActiveLineWidth = 3f;
    public const float HitboxLineWidth = 2f;
    public const float PointBlankLineWidth = 2f;
    public const int CircleSegments = 36;
}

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
