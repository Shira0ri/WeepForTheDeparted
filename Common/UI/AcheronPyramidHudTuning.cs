using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronPyramidHudTuning
{
    // Geometry (logical UI px relative to orb chromeRadius)
    internal const float MedallionRadiusPx = 13f;
    internal const float ColumnPitchPx = 32f;
    internal const float RowPitchPx = 27f;
    internal const float OrbTopClearancePx = 6f;
    internal const float RedOniApexOffsetPx = 19f;
    internal const float RedOniApexRadiusPx = 5.5f;
    internal const float RedOniApexHoverPadPx = 4f;

    // Ring & text drawing
    internal const int RingSegments = 24;
    internal const float BorderThicknessPx = 1.6f;
    internal const float ArcThicknessPx = 2.6f;
    internal const float ArcRadiusInsetPx = 1.8f;
    internal const float OuterSubArcOffsetPx = 2.6f;
    internal const float OuterSubArcThicknessPx = 1.8f;
    internal const float LabelScale = 0.62f;
    internal const float TimerTextScale = 0.64f;
    internal const float CountTextScale = 0.80f;

    // Pulse & animation
    internal const float LastHitPulseDurationSec = 0.45f;
    internal const float LastHitPulseScaleAmp = 0.22f;
    internal const float ActiveGlowPulseSpeed = 4.6f;
    internal const float RedOniPulseSpeed = 5.2f;

    // Non-WeepBalance duration mirrors
    internal const int EmancipatorCritBuffDurationTicks = 600;

    // Palette matching AcheronUltOrbTuning
    internal static readonly Color DiscFill = new(18, 11, 28, 224);
    internal static readonly Color TrackDark = new(44, 24, 58, 190);
    internal static readonly Color PassiveBorder = new(118, 92, 108, 155);
    internal static readonly Color EmptyBorder = new(82, 66, 78, 120);
    internal static readonly Color ReadyGoldBorder = new(235, 181, 109, 240);
    internal static readonly Color CooldownArcViolet = new(196, 118, 255, 255);
    internal static readonly Color CooldownArcCrimson = new(255, 76, 114, 255);
    internal static readonly Color AlliedArcCyan = new(132, 214, 255, 235);
    internal static readonly Color ActiveBuffGold = new(255, 196, 102, 255);
    internal static readonly Color ChargeViolet = new(162, 104, 248, 255);
    internal static readonly Color ChargeFullGold = new(255, 214, 128, 255);
    internal static readonly Color DimLabelColor = new(168, 150, 166, 190);
    internal static readonly Color ActiveTextColor = new(255, 244, 250, 255);
    internal static readonly Color CountZeroColor = new(148, 134, 152, 200);
    internal static readonly Color CountHitHot = new(255, 216, 228, 255);
    internal static readonly Color PulseFlashColor = new(255, 92, 132, 255);
    internal static readonly Color RedOniGlintCrimson = new(255, 68, 108, 255);
    internal static readonly Color RedOniGlintCore = new(255, 224, 232, 255);
}
