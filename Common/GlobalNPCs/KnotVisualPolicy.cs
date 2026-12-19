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
}
