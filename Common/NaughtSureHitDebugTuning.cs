using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common;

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
