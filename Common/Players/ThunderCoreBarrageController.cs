using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned Thunder Core barrage queue, interval scheduler, and strike target resolver.
/// Pure 0-cycle leaf; caller performs the actual projectile spawn.
/// </summary>
internal sealed class ThunderCoreBarrageController
{
    private int pendingBolts;
    private int cooldown;
    private WeepNpcRef primaryTarget;
    private Vector2 fallbackOrigin = Vector2.Zero;
    private DomainEligibilityParams domainEligibility;
    private int barrageId;

    internal int PendingBolts => pendingBolts;
    internal DomainEligibilityParams DomainEligibility => domainEligibility;
    internal int LastRewardedBarrage { get; set; }

    internal void Clear()
    {
        pendingBolts = 0;
        cooldown = 0;
        primaryTarget = default;
        fallbackOrigin = Vector2.Zero;
        domainEligibility = DomainEligibilityParams.None;
    }

    internal void ResetIds()
    {
        barrageId = 0;
        LastRewardedBarrage = 0;
    }

    internal void Queue(
        int primaryTargetWhoAmI,
        Vector2 fallbackPos,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    )
    {
        pendingBolts = WeepBalance.ThunderBoltTotalCount;
        cooldown = 0;
        primaryTarget = WeepNpcRef.Of(primaryTargetWhoAmI);
        fallbackOrigin = fallbackPos;
        domainEligibility = eligibility;
        barrageId++;
    }

    internal bool TryTickAndPrepareBolt(
        Player player,
        bool frozen,
        out Vector2 strikePos,
        out int currentBarrageId,
        out DomainEligibilityParams eligibility
    )
    {
        strikePos = Vector2.Zero;
        currentBarrageId = 0;
        eligibility = DomainEligibilityParams.None;

        if (pendingBolts <= 0 || frozen || ChrysosDebug.TickPassiveCooldown(ref cooldown))
            return false;

        NPC? target = ResolveTarget(player.MountedCenter);
        Vector2 resolvedFallback =
            fallbackOrigin != Vector2.Zero
                ? fallbackOrigin
                : player.Center + new Vector2(player.direction * 200f, 0f);
        Vector2 baseOrigin = target != null ? target.Center : resolvedFallback;
        strikePos =
            baseOrigin
            + new Vector2(Main.rand.NextFloat(-68f, 68f), Main.rand.NextFloat(-24f, 24f));
        currentBarrageId = barrageId;
        eligibility = domainEligibility;

        pendingBolts--;
        if (pendingBolts == 0)
            domainEligibility = DomainEligibilityParams.None;
        cooldown =
            pendingBolts > 0
                ? ChrysosDebug.PassiveCooldown(WeepBalance.ThunderBoltIntervalTicks)
                : 0;
        return true;
    }

    private NPC? ResolveTarget(Vector2 playerMountedCenter)
    {
        NPC? primary = primaryTarget.Resolve();
        if (primary != null && IsValidTarget(primary))
            return primary;

        NPC? nearest = null;
        float bestDistSq = 1600f * 1600f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!IsValidTarget(candidate))
                continue;

            float dSq = Vector2.DistanceSquared(playerMountedCenter, candidate.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                nearest = candidate;
            }
        }

        primaryTarget = WeepNpcRef.Of(nearest?.whoAmI ?? -1);
        return nearest;
    }

    private static bool IsValidTarget(NPC npc) =>
        npc.active && !npc.friendly && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy);
}
