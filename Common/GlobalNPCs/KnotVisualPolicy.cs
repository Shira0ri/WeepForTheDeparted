using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class KnotVisualPolicy
{
    internal static KnotVisualMode ResolveMode(bool presentedUltimate, bool isPrimary)
    {
        if (!presentedUltimate)
            return KnotVisualMode.Purple;
        return isPrimary ? KnotVisualMode.PrimarySlash : KnotVisualMode.Red;
    }

    internal static string GetTexturePath(KnotVisualMode mode) =>
        mode switch
        {
            KnotVisualMode.PrimarySlash =>
                "WeepForTheDeparted/Content/Projectiles/CrimsonKnotPrimarySlash",
            KnotVisualMode.Red => "WeepForTheDeparted/Content/Projectiles/CrimsonKnotRed",
            _ => "WeepForTheDeparted/Content/Projectiles/CrimsonKnotPurple",
        };

    internal static bool ShouldFlashPrimaryTransition(
        KnotVisualMode previous,
        KnotVisualMode current,
        bool presentedUltimate
    ) =>
        presentedUltimate
        && previous != current
        && (previous == KnotVisualMode.PrimarySlash || current == KnotVisualMode.PrimarySlash);

    internal static int AdvancePrimaryFlash(int timer, int elapsed, bool presentedUltimate)
    {
        if (!presentedUltimate)
            return 0;
        return timer > elapsed ? timer - elapsed : 0;
    }

    internal static float Pulse(int timer, int duration) =>
        MathHelper.Clamp(timer / (float)duration, 0f, 1f);

    internal static Vector2 ComputeUnclampedWorldPosition(Vector2 npcCenter, int npcHeight)
    {
        float halfHeight = Math.Min(npcHeight * 0.5f, CrimsonKnotVisualTuning.MaxHalfHeightOffset);
        return npcCenter - new Vector2(0f, halfHeight + CrimsonKnotVisualTuning.VerticalClearance);
    }

    internal static Vector2 ClampBossDrawPosition(
        Vector2 drawPos,
        int screenWidth,
        int screenHeight
    )
    {
        float x =
            screenWidth <= CrimsonKnotVisualTuning.BossScreenMarginX * 2f
                ? screenWidth * 0.5f
                : MathHelper.Clamp(
                    drawPos.X,
                    CrimsonKnotVisualTuning.BossScreenMarginX,
                    screenWidth - CrimsonKnotVisualTuning.BossScreenMarginX
                );
        float y =
            screenHeight <= CrimsonKnotVisualTuning.BossScreenMarginY * 2f
                ? screenHeight * 0.5f
                : MathHelper.Clamp(
                    drawPos.Y,
                    CrimsonKnotVisualTuning.BossScreenMarginY,
                    screenHeight - CrimsonKnotVisualTuning.BossScreenMarginY
                );
        return new Vector2(x, y);
    }

    internal static float ComputeVisualRadius(bool isBoss) =>
        CrimsonKnotVisualTuning.DisplaySize
        * 0.5f
        * (isBoss ? CrimsonKnotVisualTuning.BossScale : 1f);

    internal static Vector2 ComputeHaloOffset(
        float angleRadians,
        float visualRadius,
        float minScale,
        float maxScale,
        float sample01,
        out Vector2 radial
    )
    {
        radial = new Vector2(MathF.Cos(angleRadians), MathF.Sin(angleRadians));
        float radius =
            visualRadius * MathHelper.Lerp(minScale, maxScale, MathHelper.Clamp(sample01, 0f, 1f));
        return radial * radius;
    }

    internal static Color GlowColor(KnotVisualMode mode) =>
        mode switch
        {
            KnotVisualMode.PrimarySlash => new Color(
                (byte)CrimsonKnotVisualTuning.PrimaryGlowRed,
                (byte)CrimsonKnotVisualTuning.PrimaryGlowGreen,
                (byte)CrimsonKnotVisualTuning.PrimaryGlowBlue
            ),
            KnotVisualMode.Red => new Color(
                (byte)CrimsonKnotVisualTuning.RedGlowRed,
                (byte)CrimsonKnotVisualTuning.RedGlowGreen,
                (byte)CrimsonKnotVisualTuning.RedGlowBlue
            ),
            _ => new Color(
                (byte)CrimsonKnotVisualTuning.PurpleGlowRed,
                (byte)CrimsonKnotVisualTuning.PurpleGlowGreen,
                (byte)CrimsonKnotVisualTuning.PurpleGlowBlue
            ),
        };

    internal static Color ResolveAmbientDustColor(bool presentedUltimate) =>
        presentedUltimate ? CrimsonKnotVisualTuning.AmbientDustCrimsonColor : default;

    internal static Color ResolveGainSparkColor(bool presentedUltimate, bool usePrimaryTone)
    {
        if (presentedUltimate)
            return usePrimaryTone
                ? CrimsonKnotVisualTuning.GainSparkCrimsonColor
                : CrimsonKnotVisualTuning.GainSparkUltAccentColor;
        return usePrimaryTone
            ? CrimsonKnotVisualTuning.GainSparkVioletColor
            : CrimsonKnotVisualTuning.GainSparkVioletAccentColor;
    }

    internal static Color ResolveGainPetalColor(bool presentedUltimate) =>
        presentedUltimate
            ? CrimsonKnotVisualTuning.GainPetalCrimsonColor
            : CrimsonKnotVisualTuning.GainPetalVioletColor;

    internal static Color ResolveTransferBeamOuterGlowColor(bool presentedUltimate) =>
        presentedUltimate
            ? CrimsonKnotVisualTuning.TransferBeamUltOuterGlowColor
            : CrimsonKnotVisualTuning.TransferBeamVioletOuterGlowColor;

    internal static Color ResolveTransferBeamInnerColor(bool presentedUltimate) =>
        presentedUltimate
            ? CrimsonKnotVisualTuning.TransferBeamUltInnerColor
            : CrimsonKnotVisualTuning.TransferBeamVioletInnerColor;

    internal static Color ResolveTransferBeamCoreColor(bool presentedUltimate) =>
        presentedUltimate
            ? CrimsonKnotVisualTuning.TransferBeamUltCoreColor
            : CrimsonKnotVisualTuning.TransferBeamCoreColor;
}
