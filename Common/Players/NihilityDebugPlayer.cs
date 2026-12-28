using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Systems;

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
            ApplyDebugDebuffs(Player, target);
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
            ApplyDebugDebuffs(Player, target);
        }
    }

    internal static void ApplyDebugDebuffs(Player inflictor, NPC target)
    {
        ArgumentNullException.ThrowIfNull(inflictor);
        if (target == null || !target.active)
            return;

        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.OnFire3, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Frostburn2, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.ShadowFlame, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Ichor, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.CursedInferno, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Electrified, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Venom, 360);
        AttributedNpcDebuffSystem.Apply(inflictor, target, BuffID.Midas, 360);

        if (ModLoader.TryGetMod("CalamityMod", out Mod cal))
        {
            if (cal.TryFind("BrimstoneFlames", out ModBuff brimstone))
                AttributedNpcDebuffSystem.Apply(inflictor, target, brimstone.Type, 360);
            if (cal.TryFind("Plague", out ModBuff plague))
                AttributedNpcDebuffSystem.Apply(inflictor, target, plague.Type, 360);
            if (cal.TryFind("GodSlayerInferno", out ModBuff godslayer))
                AttributedNpcDebuffSystem.Apply(inflictor, target, godslayer.Type, 360);
            if (cal.TryFind("WhisperingDeath", out ModBuff whisper))
                AttributedNpcDebuffSystem.Apply(inflictor, target, whisper.Type, 360);
        }
    }
}
