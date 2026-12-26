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
        if (DebuffInflictionActive && WeepCompatibility.IsTrueMeleeDamageClass(item.DamageType))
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
        if (DebuffInflictionActive && WeepCompatibility.IsTrueMeleeDamageClass(proj.DamageType))
        {
            WeepCompatibility.ApplyDebugDebuffs(Player, target);
        }
    }
}
