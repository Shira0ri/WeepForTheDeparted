using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.UI.NihilityLedger;

namespace WeepForTheDeparted.Common.UI;

internal static class WeepModPanelTuning
{
    internal const string ModName = "WeepForTheDeparted";

    internal const string IconBackdropPath = "Assets/UI/ModIcon/IconBackdrop";
    internal const string IconWaterPath = "Assets/UI/ModIcon/IconWater";
    internal const string IconNaughtPath = "Assets/UI/ModIcon/IconNaught";
    internal const string IconFramePath = "Assets/UI/ModIcon/IconFrame";

    internal const int IconExportSize = 80;
    internal const int IconArtGridSize = 40;
    internal const int IconFrameBorderPx = 4;
    internal const int IconWaterHorizonRow = 25;
    internal const int NaughtFrameCount = 4;
    internal const float NaughtFrameFps = 5.5f;
    internal const float NaughtDisabledFps = 2.0f;
    internal const float NaughtReducedFlashFps = 3.0f;
    internal const int PixelSnapPx = 2;

    internal const int IconBackRainCount = 10;
    internal const int IconFrontRainCount = 6;
    internal const float IconRainCyclesPerSec = 0.78f;
    internal const float IconRainSlant = 0.22f;
    internal const float IconRainFallFraction = 0.72f;
    internal const int IconPetalCount = 4;
    internal const float IconPetalSpeedCells = 4.6f;

    internal const float KatanaGlintPeriodSec = 3.6f;
    internal const float KatanaGlintDurationSec = 0.55f;
    internal const float KatanaGlintMinHover = 0.05f;
    internal const float KatanaGlintAlpha = 0.42f;

    internal const float TitleWaveSpeed = 2.6f;
    internal const float TitleWaveSpeedReduced = 0.9f;
    internal const float TitleWavePhasePerChar = 0.42f;
    internal const float TitleReducedAmplitude = 0.35f;

    internal static readonly Color IdleBorder = new(96, 28, 42);
    internal static readonly Color HoverBorder = NihilityLedgerTheme.LacquerGold;
    internal static readonly Color DisabledBorder = new(62, 46, 52);
    internal static readonly Color CornerAccentIdle = NihilityLedgerTheme.AcheronScarlet;
    internal static readonly Color CornerAccentHover = NihilityLedgerTheme.HotWhite;
    internal static readonly Color DividerColor = new(168, 32, 54, 185);
    internal static readonly Color DisabledDividerColor = new(92, 62, 68, 120);

    internal static readonly Color EnabledPillBg = new(26, 14, 20, 235);
    internal static readonly Color EnabledPillBgHover = new(44, 18, 28, 245);
    internal static readonly Color EnabledPillBorder = NihilityLedgerTheme.LacquerGold;
    internal static readonly Color EnabledPillText = NihilityLedgerTheme.LacquerGold;
    internal static readonly Color EnabledPillTextHover = NihilityLedgerTheme.HotWhite;

    internal static readonly Color DisabledPillBg = new(20, 16, 20, 225);
    internal static readonly Color DisabledPillBgHover = new(32, 22, 28, 235);
    internal static readonly Color DisabledPillBorder = new(104, 66, 74);
    internal static readonly Color DisabledPillText = new(156, 126, 130);
    internal static readonly Color DisabledPillTextHover = new(196, 164, 168);

    internal static readonly Color TitleDisabledColor = new(142, 122, 126);
    internal static readonly Color RainHeadColor = new(220, 206, 232);
    internal static readonly Color RainCrimsonHeadColor = new(255, 134, 158);
    internal static readonly Color RainTailColor = new(118, 96, 146);
    internal static readonly Color WaterRippleColor = new(235, 72, 104);
    internal static readonly Color WaterRippleSoftColor = new(166, 140, 188);
    internal static readonly Color PetalColor = new(238, 52, 82);
    internal static readonly Color PetalHighlightColor = new(255, 120, 140);
}
