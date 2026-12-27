using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal static class UltRenderTuning
{
    internal const int RibbonSamples = 34;
    internal const float MinRibbonRadius = 10f;
    internal const float MinRibbonWidth = 0.32f;
    internal const float RibbonErodeStart = 0.36f,
        RibbonErodeSpan = 0.64f;
    internal const float PreemptiveTailErode = 0.90f,
        TailErode = 0.68f;
    internal const float RibbonFlashSpeed = 1.15f;
    internal const float RibbonFlashStrength = 0.90f;
    internal const float FarDarken = 0.22f,
        MaxFarDarken = 0.45f;
    internal const float FarPaletteDim = 0.78f;
    internal const float RibbonFlowPhase = 0.45f;
    internal const float SeamSweepFrames = 3f;
    internal const float SeamFlashFrames = 5f;
    internal const float PersistentErodeStart = 0.55f,
        PersistentErodeRate = 0.45f,
        PersistentErodeMax = 0.25f;
    internal const float SeamErodeStart = 0.35f,
        SeamErodeRate = 1.45f;
    internal const float PersistentOpacity = 0.62f,
        PersistentOpacityFrames = 28f;
    internal const float PersistentWidthStart = 1.15f,
        PersistentWidthEnd = 0.38f;
    internal const float PersistentWidthFrames = 22f;
    internal const float SeamWidthEnd = 0.28f;
    internal const float PersistentColorShift = 0.12f,
        SeamColorShift = 0.25f;
    internal const float PersistentThickness = 0.56f,
        SeamThickness = 0.46f;
    internal const float SeamFrontGlow = 1.1f;
    internal const float SeamTailWiden = 0.35f;
    internal static readonly Vector3 PreemptiveRibbonHot = new(0.95f, 0.72f, 0.80f);
    internal static readonly Vector3 PreemptiveRibbonBright = new(0.88f, 0.14f, 0.30f);
    internal static readonly Vector3 PreemptiveRibbonDeep = new(0.48f, 0.04f, 0.18f);
    internal static readonly Vector3 PreemptiveRibbonDark = new(0.14f, 0.01f, 0.05f);
    internal static readonly Vector3 ResurgeRibbonHot = new(1.15f, 1.04f, 1.08f);
    internal static readonly Vector3 ResurgeRibbonBright = new(1.08f, 0.16f, 0.28f);
    internal static readonly Vector3 ResurgeRibbonDeep = new(0.76f, 0.04f, 0.16f);
    internal static readonly Vector3 ResurgeRibbonDark = new(0.22f, 0.01f, 0.04f);
    internal static readonly Vector3 StandardRibbonHot = new(1.02f, 0.94f, 0.96f);
    internal static readonly Vector3 StandardRibbonBright = new(1.00f, 0.12f, 0.25f);
    internal static readonly Vector3 StandardRibbonDeep = new(0.70f, 0.04f, 0.14f);
    internal static readonly Vector3 StandardRibbonDark = new(0.20f, 0.01f, 0.04f);
    internal static readonly Vector3 SeamHot = new(1.25f, 1.15f, 1.18f);
    internal static readonly Vector3 SeamBright = new(1.05f, 0.14f, 0.26f);
    internal static readonly Vector3 SeamDeep = new(0.70f, 0.03f, 0.14f);
    internal static readonly Vector3 SeamDark = new(0.18f, 0.01f, 0.04f);
}
