using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

internal static class NaughtDomainAttackTuning
{
    public static readonly Vector3 Hot = new(1.70f, 1.60f, 1.55f);
    public static readonly Vector3 Bright = new(1.80f, 0.10f, 0.20f);
    public static readonly Vector3 Deep = new(0.80f, 0.015f, 0.045f);
    public static readonly Vector3 Dark = new(0.09f, 0.001f, 0.004f);
    public static readonly Vector3 CloneLight = new(0.35f, 0.025f, 0.055f);
    public static readonly Color WhiteHot = new(255, 242, 235);
    public static readonly Color Crimson = new(255, 26, 55);
    public const float SaturationGain = 2f;
    public const int FinaleVisualTicks = 30;
    public const float FinaleBeamHalfWidth = 16f;
    public const float FinaleGlintScale = 0.38f;
    public const int FinaleSparkCount = 24;
    public const int FinaleSparkLifetime = 24;
    public const float FinaleSparkMinSpeed = 6f;
    public const float FinaleSparkMaxSpeed = 15.5f;
}
