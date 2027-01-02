using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private readonly List<NPC> blastTargetsScratch = new(16);

    private void Detonate(NPC? primary)
    {
        if (Owner == null)
            return;

        NaughtPlayer naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer != null)
            WeepCueRouter.Emit(
                naughtPlayer,
                WeepCueId.OctoboltRiftImpact,
                Projectile.Center,
                variant: tier
            );
        else if (Main.netMode == NetmodeID.SinglePlayer)
            WeepCueRouter.PlayCue(WeepCueId.OctoboltRiftImpact, Projectile.Center, tier);

        if (!Main.dedServ && !clientDetonated)
            TriggerClientDetonationFx();

        if (!WeepNet.Authority || naughtPlayer == null)
            return;

        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        blastTargetsScratch.Clear();
        try
        {
            ChrysosTargeting.CollectBlastTargets(
                Projectile.Center,
                riftRadius,
                blastTargetsScratch,
                out NPC? areaPrimary,
                requireDamageable: true
            );
            NPC? chosenPrimary = areaPrimary
                ?? (ChrysosTargeting.IsDamageableEnemyTarget(primary) ? primary : null);
            int primaryAnchor = ChrysosTargeting.ResolveTargetAnchorWhoAmI(chosenPrimary);

            if (chosenPrimary != null)
                StrikePrimaryRiftTarget(chosenPrimary, naughtPlayer);

            if (splashDamage <= 0)
                return;

            for (int i = 0; i < blastTargetsScratch.Count; i++)
            {
                NPC npc = blastTargetsScratch[i];
                if (
                    !ChrysosTargeting.IsDamageableEnemyTarget(npc)
                    || ChrysosTargeting.ResolveTargetAnchorWhoAmI(npc) == primaryAnchor
                )
                    continue;

                int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
                naughtPlayer.StrikeNPC(
                    npc,
                    splashDamage,
                    hitDir,
                    crit: null,
                    knockBack: Projectile.knockBack * 0.6f,
                    sourceProj: Projectile,
                    isUltimate: false
                );
            }
        }
        finally
        {
            blastTargetsScratch.Clear();
        }
    }

    private bool ShouldTickLingeringDamage()
    {
        int interval = WeepBalance.Active.OctoboltRiftLingerIntervalTicks;
        if (
            interval <= 0
            || timer < WeepOctoboltTuning.RiftRipOpenEndTick
            || timer >= VisualLifetime
        )
            return false;

        return (timer - WeepOctoboltTuning.RiftRipOpenEndTick) % interval == 0;
    }

    private void TickLingeringDamage()
    {
        if (Owner == null || Owner.GetModPlayer<NaughtPlayer>() is not { } naughtPlayer)
            return;

        float ratio = WeepBalance.Active.OctoboltRiftLingerDamageRatio;
        if (ratio <= 0f)
            return;

        int tickDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * ratio));
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        blastTargetsScratch.Clear();
        try
        {
            ChrysosTargeting.CollectBlastTargets(
                Projectile.Center,
                riftRadius,
                blastTargetsScratch,
                out _,
                requireDamageable: true
            );
            for (int i = 0; i < blastTargetsScratch.Count; i++)
            {
                NPC npc = blastTargetsScratch[i];
                if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                    continue;

                int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
                naughtPlayer.StrikeNPC(
                    npc,
                    tickDamage,
                    hitDir,
                    crit: null,
                    knockBack: 0f,
                    sourceProj: Projectile,
                    isUltimate: false
                );
            }
        }
        finally
        {
            blastTargetsScratch.Clear();
        }
    }

    private void TriggerClientDetonationFx()
    {
        clientDetonated = true;
        if (
            Main.LocalPlayer != null
            && Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var localNaught)
        )
        {
            localNaught.AddOctoboltCameraPunch(
                Projectile.Center,
                WeepOctoboltTuning.RiftCameraPunches[Math.Clamp(tier - 1, 0, 2)]
            );
            if (Owner != null && Owner.whoAmI == Main.myPlayer)
                localNaught.TriggerOctoboltImpactVignette();
        }

        OctoboltCrossRiftAmbientVfx.SpawnDetonationSparks(
            CasterProjectile.Slot(Projectile),
            Projectile.Center,
            tier,
            timer,
            domainRed
        );
    }

    private void StrikePrimaryRiftTarget(NPC primary, NaughtPlayer naughtPlayer)
    {
        int hitDir = primary.Center.X >= naughtPlayer.Player.MountedCenter.X ? 1 : -1;
        naughtPlayer.StrikeNPC(
            primary,
            Projectile.damage,
            hitDir,
            crit: null,
            knockBack: Projectile.knockBack,
            sourceProj: Projectile,
            isUltimate: false
        );
    }
}
