using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private readonly HashSet<int> hitAnchorsScratch = new();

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
        hitAnchorsScratch.Clear();
        try
        {
            StrikePrimaryRiftTarget(primary, naughtPlayer, hitAnchorsScratch);

            if (splashDamage <= 0)
                return;

            StrikeRiftArea(
                naughtPlayer,
                splashDamage,
                Projectile.knockBack * 0.6f,
                hitAnchorsScratch
            );
        }
        finally
        {
            hitAnchorsScratch.Clear();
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
        hitAnchorsScratch.Clear();
        try
        {
            StrikeRiftArea(naughtPlayer, tickDamage, knockBack: 0f, hitAnchorsScratch);
        }
        finally
        {
            hitAnchorsScratch.Clear();
        }
    }

    private void StrikeRiftArea(
        NaughtPlayer naughtPlayer,
        int damage,
        float knockBack,
        HashSet<int> hitAnchors
    )
    {
        float radiusSq = riftRadius * riftRadius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!IsValidRiftTarget(npc))
                continue;

            var closest = Vector2.Clamp(
                Projectile.Center,
                npc.Hitbox.TopLeft(),
                npc.Hitbox.BottomRight()
            );
            if (Vector2.DistanceSquared(Projectile.Center, closest) > radiusSq)
                continue;

            NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
            int anchorId = anchor != null ? anchor.whoAmI : npc.whoAmI;
            if (!hitAnchors.Add(anchorId))
                continue;

            int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
            naughtPlayer.StrikeNPC(
                npc,
                damage,
                hitDir,
                crit: null,
                knockBack: knockBack,
                sourceProj: Projectile,
                isUltimate: false
            );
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

        if (domainRed)
        {
            SpawnDomainFinaleSparks();
            return;
        }

        int sparkCount = 16 + tier * 8;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang = MathHelper.TwoPi * i / sparkCount + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(6.0f, 15.5f);
            Color col =
                i % 3 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                vel,
                col,
                Main.rand.NextFloat(0.95f, 1.45f)
            );
        }
    }

    private static bool IsValidRiftTarget(NPC npc)
    {
        if (
            npc == null
            || !npc.active
            || npc.friendly
            || npc.isLikeATownNPC
            || npc.lifeMax <= 5
            || npc.life <= 0
        )
            return false;

        return npc.type == NPCID.TargetDummy || !npc.dontTakeDamage;
    }

    private void StrikePrimaryRiftTarget(
        NPC? primary,
        NaughtPlayer naughtPlayer,
        HashSet<int> hitAnchors
    )
    {
        if (primary != null && IsValidRiftTarget(primary))
        {
            NPC? primaryAnchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(primary);
            if (primaryAnchor != null)
                hitAnchors.Add(primaryAnchor.whoAmI);
            hitAnchors.Add(primary.whoAmI);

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
}
