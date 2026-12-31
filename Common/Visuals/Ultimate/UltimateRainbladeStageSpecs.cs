using System;
using System.Runtime.InteropServices;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateRainbladeStageSpecs
{
    internal enum PreemptiveMode : byte
    {
        None = 0,
        ThreePartDash = 1,
        ContinuousDrop = 2,
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RippleSpec(
        float Radius,
        int Duration,
        float Alpha,
        bool DoubleRing
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct BladeSpec(
        UltCoord3D HandOffset,
        UltCoord3D DirStart,
        UltCoord3D DirEnd,
        UltCoord3D DirFallback,
        float LengthMult,
        UltCoord3D Normal,
        bool ScreenSpace,
        bool NormalizeDir
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RibbonSpec(
        UltCoord3D Center,
        UltCoord3D AxisU,
        UltCoord3D AxisV,
        float StartDeg,
        float EndDeg,
        float RadiusStart,
        float RadiusEnd,
        float WidthStart,
        float WidthEnd,
        float ZBiasEnd,
        float Thick,
        float Seed,
        int MaxAge,
        float Opacity,
        float RazorWiden,
        float DepthDimBias
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct CoilSpec
    {
        public bool HasRipple { get; init; }
        public RippleSpec Ripple { get; init; }
        public bool FromStageStartPos { get; init; }
        public bool EaseOut { get; init; }
        public int DrawDirSign { get; init; }
        public bool LeanFromStageStart { get; init; }
        public float LeanStart { get; init; }
        public float LeanEnd { get; init; }
        public float TiltStart { get; init; }
        public float TiltEnd { get; init; }
        public float SquashStart { get; init; }
        public float SquashEnd { get; init; }
        public float GlowBase { get; init; }
        public float GlowSpan { get; init; }
        public BladeSpec Blade { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct DashSpec
    {
        public int DrawDirSign { get; init; }
        public float LeanStart { get; init; }
        public float LeanEnd { get; init; }
        public float TiltPeak { get; init; }
        public bool TiltUseSin { get; init; }
        public float WidthScale { get; init; }
        public float SquashStart { get; init; }
        public float SquashEnd { get; init; }
        public float StretchPeak { get; init; }
        public int EchoCount { get; init; }
        public float EchoAlpha { get; init; }
        public int SprayCount { get; init; }
        public float WhipScale { get; init; }
        public float WhipOffset { get; init; }
        public float Glow { get; init; }
        public BladeSpec Blade { get; init; }
        public RibbonSpec Ribbon { get; init; }
        public RippleSpec RibbonRipple { get; init; }
        public bool RibbonRippleAtCoil { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct ZanshinSpec
    {
        public int DrawDirSign { get; init; }
        public float LeanStart { get; init; }
        public float LeanEnd { get; init; }
        public float TiltStart { get; init; }
        public float TiltEnd { get; init; }
        public float WidthScale { get; init; }
        public float SquashStart { get; init; }
        public float SquashEnd { get; init; }
        public float GlowStart { get; init; }
        public float GlowEnd { get; init; }
        public BladeSpec Blade { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct RainbladeStageSpec
    {
        public PreemptiveMode Preemptive { get; init; }
        public float PreEndU { get; init; }
        public float PreEndZ { get; init; }
        public RippleSpec PreRipple { get; init; }
        public float PreRibbonCenterFwdScale { get; init; }
        public RibbonSpec PreRibbon { get; init; }
        public bool CoilUsesPreFwd { get; init; }
        public float CoilPreFwdScale { get; init; }
        public UltCoord3D CoilPos { get; init; }
        public UltCoord3D ApexPos { get; init; }
        public UltCoord3D ZanshinEndPos { get; init; }
        public CoilSpec Coil { get; init; }
        public DashSpec Dash { get; init; }
        public ZanshinSpec Zanshin { get; init; }
    }

    private static readonly RainbladeStageSpec[] Stages =
    [
        CreateStage1(),
        CreateStage2(),
        CreateStage3(),
    ];

    internal static ref readonly RainbladeStageSpec Get(int stageIndex)
    {
        if ((uint)stageIndex >= (uint)Stages.Length)
            throw new ArgumentOutOfRangeException(nameof(stageIndex), stageIndex, null);

        return ref Stages[stageIndex];
    }

    private static RainbladeStageSpec CreateStage1() =>
        new()
        {
            Preemptive = PreemptiveMode.ThreePartDash,
            PreEndU = -6f,
            PreEndZ = -215f,
            PreRipple = new(95f, 24, 0.55f, DoubleRing: false),
            PreRibbonCenterFwdScale = 0.78f,
            PreRibbon = new(
                new(0f, -3f, -85f),
                new(0.86f, -0.05f, 0.50f),
                new(-0.48f, 0.08f, 0.87f),
                30f,
                -140f,
                140f,
                180f,
                46f,
                62f,
                -95f,
                0.48f,
                0.17f,
                0,
                0.82f,
                0.24f,
                0.14f
            ),
            CoilUsesPreFwd = true,
            CoilPreFwdScale = 0.72f,
            CoilPos = new(0f, -12f, -230f),
            ApexPos = new(40f, 2f, 166f),
            ZanshinEndPos = new(44f, -6f, 160f),
            Coil = new()
            {
                HasRipple = true,
                Ripple = new(110f, 26, 0.60f, DoubleRing: true),
                DrawDirSign = -1,
                LeanStart = 0.18f,
                LeanEnd = -0.34f,
                TiltStart = -0.06f,
                TiltEnd = -0.06f,
                SquashStart = 0.88f,
                SquashEnd = 0.82f,
                GlowBase = 0.55f,
                GlowSpan = 0.25f,
                Blade = new(
                    new(-4f, -6f, -6f),
                    new(-0.88f, -0.18f, -0.44f),
                    default,
                    default,
                    1f,
                    new(0f, 0.9f, 0.35f),
                    ScreenSpace: false,
                    NormalizeDir: false
                ),
            },
            Dash = CreateStage1Dash(),
            Zanshin = new()
            {
                DrawDirSign = 1,
                LeanStart = 0.46f,
                LeanEnd = 0.22f,
                TiltStart = 0.08f,
                TiltEnd = 0.02f,
                WidthScale = 1f,
                SquashStart = 0.88f,
                SquashEnd = 0.92f,
                GlowStart = 0.85f,
                GlowEnd = 0.38f,
                Blade = new(
                    new(8f, -3f, 8f),
                    new(0.92f, 0.08f, 0.38f),
                    new(0.76f, -0.14f, -0.63f),
                    new(0.8f, -0.1f, -0.5f),
                    1f,
                    new(0.2f, 0.92f, -0.32f),
                    ScreenSpace: true,
                    NormalizeDir: true
                ),
            },
        };

    private static DashSpec CreateStage1Dash() =>
        new()
        {
            DrawDirSign = 1,
            LeanStart = -0.15f,
            LeanEnd = 0.46f,
            TiltPeak = 0.08f,
            TiltUseSin = false,
            WidthScale = 1.08f,
            SquashStart = 0.90f,
            SquashEnd = 0.90f,
            StretchPeak = 1.55f,
            EchoCount = 3,
            EchoAlpha = 0.65f,
            SprayCount = 3,
            WhipScale = 1.18f,
            WhipOffset = 0.12f,
            Glow = 1.05f,
            Blade = new(
                new(10f, -2f, 14f),
                new(-0.85f, -0.10f, -0.48f),
                new(0.92f, 0.08f, 0.38f),
                new(1f, 0f, 0.4f),
                1.06f,
                new(0f, 0.94f, -0.34f),
                ScreenSpace: true,
                NormalizeDir: true
            ),
            Ribbon = new(
                new(18f, -2f, 20f),
                new(0.88f, -0.04f, 0.47f),
                new(-0.45f, 0.12f, 0.89f),
                -140f,
                28f,
                175f,
                245f,
                76f,
                132f,
                148f,
                0.62f,
                0.31f,
                26,
                1.0f,
                0.48f,
                0f
            ),
            RibbonRipple = new(190f, 34, 0.85f, DoubleRing: true),
            RibbonRippleAtCoil = false,
        };

    private static RainbladeStageSpec CreateStage2() =>
        new()
        {
            Preemptive = PreemptiveMode.ContinuousDrop,
            PreEndU = -68f,
            PreEndZ = 172f,
            PreRipple = new(110f, 24, 0.60f, DoubleRing: false),
            PreRibbonCenterFwdScale = 0.74f,
            PreRibbon = new(
                new(0f, -38f, 118f),
                new(0.86f, -0.30f, 0.41f),
                new(-0.32f, -0.78f, 0.54f),
                -85f,
                42f,
                135f,
                175f,
                48f,
                64f,
                48f,
                0.48f,
                0.53f,
                0,
                0.84f,
                0.28f,
                0f
            ),
            CoilPos = new(38f, -76f, 174f),
            ApexPos = new(-22f, 136f, -295f),
            ZanshinEndPos = new(-24f, 138f, -298f),
            Coil = new()
            {
                HasRipple = true,
                Ripple = new(130f, 28, 0.68f, DoubleRing: true),
                DrawDirSign = -1,
                LeanStart = 0.30f,
                LeanEnd = 0.14f,
                TiltStart = 0f,
                TiltEnd = -0.10f,
                SquashStart = 0.80f,
                SquashEnd = 0.76f,
                GlowBase = 0.60f,
                GlowSpan = 0.25f,
                Blade = new(
                    new(4f, -8f, 8f),
                    new(0.78f, -0.45f, 0.42f),
                    default,
                    default,
                    1f,
                    new(0f, 0.9f, 0.3f),
                    ScreenSpace: true,
                    NormalizeDir: false
                ),
            },
            Dash = CreateStage2Dash(),
            Zanshin = new()
            {
                DrawDirSign = -1,
                LeanStart = -0.38f,
                LeanEnd = -0.22f,
                TiltStart = -0.20f,
                TiltEnd = -0.10f,
                WidthScale = 1f,
                SquashStart = 1.04f,
                SquashEnd = 0.96f,
                GlowStart = 0.85f,
                GlowEnd = 0.42f,
                Blade = new(
                    new(4f, 10f, -6f),
                    new(-0.62f, 0.68f, -0.38f),
                    new(0.55f, 0.74f, -0.38f),
                    new(0.55f, 0.74f, -0.38f),
                    1f,
                    new(0.2f, 0.4f, 0.85f),
                    ScreenSpace: true,
                    NormalizeDir: true
                ),
            },
        };

    private static DashSpec CreateStage2Dash() =>
        new()
        {
            DrawDirSign = -1,
            LeanStart = 0.10f,
            LeanEnd = -0.38f,
            TiltPeak = -0.22f,
            TiltUseSin = true,
            WidthScale = 1.05f,
            SquashStart = 0.82f,
            SquashEnd = 1.06f,
            StretchPeak = 1.65f,
            EchoCount = 3,
            EchoAlpha = 0.68f,
            SprayCount = 3,
            WhipScale = 1.15f,
            WhipOffset = 0.10f,
            Glow = 1.08f,
            Blade = new(
                new(-6f, 6f, -8f),
                new(0.75f, -0.45f, 0.48f),
                new(-0.62f, 0.68f, -0.38f),
                new(-0.6f, 0.7f, -0.4f),
                1.08f,
                new(0.6f, 0.4f, 0.6f),
                ScreenSpace: true,
                NormalizeDir: true
            ),
            Ribbon = new(
                new(8f, 24f, -65f),
                new(0.60f, -0.68f, 0.42f),
                new(-0.55f, 0.56f, -0.62f),
                -25f,
                125f,
                215f,
                265f,
                115f,
                68f,
                -230f,
                0.64f,
                0.67f,
                28,
                1.0f,
                0.48f,
                0.12f
            ),
            RibbonRipple = new(175f, 30, 0.80f, DoubleRing: true),
            RibbonRippleAtCoil = true,
        };

    private static RainbladeStageSpec CreateStage3() =>
        new()
        {
            Preemptive = PreemptiveMode.None,
            CoilPos = new(-20f, 144f, -296f),
            ApexPos = new(42f, -78f, 178f),
            ZanshinEndPos = new(44f, -82f, 174f),
            Coil = new()
            {
                HasRipple = false,
                FromStageStartPos = true,
                EaseOut = true,
                DrawDirSign = 1,
                LeanFromStageStart = true,
                LeanEnd = -0.24f,
                TiltStart = -0.10f,
                TiltEnd = 0.14f,
                SquashStart = 0.96f,
                SquashEnd = 0.88f,
                GlowBase = 0.60f,
                GlowSpan = 0.30f,
                Blade = new(
                    new(-4f, 10f, -4f),
                    new(0.55f, 0.74f, -0.38f),
                    new(-0.55f, 0.78f, -0.28f),
                    new(-0.5f, 0.8f, -0.3f),
                    1f,
                    new(0.3f, 0.2f, 0.9f),
                    ScreenSpace: true,
                    NormalizeDir: true
                ),
            },
            Dash = CreateStage3Dash(),
            Zanshin = new()
            {
                DrawDirSign = 1,
                LeanStart = 0.50f,
                LeanEnd = 0.36f,
                TiltStart = 0.20f,
                TiltEnd = 0.08f,
                WidthScale = 1.06f,
                SquashStart = 0.80f,
                SquashEnd = 0.78f,
                GlowStart = 0.95f,
                GlowEnd = 0.45f,
                Blade = new(
                    new(12f, -6f, 12f),
                    new(0.86f, -0.36f, 0.35f),
                    new(0.86f, -0.36f, 0.35f),
                    new(0.86f, -0.36f, 0.35f),
                    1.05f,
                    new(0.35f, 0.82f, -0.45f),
                    ScreenSpace: true,
                    NormalizeDir: true
                ),
            },
        };

    private static DashSpec CreateStage3Dash() =>
        new()
        {
            DrawDirSign = 1,
            LeanStart = -0.20f,
            LeanEnd = 0.50f,
            TiltPeak = 0.24f,
            TiltUseSin = true,
            WidthScale = 1.12f,
            SquashStart = 0.92f,
            SquashEnd = 0.82f,
            StretchPeak = 1.75f,
            EchoCount = 4,
            EchoAlpha = 0.74f,
            SprayCount = 4,
            WhipScale = 1.18f,
            WhipOffset = 0.12f,
            Glow = 1.18f,
            Blade = new(
                new(12f, -6f, 14f),
                new(-0.55f, 0.78f, -0.28f),
                new(0.84f, -0.42f, 0.34f),
                new(0.8f, -0.4f, 0.35f),
                1.12f,
                new(0.35f, 0.82f, -0.45f),
                ScreenSpace: true,
                NormalizeDir: true
            ),
            Ribbon = new(
                new(12f, 20f, -40f),
                new(-0.52f, 0.65f, -0.55f),
                new(0.68f, -0.55f, 0.48f),
                -10f,
                142f,
                200f,
                275f,
                72f,
                152f,
                225f,
                0.68f,
                0.81f,
                32,
                1.0f,
                0.55f,
                0f
            ),
            RibbonRipple = new(220f, 36, 0.92f, DoubleRing: true),
            RibbonRippleAtCoil = false,
        };
}
