using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public void ClearPendingThunderBarrage()
    {
        pendingThunderBolts = 0;
        thunderBoltCooldown = 0;
        thunderPrimaryTarget = default;
        thunderFallbackOrigin = Vector2.Zero;
        thunderDomainEligibility = DomainEligibilityParams.None;
    }

    public void QueueThunderCoreBarrage(
        int primaryTargetWhoAmI,
        Vector2 fallbackOrigin,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    )
    {
        pendingThunderBolts = ThunderBoltTotalCount;
        thunderBoltCooldown = 0;
        thunderPrimaryTarget = WeepNpcRef.Of(primaryTargetWhoAmI);
        thunderFallbackOrigin = fallbackOrigin;
        thunderDomainEligibility = eligibility;
        thunderBarrageId++;
    }

    private void TryDispatchNextThunderBolt()
    {
        if (pendingThunderBolts <= 0)
            return;

        NPC? target = ResolveThunderBoltTarget();
        Vector2 fallbackOrigin =
            thunderFallbackOrigin != Vector2.Zero
                ? thunderFallbackOrigin
                : Player.Center + new Vector2(Player.direction * 200f, 0f);
        Vector2 baseOrigin = target != null ? target.Center : fallbackOrigin;
        Vector2 strikePos =
            baseOrigin
            + new Vector2(Main.rand.NextFloat(-68f, 68f), Main.rand.NextFloat(-24f, 24f));

        int boltIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            strikePos,
            Vector2.Zero,
            ModContent.ProjectileType<ThunderCoreBolt>(),
            GetNaughtAbilityDamage(WeepBalance.Active.ThunderCoreBoltMult),
            4f,
            Player.whoAmI,
            ai0: thunderBarrageId
        );
        if (
            boltIdx >= 0
            && boltIdx < Main.maxProjectiles
            && Main.projectile[boltIdx].ModProjectile is ThunderCoreBolt bolt
        )
        {
            bolt.DomainEligibilityParams = thunderDomainEligibility;
            bolt.Init(strikePos);
            if (Main.netMode == NetmodeID.Server)
                Main.projectile[boltIdx].netUpdate = true;
        }

        pendingThunderBolts--;
        if (pendingThunderBolts == 0)
            thunderDomainEligibility = DomainEligibilityParams.None;
        thunderBoltCooldown =
            pendingThunderBolts > 0 ? ChrysosDebug.PassiveCooldown(ThunderBoltIntervalTicks) : 0;
    }

    private NPC? ResolveThunderBoltTarget()
    {
        NPC? primary = thunderPrimaryTarget.Resolve();
        if (primary != null && IsValidThunderTarget(primary))
            return primary;

        NPC? nearest = null;
        float bestDistSq = 1600f * 1600f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!IsValidThunderTarget(candidate))
                continue;
            float dSq = Vector2.DistanceSquared(Player.MountedCenter, candidate.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                nearest = candidate;
            }
        }

        thunderPrimaryTarget = WeepNpcRef.Of(nearest?.whoAmI ?? -1);
        return nearest;
    }

    private static bool IsValidThunderTarget(NPC npc) =>
        npc.active && !npc.friendly && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy);

    private OctoboltVolleyController? octoboltVolley;
    private OctoboltVolleyController OctoboltVolley => octoboltVolley ??= new(this);

    private void ClearPendingCycleVolley() => octoboltVolley?.Clear();

    private void UpdatePendingCycleVolley() => octoboltVolley?.Update();

    internal void StartCloneChainFuse(int triggerProjWhoAmI = -1) =>
        OctoboltVolley.StartCloneChainFuse(triggerProjWhoAmI);

    internal void RecordOctoboltDashHit(NPC anchor, uint cycleId) =>
        OctoboltVolley.RecordDashHit(anchor, cycleId);

    internal NPC? FindOctoboltVolleyTarget(Vector2 preferredOrigin) =>
        octoboltVolley != null
            ? octoboltVolley.FindActiveVolleyTarget(preferredOrigin)
            : FindCycleSlashTarget(preferredOrigin);

    public void OnCloneCycleComplete(
        Vector2 clonePosition,
        int expiringCloneCount = 1,
        uint cycleId = 0
    ) => OctoboltVolley.OnCloneCycleComplete(clonePosition, expiringCloneCount, cycleId);

    public void FlushPendingOctoboltCycle() => octoboltVolley?.Flush();

    internal float PickNextCycleSlashAngle()
    {
        float angle;
        if (lastCycleSlashAngle is { } previousAngle)
        {
            float step = Main.rand.NextFloat(0.95f, 1.85f) * (Main.rand.NextBool() ? 1f : -1f);
            angle = MathHelper.WrapAngle(previousAngle + step);
        }
        else
        {
            angle = Main.rand.NextFloat(-MathHelper.Pi, MathHelper.Pi);
        }

        lastCycleSlashAngle = angle;
        return angle;
    }

    internal static bool IsValidCycleSlashTarget(NPC? npc)
    {
        if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.life <= 0)
            return false;

        if (npc.type == NPCID.TargetDummy)
            return true;

        if (npc.dontTakeDamage)
            return false;

        bool isBoss = CrimsonKnotGlobalNpc.IsBossTarget(npc);
        return isBoss || npc.CanBeChasedBy();
    }

    internal NPC? FindCycleSlashTarget(
        Vector2 preferredOrigin,
        Dictionary<WeepNpcRef, int>? dashHitCounts = null
    )
    {
        NPC? target = FindPrioritizedEnemy(
            preferredOrigin,
            1800f,
            ignoreMaxedKnots: false,
            ignoreInvulnerable: true,
            dashHitCounts
        );
        if (IsValidCycleSlashTarget(target))
            return target;

        if (preferredOrigin != Player.MountedCenter)
        {
            target = FindPrioritizedEnemy(
                Player.MountedCenter,
                1800f,
                ignoreMaxedKnots: false,
                ignoreInvulnerable: true,
                dashHitCounts
            );
            if (IsValidCycleSlashTarget(target))
                return target;
        }

        return null;
    }

    public static NPC? FindHighestHpEnemy(
        Vector2 searchOrigin,
        float maxDistance = 1800f,
        bool ignoreMaxedKnots = false,
        bool ignoreInvulnerable = false,
        NPC? excludedAnchor = null
    ) =>
        FindPrioritizedEnemy(
            searchOrigin,
            maxDistance,
            ignoreMaxedKnots,
            ignoreInvulnerable,
            dashHitCounts: null,
            excludedAnchor: excludedAnchor
        );

    internal static NPC? FindPrioritizedEnemy(
        Vector2 searchOrigin,
        float maxDistance = 1800f,
        bool ignoreMaxedKnots = false,
        bool ignoreInvulnerable = false,
        Dictionary<WeepNpcRef, int>? dashHitCounts = null,
        NPC? excludedAnchor = null
    )
    {
        NPC? target = null;
        int highestPriority = -1;
        int highestDashHits = -1;
        int highestHp = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC other = Main.npc[i];
            if (
                !TryGetEnemyPriority(
                    other,
                    ignoreMaxedKnots,
                    ignoreInvulnerable,
                    out NPC? knotAnchor,
                    out int priority
                )
            )
                continue;

            if (knotAnchor != null && (knotAnchor == excludedAnchor || knotAnchor.life <= 0))
                continue;

            if (Vector2.Distance(searchOrigin, other.Center) >= maxDistance)
                continue;

            int dashHits = 0;
            if (dashHitCounts is { Count: > 0 })
            {
                NPC anchorForHits = knotAnchor ?? other;
                dashHitCounts.TryGetValue(WeepNpcRef.Of(anchorForHits.whoAmI), out dashHits);
            }

            if (
                IsBetterEnemyTarget(
                    priority,
                    dashHits,
                    other.life,
                    highestPriority,
                    highestDashHits,
                    highestHp
                )
            )
            {
                highestPriority = priority;
                highestDashHits = dashHits;
                highestHp = other.life;
                target = other;
            }
        }

        return target != null ? CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) : null;
    }

    private static bool TryGetEnemyPriority(
        NPC other,
        bool ignoreMaxedKnots,
        bool ignoreInvulnerable,
        out NPC? knotAnchor,
        out int priority
    )
    {
        knotAnchor = null;
        priority = -1;
        if (!other.active || other.friendly || other.isLikeATownNPC || other.lifeMax <= 5)
            return false;

        bool isDummy = other.type == NPCID.TargetDummy;
        bool isBoss = CrimsonKnotGlobalNpc.IsBossTarget(other);
        if (!other.CanBeChasedBy() && !isDummy && !isBoss)
            return false;

        if (ignoreInvulnerable && other.dontTakeDamage && !isDummy)
            return false;

        knotAnchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(other);
        if (
            ignoreInvulnerable
            && knotAnchor != null
            && knotAnchor.dontTakeDamage
            && knotAnchor.type != NPCID.TargetDummy
        )
            return false;

        if (
            ignoreMaxedKnots
            && knotAnchor != null
            && knotAnchor.GetGlobalNPC<CrimsonKnotGlobalNpc>()
                is { CrimsonKnotStacks: >= CrimsonKnotGlobalNpc.MaxKnotStacks }
        )
            return false;

        if (isBoss)
            priority = 2;
        else if (!isDummy)
            priority = 1;
        else
            priority = 0;
        return true;
    }

    private static bool IsBetterEnemyTarget(
        int priority,
        int dashHits,
        int hp,
        int bestPriority,
        int bestDashHits,
        int bestHp
    ) =>
        priority > bestPriority
        || (
            priority == bestPriority
            && (dashHits > bestDashHits || (dashHits == bestDashHits && hp > bestHp))
        );
}
