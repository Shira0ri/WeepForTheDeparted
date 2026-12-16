using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private void CheckPortalIntersections(ActiveSlash slash, Vector2 center, float lt, float sweepP)
    {
        if (Owner is not { } owner || !WeepNet.Authority)
            return;

        var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
        bool inDomain =
            slash.DomainRed || naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter);
        if (inDomain)
            return;

        float startU = MathHelper.Clamp(slash.LastPortalSweepP, 0.05f, 0.95f);
        float endU = MathHelper.Clamp(sweepP, 0.05f, 0.95f);
        slash.LastPortalSweepP = sweepP;

        const int subSteps = 3;
        Vector2 aimDir = slash.Aim.ToRotationVector2();
        for (int s = 1; s <= subSteps; s++)
        {
            float u = MathHelper.Lerp(startU, endU, (float)s / subSteps);
            Vector2 tip = NaughtSlashArcRenderer.OuterPointAt(in slash.Def, center, u, lt);
            CheckBeat3PortalsAlongSegment(owner, naughtPlayer, slash, center, tip, aimDir);
            CheckCrossRiftPortalsAlongSegment(owner, naughtPlayer, slash, center, tip);
        }
    }

    private void CheckBeat3PortalsAlongSegment(
        Player owner,
        NaughtPlayer naughtPlayer,
        ActiveSlash slash,
        Vector2 bladeStart,
        Vector2 bladeEnd,
        Vector2 aimDir
    )
    {
        SpatialPortalPool pool = SpatialPortalSystem.GetPool(owner.whoAmI);
        int count = pool.Count;
        for (int i = 0; i < count; i++)
        {
            SpatialPortalPool.Entry entry = pool[i];
            if (
                !SpatialPortalPool.Geometry.IntersectsBladeSegment(
                    bladeStart,
                    bladeEnd,
                    entry.Position,
                    entry.Angle,
                    WeepBalance.SpatialPortalTearHalfLengthPx,
                    WeepBalance.SpatialPortalHitRadiusPx
                )
            )
                continue;

            if (!slash.HitPortals.Add(entry.Id))
                continue;

            if (entry.State == SpatialPortalPool.State.Closed)
            {
                SpatialPortalSystem.TryCrackOpen(owner, entry.Id, aimDir);
                continue;
            }

            HandleOpenPortalHit(
                owner,
                naughtPlayer,
                slash,
                entry.Id,
                isBeat3Portal: true,
                entry.Position
            );
        }
    }

    private void CheckCrossRiftPortalsAlongSegment(
        Player owner,
        NaughtPlayer naughtPlayer,
        ActiveSlash slash,
        Vector2 bladeStart,
        Vector2 bladeEnd
    )
    {
        int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (
                proj.type != riftType
                || proj.ModProjectile is not OctoboltCrossRift rift
                || !rift.IsSlashableOpenPortal
                || rift.Owner?.whoAmI != owner.whoAmI
            )
                continue;

            float radiusSq = rift.RiftRadius * rift.RiftRadius;
            if (
                SpatialPortalPool.Geometry.DistanceSegmentToPointSquared(
                    bladeStart,
                    bladeEnd,
                    rift.Projectile.Center
                ) > radiusSq
            )
                continue;

            if (!slash.HitPortals.Add(rift.PortalHitKey))
                continue;

            HandleOpenPortalHit(
                owner,
                naughtPlayer,
                slash,
                rift.PortalHitKey,
                isBeat3Portal: false,
                rift.Projectile.Center
            );
        }
    }

    private void HandleOpenPortalHit(
        Player owner,
        NaughtPlayer naughtPlayer,
        ActiveSlash slash,
        uint portalKey,
        bool isBeat3Portal,
        Vector2 portalPos
    )
    {
        int beatDamage = ResolveBeatDamage(naughtPlayer, slash);
        Vector2 aimDir = slash.Aim.ToRotationVector2();

        if (isBeat3Portal)
            SpatialPortalSystem.NotifyPortalFlare(owner, portalKey, aimDir);
        else
            SpatialPortalSystem.SpawnPortalFlareSparks(portalPos, aimDir);

        if (slash.PortalSureHitCount == 0)
        {
            ExecutePortalSureHit(owner, slash, beatDamage, aimDir);
        }
        else
        {
            int echoIndex = slash.PortalSureHitCount;
            int echoDamage = Math.Max(
                1,
                (int)MathF.Round(beatDamage * WeepBalance.SpatialPortalEchoDamageMult)
            );
            int delay =
                WeepBalance.SpatialPortalEchoBaseDelayTicks
                + (echoIndex - 1) * WeepBalance.SpatialPortalEchoStepDelayTicks;

            SpatialPortalSystem.EnqueueEcho(
                owner,
                new SpatialPortalPool.EchoOrder
                {
                    DelayTicks = delay,
                    Beat = slash.Beat,
                    Aim = aimDir,
                    Damage = echoDamage,
                    CritChance = Projectile.CritChance,
                    KnockBack = Projectile.knockBack,
                    EchoIndex = echoIndex,
                    PhysicalHitNpcIds = SnapshotHitTargets(slash.HitTargets),
                }
            );
        }

        slash.PortalSureHitCount++;
    }

    private void ExecutePortalSureHit(
        Player owner,
        ActiveSlash slash,
        int beatDamage,
        Vector2 aimDir
    )
    {
        // Keep slash.HitTargets strictly for physical hits so multi-portal echoes can still strike the boss.
        NPC? target = SelectPortalSureHitTarget(owner, slash.HitTargets, null);
        if (target == null)
            return;

        ApplySureHitStrike(
            owner,
            slash,
            target,
            beatDamage,
            targetIndex: 0,
            setImmunity: false,
            triggerMiniCut: false
        );
        SpatialPortalSystem.NotifyPortalStrikeFeedback(
            owner,
            target.Center,
            aimDir,
            slash.Beat,
            isEcho: false,
            echoIndex: 0
        );
    }

    internal static void ExecuteDelayedPortalEcho(
        Player owner,
        in SpatialPortalPool.EchoOrder order
    )
    {
        if (!WeepNet.Authority || !owner.active || owner.dead)
            return;

        NPC? target = SelectPortalSureHitTarget(owner, null, order.PhysicalHitNpcIds);
        if (target == null)
            return;

        NaughtHeldSwing? swing = CasterProjectile.Find<NaughtHeldSwing>(owner.whoAmI);
        if (swing != null)
        {
            swing.ApplySureHitStrikeCore(
                owner,
                slash: null,
                target,
                order.Damage,
                order.CritChance,
                order.KnockBack,
                order.Beat,
                order.Aim.ToRotation(),
                order.EchoIndex,
                setImmunity: false
            );
        }
        else
        {
            ApplyEchoStrikeFallback(owner, order, target);
        }

        SpatialPortalSystem.NotifyPortalStrikeFeedback(
            owner,
            target.Center,
            order.Aim,
            order.Beat,
            isEcho: true,
            order.EchoIndex
        );
    }

    private static void ApplyEchoStrikeFallback(
        Player owner,
        in SpatialPortalPool.EchoOrder order,
        NPC npc
    )
    {
        int hitDir = npc.Center.X >= owner.MountedCenter.X ? 1 : -1;
        NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(DamageClass.Melee, hitDir);
        bool crit = Main.rand.Next(100) < order.CritChance;
        var hit = modifiers.ToHitInfo(
            order.Damage,
            crit,
            order.KnockBack,
            damageVariation: true,
            owner.luck
        );

        _ = npc.StrikeNPC(hit);
        if (Main.netMode != NetmodeID.SinglePlayer)
            NetMessage.SendStrikeNPC(npc, in hit);

        float diagonalSign = ((order.Beat + order.EchoIndex) & 1) == 0 ? 1f : -1f;
        float cutAngle = order.Aim.ToRotation() + diagonalSign * 0.62f;
        DismemberNet.TriggerMiniCut(
            owner,
            npc,
            cutAngle,
            WeepBalance.SureHitMiniCutMinTicks + 6,
            WeepBalance.SureHitMiniCutHoldTicks
        );
    }

    private static NPC? SelectPortalSureHitTarget(
        Player owner,
        HashSet<int>? excludedSet,
        int[]? excludedArray
    )
    {
        NPC? best = null;
        bool bestIsBoss = false;
        float bestDistSq = float.MaxValue;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsValidSureHitNpc(npc))
                continue;

            if (excludedSet != null && excludedSet.Contains(npc.whoAmI))
                continue;

            if (excludedArray != null && Array.IndexOf(excludedArray, npc.whoAmI) >= 0)
                continue;

            if (
                !SpatialPortalPool.Geometry.IsWithinScreenBox(
                    owner.Center,
                    npc.Center,
                    WeepBalance.SureHitScreenHalfWidthPx,
                    WeepBalance.SureHitScreenHalfHeightPx
                )
            )
                continue;

            float distSq = Vector2.DistanceSquared(owner.Center, npc.Center);
            if (
                best == null
                || (npc.boss && !bestIsBoss)
                || (npc.boss == bestIsBoss && distSq < bestDistSq)
            )
            {
                best = npc;
                bestIsBoss = npc.boss;
                bestDistSq = distSq;
            }
        }

        return best;
    }

    private static int[] SnapshotHitTargets(HashSet<int> hitTargets)
    {
        if (hitTargets.Count == 0)
            return Array.Empty<int>();

        int[] copy = new int[hitTargets.Count];
        hitTargets.CopyTo(copy);
        return copy;
    }
}
