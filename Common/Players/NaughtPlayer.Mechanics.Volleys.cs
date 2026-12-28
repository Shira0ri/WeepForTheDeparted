using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public void ClearPendingThunderBarrage() => ThunderBarrage.Clear();

    public void QueueThunderCoreBarrage(
        int primaryTargetWhoAmI,
        Vector2 fallbackOrigin,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    ) => ThunderBarrage.Queue(primaryTargetWhoAmI, fallbackOrigin, eligibility);

    private void TryDispatchNextThunderBolt(bool frozen)
    {
        if (
            !ThunderBarrage.TryTickAndPrepareBolt(
                Player,
                frozen,
                out Vector2 strikePos,
                out int barrageId,
                out DomainEligibilityParams eligibility
            )
        )
            return;

        int boltIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            strikePos,
            Vector2.Zero,
            WeepProjectileKinds.ThunderCoreBoltType,
            GetNaughtAbilityDamage(WeepBalance.Active.ThunderCoreBoltMult),
            4f,
            Player.whoAmI,
            ai0: barrageId
        );
        if (boltIdx >= 0 && boltIdx < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[boltIdx];
            proj.Center = strikePos;
            if (proj.ModProjectile is WeepBalance.IDomainEligibleProjectile eligible)
                eligible.DomainEligibilityParams = eligibility;
            if (Main.netMode == NetmodeID.Server)
                proj.netUpdate = true;
        }
    }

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

    internal static bool IsValidCycleSlashTarget(NPC? npc) =>
        CrimsonKnotTargeting.IsValidCycleSlashTarget(npc);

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
    ) =>
        CrimsonKnotTargeting.FindPrioritizedEnemy(
            searchOrigin,
            maxDistance,
            ignoreMaxedKnots,
            ignoreInvulnerable,
            dashHitCounts,
            excludedAnchor,
            isKnotMaxed: ignoreMaxedKnots ? IsKnotAnchorMaxed : null
        );

    private static bool IsKnotAnchorMaxed(NPC anchor) =>
        anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>()
            is { CrimsonKnotStacks: >= CrimsonKnotGlobalNpc.MaxKnotStacks };
}
