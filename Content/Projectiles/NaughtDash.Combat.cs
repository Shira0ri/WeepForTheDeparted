using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtDash : WeepProjectile
{
    private void InitializeDash()
    {
        if (Owner == null)
            return;

        initialized = true;
        startPos = Owner.position;
        domainRed = NaughtDomainAttackVisuals.Capture(
            CasterProjectile.Slot(Projectile),
            Owner.Center
        );

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        (dashDir, targetPos) = FindPath(Owner, naughtPlayer.AimWorld);
        Owner.direction = dashDir.X >= 0 ? 1 : -1;
        var profile = WeepBalance.Active;

        // Consume charge first so dashChargeIndex and remaining charges/recast window are updated.
        dashChargeIndex = naughtPlayer.ConsumeDashCharge();

        // 1. Leave the decoy clone at the dash origin, then start the 2s fuse if the chain ended.
        if (WeepNet.Authority)
        {
            SpawnDashClone(naughtPlayer);
            if (naughtPlayer.DashCharges <= 0)
                naughtPlayer.StartCloneChainFuse(Projectile.whoAmI);
            SpawnDashTrail();
        }

        // 3. Play Onikiri's katana sprint audio!
        WeepCueRouter.Emit(naughtPlayer, WeepCueId.DashSprint, Owner.MountedCenter);

        if (WeepNet.Authority)
        {
            // Mirage Weft: Maintain a single active thread controller while clones persist
            if (naughtPlayer.HasMirageWeft && !HasActiveMirageWeftThread(Owner.whoAmI))
            {
                int threadDmg = naughtPlayer.GetNaughtAbilityDamage(profile.MirageWeftDamageMult);
                int threadIdx = CasterProjectile.Spawn(
                    Projectile.GetSource_FromThis(),
                    Owner.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<MirageWeftThread>(),
                    threadDmg,
                    0f,
                    Owner.whoAmI
                );
                if (threadIdx >= 0 && threadIdx < Main.maxProjectiles)
                {
                    Main.projectile[threadIdx].CritChance = naughtPlayer.GetNaughtCritChance();
                }
            }

            // Dash-through True Melee slashes along the swept path + Fleeting Petal Step
            PerformDashThroughSlashes(naughtPlayer, checkSweptPath: true);
            TryTriggerFleetingStep(naughtPlayer, checkSweptPath: true);
        }
    }

    private void SpawnDashTrail()
    {
        if (Owner == null)
            return;

        // 2. Spawn the OniKamui flowing spatial ribbon trail!
        int trailIdx = CasterProjectile.Spawn(
            Projectile.GetSource_FromThis(),
            (startPos + targetPos) * 0.5f,
            Vector2.Zero,
            ModContent.ProjectileType<NaughtDashTrail>(),
            0,
            0f,
            Owner.whoAmI
        );

        if (
            trailIdx >= 0
            && trailIdx < Main.maxProjectiles
            && Main.projectile[trailIdx].ModProjectile is NaughtDashTrail trail
        )
        {
            Vector2 pStart = startPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
            Vector2 pEnd = targetPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
            trail.InitTrail(pStart, pEnd, (byte)(dashChargeIndex % 3), domainRed);
        }
    }

    private bool DoesDashPathHit(NPC npc, bool checkSweptPath, int inflatePx)
    {
        if (Owner == null)
            return false;

        if (!checkSweptPath)
        {
            Rectangle currentHitbox = Owner.Hitbox;
            if (inflatePx > 0)
                currentHitbox.Inflate(inflatePx, inflatePx);
            return currentHitbox.Intersects(npc.Hitbox);
        }

        int doubleInflate = inflatePx * 2;
        Rectangle startHitbox = new(
            (int)startPos.X - inflatePx,
            (int)startPos.Y - inflatePx,
            Owner.width + doubleInflate,
            Owner.height + doubleInflate
        );
        Rectangle endHitbox = new(
            (int)targetPos.X - inflatePx,
            (int)targetPos.Y - inflatePx,
            Owner.width + doubleInflate,
            Owner.height + doubleInflate
        );
        if (startHitbox.Intersects(npc.Hitbox) || endHitbox.Intersects(npc.Hitbox))
            return true;

        Vector2 halfSize = Owner.Size * 0.5f;
        Vector2 startCenter = startPos + halfSize;
        Vector2 endCenter = targetPos + halfSize;
        if (startCenter == endCenter)
            return false;

        float sweepWidth = Math.Max(Owner.width, Owner.height) + doubleInflate;
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            npc.Hitbox.TopLeft(),
            npc.Hitbox.Size(),
            startCenter,
            endCenter,
            sweepWidth,
            ref collisionPoint
        );
    }

    private void PerformDashThroughSlashes(NaughtPlayer naughtPlayer, bool checkSweptPath)
    {
        if (naughtPlayer == null || !WeepNet.Authority)
            return;

        var profile = WeepBalance.Active;
        float mult = profile.DashSlashDamageMults[
            Math.Clamp(dashChargeIndex, 0, profile.DashSlashDamageMults.Length - 1)
        ];
        float ownerSpan = Owner != null ? MathF.Max(Owner.width, Owner.height) : 42f;
        float baseSweepWidth = ownerSpan + 32f;
        var sizeScaling = naughtPlayer.GetSizeScaling(baseSweepWidth);
        float scaledSweepWidth = sizeScaling.ScaledReachPx * naughtPlayer.GetExternalSizeScale();
        int slashInflatePx = Math.Max(16, (int)MathF.Round((scaledSweepWidth - ownerSpan) * 0.5f));
        int damage = naughtPlayer.GetNaughtDashDamage(mult, sizeScaling.OvercapDamageMult);
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        int hitDir = dashDir.X < 0f ? -1 : 1;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                npc == null
                || !npc.active
                || npc.friendly
                || npc.isLikeATownNPC
                || npc.lifeMax <= 5
                || (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
                || hitNPCs.Contains(npc.whoAmI)
            )
                continue;

            if (!DoesDashPathHit(npc, checkSweptPath, inflatePx: slashInflatePx))
                continue;

            hitNPCs.Add(npc.whoAmI);
            NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
            if (anchor != null && recordedDashAnchors.Add(anchor.whoAmI))
                naughtPlayer.RecordOctoboltDashHit(anchor, dashCycleId);

            naughtPlayer.StrikeNPC(
                npc,
                damage,
                hitDir,
                crit: null,
                knockBack: 4f,
                sourceProj: Projectile
            );

            PresentDashImpact(naughtPlayer, npc);
        }
    }

    private void PresentDashImpact(NaughtPlayer naughtPlayer, NPC npc)
    {
        WeepCueRouter.Emit(
            naughtPlayer,
            WeepCueId.DashHit,
            npc.Center,
            variant: (byte)dashChargeIndex
        );

        if (!Main.dedServ)
        {
            Vector2 cutA = dashDir.RotatedBy(MathHelper.PiOver4);
            Vector2 cutB = dashDir.RotatedBy(-MathHelper.PiOver4);
            for (int s = 0; s < 10; s++)
            {
                Vector2 axis = (s % 2 == 0) ? cutA : cutB;
                float sign = (s % 4 < 2) ? 1f : -1f;
                Vector2 sVel =
                    axis * sign * Main.rand.NextFloat(3.5f, 7.5f)
                    + Main.rand.NextVector2Circular(1.2f, 1.2f);
                Color sCol =
                    s < 4 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    CasterProjectile.Slot(Projectile),
                    npc.Center,
                    sVel,
                    NaughtDomainAttackVisuals.Tint(sCol, domainRed),
                    1.0f
                );
            }
        }
    }

    private static bool IsFleetingStepTarget(NPC npc)
    {
        if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
            return false;
        return !npc.dontTakeDamage
            || CrimsonKnotGlobalNpc.IsBossTarget(npc)
            || npc.type == NPCID.TargetDummy;
    }

    private void TryTriggerFleetingStep(NaughtPlayer naughtPlayer, bool checkSweptPath)
    {
        if (naughtPlayer == null || !WeepNet.Authority || !naughtPlayer.HasFleetingStep)
            return;

        if (
            fleetingStepTriggeredThisDash
            || (!ChrysosDebug.NoPassiveCooldowns && naughtPlayer.FleetingStepDreamCooldown > 0)
        )
            return;

        Vector2 halfSize = naughtPlayer.Player.Size * 0.5f;
        Vector2 startCenter = startPos + halfSize;
        Vector2 endCenter = targetPos + halfSize;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!IsFleetingStepTarget(npc) || !DoesDashPathHit(npc, checkSweptPath, inflatePx: 0))
                continue;

            var profile = WeepBalance.Active;
            fleetingStepTriggeredThisDash = true;
            naughtPlayer.AddSlashedDream(1);
            naughtPlayer.FleetingStepDreamCooldown = ChrysosDebug.PassiveCooldown(
                profile.FleetingStepCooldownTicks
            );
            naughtPlayer.FleetingStepSlowTimer = profile.FleetingStepSlowTicks;
            Common.GlobalProjectiles.FleetingStepSystem.WindowStarted();

            WeepCueRouter.Emit(
                naughtPlayer,
                WeepCueId.FleetingStepTrigger,
                naughtPlayer.Player.MountedCenter
            );

            if (!Main.dedServ)
            {
                Vector2 burstCenter = checkSweptPath
                    ? Vector2.Lerp(startCenter, endCenter, 0.5f)
                    : naughtPlayer.Player.MountedCenter;
                SpawnFleetingStepParticles(burstCenter);
            }

            break;
        }
    }

    internal static void PresentDashImpactClient(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        for (int s = 0; s < 10; s++)
        {
            float ang =
                MathHelper.PiOver4
                + (s % 2 == 0 ? 0f : MathHelper.PiOver2)
                + (s % 4 < 2 ? 0f : MathHelper.Pi);
            Vector2 sVel =
                ang.ToRotationVector2() * Main.rand.NextFloat(3.5f, 7.5f)
                + Main.rand.NextVector2Circular(1.2f, 1.2f);
            Color sCol = s < 4 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.Spawn<VoidSparkPrt>(pos, sVel, sCol, 1.0f);
        }
    }

    internal static void PresentFleetingStepBurstClient(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        for (int p = 0; p < 12; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(4.5f, 4.5f);
            Color pCol = Main.rand.NextBool()
                ? new Color(238, 26, 56, 230)
                : new Color(185, 45, 255, 220);
            WeepParticles.Spawn<CrimsonPetalPrt>(
                pos + Main.rand.NextVector2Circular(16f, 16f),
                pVel,
                pCol,
                0.8f
            );
        }
        for (int s = 0; s < 8; s++)
        {
            Vector2 sVel = Main.rand.NextVector2Circular(5.5f, 5.5f);
            Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.Spawn<VoidSparkPrt>(pos, sVel, sCol, 0.9f);
        }
    }

    private static bool HasActiveMirageWeftThread(int ownerWhoAmI)
    {
        int threadType = ModContent.ProjectileType<MirageWeftThread>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && CasterProjectile.Slot(p) == ownerWhoAmI && p.type == threadType)
                return true;
        }
        return false;
    }

    private void SpawnFleetingStepParticles(Vector2 burstCenter)
    {
        if (Owner == null)
            return;

        for (int p = 0; p < 12; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(4.5f, 4.5f);
            Color pCol = Main.rand.NextBool()
                ? new Color(238, 26, 56, 230)
                : new Color(185, 45, 255, 220);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                CasterProjectile.Slot(Projectile),
                burstCenter + Main.rand.NextVector2Circular(16f, 16f),
                pVel,
                NaughtDomainAttackVisuals.Tint(pCol, domainRed),
                0.8f
            );
        }
        for (int s = 0; s < 8; s++)
        {
            Vector2 sVel = Main.rand.NextVector2Circular(5.5f, 5.5f);
            Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                Owner.MountedCenter,
                sVel,
                NaughtDomainAttackVisuals.Tint(sCol, domainRed),
                0.9f
            );
        }
    }
}
