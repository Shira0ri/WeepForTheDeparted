using System;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Players;

public class NihilityDebugPlayer : ModPlayer
{
    internal bool DebuffInflictionActive;

    public override void ResetEffects()
    {
        DebuffInflictionActive = false;
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (
            DebuffInflictionActive
            && (
                item.DamageType == WeepCompatibility.TrueMelee
                || item.DamageType == DamageClass.Melee
            )
        )
        {
            WeepCompatibility.ApplyDebugDebuffs(Player, target);
        }
    }

    public override void OnHitNPCWithProj(
        Projectile proj,
        NPC target,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(proj);
        if (
            DebuffInflictionActive
            && (
                proj.DamageType == WeepCompatibility.TrueMelee
                || proj.DamageType == DamageClass.Melee
            )
        )
        {
            WeepCompatibility.ApplyDebugDebuffs(Player, target);
        }
    }
}
