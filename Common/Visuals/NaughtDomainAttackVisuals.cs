using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtDomainAttackVisuals
{
    // Capture only on authority; stage payloads carry the result to every viewer.
    internal static bool Capture(int owner, Vector2 position) =>
        owner >= 0
        && owner < Main.maxPlayers
        && DomainNet.ContainsFull(owner, position)
        && CasterProjectile.Find<SlashedDreamUltimate>(owner) == null;

    internal static string BladeTexturePath(int owner, Vector2 position, bool forceRed = false) =>
        forceRed || (owner >= 0 && owner < Main.maxPlayers && DomainNet.Contains(owner, position))
            ? "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade"
            : "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";

    internal static Color Tint(Color color, bool domainRed)
    {
        if (!domainRed)
            return color;
        float high = Math.Max(color.R, Math.Max(color.G, color.B));
        float low = Math.Min(color.R, Math.Min(color.G, color.B));
        float saturation = high > 0f ? (high - low) / high : 0f;
        Color tint =
            Color.Lerp(
                NaughtDomainAttackTuning.WhiteHot,
                NaughtDomainAttackTuning.Crimson,
                MathHelper.Clamp(saturation * NaughtDomainAttackTuning.SaturationGain, 0f, 1f)
            ) * (high / byte.MaxValue);
        tint.A = color.A;
        return tint;
    }

    internal static NaughtSlashArcDef Tint(in NaughtSlashArcDef def, bool domainRed) =>
        !domainRed
            ? def
            : def with
            {
                ColCore = NaughtDomainAttackTuning.Hot,
                ColMid = NaughtDomainAttackTuning.Bright,
                ColDeep = NaughtDomainAttackTuning.Deep,
                ColEdge = NaughtDomainAttackTuning.Dark,
            };
}
