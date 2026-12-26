using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

internal sealed partial class OctoboltVolleyController
{
    private struct CycleVolleyState
    {
        public List<Vector2>? CloneAnchors;
        public List<int>? CloneSlots;
        public Dictionary<int, (int Owner, int Identity)>? CloneIdentities;
        public List<byte>? ClonePoses;
        public List<sbyte>? CloneFacings;
        public List<CollectorLegPlan>? Legs;
        public Dictionary<WeepNpcRef, int>? DashHitCounts;
        public int LegIndex;
        public int LaunchCloneSlot;
        public bool LaunchedFirstClone;
        public int PendingAbsorbSlot;
        public int PendingAbsorbTimer;
        public byte Tier;
        public uint CycleId;
        public int StartDelay;
        public int BaseCutsRemaining;
        public int BonusCutsRemaining;
        public int Cooldown;
        public WeepNpcRef TargetRef;
        public Vector2 FallbackTargetCenter;
        public Vector2 RewardOrigin;
        public int BaseCutDamage;
        public int BonusCutDamage;
        public int FinalePrimaryDamage;
        public int FinaleSplashDamage;
        public float FinaleRadius;
        public bool PendingFinale;
        public bool PendingCycleRewards;

        public readonly bool HasWork =>
            (Legs != null && LegIndex < Legs.Count)
            || BaseCutsRemaining > 0
            || BonusCutsRemaining > 0
            || PendingFinale
            || PendingCycleRewards;
    }

    private readonly NaughtPlayer owner;
    private Player Player => owner.Player;
    private CycleVolleyState cycleVolley;
    private uint lastScheduledCycleId;
    private uint lastConsumedCycleId;
    private readonly Dictionary<WeepNpcRef, int> pendingDashHits = new(8);
    private uint pendingDashCycleId;
    private static readonly List<(
        uint Seq,
        Vector2 Pos,
        int Slot,
        byte Pose,
        sbyte Facing
    )> cloneGatherScratch = new(8);
    private readonly List<(NaughtClone Clone, int Slot)> fuseClonesScratch = new(8);

    public OctoboltVolleyController(NaughtPlayer owner) => this.owner = owner;

    internal static void ClearStaticScratch() => cloneGatherScratch.Clear();

    public void Clear()
    {
        ClearVolleyState();
        pendingDashHits.Clear();
        fuseClonesScratch.Clear();
        cloneGatherScratch.Clear();
        pendingDashCycleId = 0;
        lastScheduledCycleId = 0;
        lastConsumedCycleId = 0;
    }

    public void RecordDashHit(NPC anchor, uint cycleId)
    {
        if (!anchor.active)
            return;

        var npcRef = WeepNpcRef.Of(anchor.whoAmI);
        if (npcRef.Slot == ushort.MaxValue)
            return;

        if (
            cycleVolley.HasWork
            && (owner.HasShadowMarionette || (cycleId != 0 && cycleVolley.CycleId == cycleId))
        )
        {
            cycleVolley.DashHitCounts ??= new Dictionary<WeepNpcRef, int>(8);
            cycleVolley.DashHitCounts.TryGetValue(npcRef, out int activeCount);
            cycleVolley.DashHitCounts[npcRef] = activeCount + 1;
            return;
        }

        if (!owner.HasShadowMarionette && cycleId != 0 && pendingDashCycleId != cycleId)
        {
            pendingDashHits.Clear();
            pendingDashCycleId = cycleId;
        }
        else if (cycleId != 0 && pendingDashCycleId == 0)
        {
            pendingDashCycleId = cycleId;
        }

        pendingDashHits.TryGetValue(npcRef, out int count);
        pendingDashHits[npcRef] = count + 1;
    }

    public NPC? FindActiveVolleyTarget(Vector2 preferredOrigin) =>
        owner.FindCycleSlashTarget(preferredOrigin, cycleVolley.DashHitCounts);

    private Dictionary<WeepNpcRef, int>? GetPendingDashHitsForCycle(uint cycleId)
    {
        if (pendingDashHits.Count == 0)
            return null;

        if (owner.HasShadowMarionette || cycleId == 0 || pendingDashCycleId == cycleId)
            return pendingDashHits;

        return null;
    }

    private void ClearPendingDashHitsForCycle(uint cycleId)
    {
        if (GetPendingDashHitsForCycle(cycleId) is not null)
        {
            pendingDashHits.Clear();
            pendingDashCycleId = 0;
        }
    }

    private void TransferPendingDashHits(uint cycleId)
    {
        cycleVolley.DashHitCounts ??= new Dictionary<WeepNpcRef, int>(8);
        cycleVolley.DashHitCounts.Clear();

        if (GetPendingDashHitsForCycle(cycleId) is not null)
        {
            foreach (KeyValuePair<WeepNpcRef, int> entry in pendingDashHits)
                cycleVolley.DashHitCounts[entry.Key] = entry.Value;
            pendingDashHits.Clear();
            pendingDashCycleId = 0;
        }
    }

    private void ClearVolleyState()
    {
        cycleVolley.CloneAnchors?.Clear();
        cycleVolley.CloneSlots?.Clear();
        cycleVolley.CloneIdentities?.Clear();
        cycleVolley.ClonePoses?.Clear();
        cycleVolley.CloneFacings?.Clear();
        cycleVolley.Legs?.Clear();
        cycleVolley.DashHitCounts?.Clear();
        cycleVolley.LegIndex = 0;
        cycleVolley.LaunchCloneSlot = -1;
        cycleVolley.LaunchedFirstClone = false;
        cycleVolley.PendingAbsorbSlot = -1;
        cycleVolley.PendingAbsorbTimer = 0;
        cycleVolley.Tier = 0;
        cycleVolley.CycleId = 0;
        cycleVolley.StartDelay = 0;
        cycleVolley.BaseCutsRemaining = 0;
        cycleVolley.BonusCutsRemaining = 0;
        cycleVolley.Cooldown = 0;
        cycleVolley.TargetRef = default;
        cycleVolley.FallbackTargetCenter = Vector2.Zero;
        cycleVolley.RewardOrigin = Vector2.Zero;
        cycleVolley.BaseCutDamage = 0;
        cycleVolley.BonusCutDamage = 0;
        cycleVolley.FinalePrimaryDamage = 0;
        cycleVolley.FinaleSplashDamage = 0;
        cycleVolley.FinaleRadius = 0f;
        cycleVolley.PendingFinale = false;
        cycleVolley.PendingCycleRewards = false;
    }

    public void Update()
    {
        if (!cycleVolley.HasWork || NihilityTimeStopSystem.IsFrozen)
            return;

        if (cycleVolley.StartDelay > 0)
        {
            cycleVolley.StartDelay--;
            if (cycleVolley.StartDelay > 0)
                return;
        }

        if (cycleVolley.PendingAbsorbTimer > 0)
        {
            cycleVolley.PendingAbsorbTimer--;
            if (cycleVolley.PendingAbsorbTimer == 0 && cycleVolley.PendingAbsorbSlot >= 0)
            {
                ConsumeCloneSlotNow(cycleVolley.PendingAbsorbSlot);
                cycleVolley.PendingAbsorbSlot = -1;
            }
        }

        if (cycleVolley.Cooldown > 0)
            cycleVolley.Cooldown--;

        if (cycleVolley.Cooldown <= 0)
            TryDispatchNextCycleStep();
    }

    public void StartCloneChainFuse(int triggerProjWhoAmI = -1)
    {
        Flush();

        fuseClonesScratch.Clear();
        NaughtClone.ForEachOwnerClone(Player.whoAmI, clone =>
        {
            if (!clone.IsMarionetteIndefinite && !clone.SyncDissipating && !clone.IsBeingCollected)
            {
                clone.AwaitingChainEnd = false;
                fuseClonesScratch.Add((clone, clone.Projectile.whoAmI));
            }
        });

        if (fuseClonesScratch.Count == 0)
            return;

        int totalCloneLifetime = ScheduleOctoboltCycleFromFuse(fuseClonesScratch);
        for (int i = 0; i < fuseClonesScratch.Count; i++)
        {
            (NaughtClone clone, int slot) = fuseClonesScratch[i];
            int offset = triggerProjWhoAmI >= 0 && slot > triggerProjWhoAmI ? 1 : 0;
            clone.Projectile.timeLeft = totalCloneLifetime + offset;
            if (Main.netMode == NetmodeID.Server)
                clone.Projectile.netUpdate = true;
        }
        fuseClonesScratch.Clear();
    }

    private int ScheduleOctoboltCycleFromFuse(List<(NaughtClone Clone, int Slot)> fuseClones)
    {
        fuseClones.Sort(static (a, b) => a.Clone.SpawnSequence.CompareTo(b.Clone.SpawnSequence));
        int count = fuseClones.Count;
        int tier = Math.Clamp(count, 1, 3);
        ComputeCycleMetrics(
            tier,
            count,
            out int baseCuts,
            out int bonusCuts,
            out float baseCutMult,
            out float bonusCutMult,
            out float finaleMult,
            out NaughtBalanceProfile profile
        );

        Vector2 rewardOrigin = fuseClones[^1].Clone.Projectile.Center;
        uint cycleId = fuseClones[0].Clone.CycleId;
        TransferPendingDashHits(cycleId);
        NPC? slashTarget = owner.FindCycleSlashTarget(rewardOrigin, cycleVolley.DashHitCounts);

        ResetCloneBuffers();
        for (int i = 0; i < count; i++)
        {
            NaughtClone cl = fuseClones[i].Clone;
            cycleVolley.CloneAnchors!.Add(cl.Projectile.Center);
            cycleVolley.CloneSlots!.Add(fuseClones[i].Slot);
            cycleVolley.ClonePoses!.Add(cl.PoseVariant);
            cycleVolley.CloneFacings!.Add((sbyte)(cl.SnapshotDirection >= 0 ? 1 : -1));
        }

        if (cycleId != 0)
            lastScheduledCycleId = cycleId;

        int holdTicks = owner.ScaleAbilityTicks(
            WeepOctoboltTuning.CollectorInitialHoldTicks,
            minTicks: 6
        );
        PopulateVolleyParameters(
            tier,
            cycleId,
            holdTicks,
            baseCuts,
            bonusCuts,
            baseCutMult,
            bonusCutMult,
            finaleMult,
            profile,
            slashTarget,
            rewardOrigin,
            deferRewards: true
        );
        int totalCollectionTicks = BuildCollectorLegPlan(baseCuts, bonusCuts);

        return holdTicks + totalCollectionTicks + WeepOctoboltTuning.CollectorCloneBufferTicks;
    }

    public void OnCloneCycleComplete(
        Vector2 clonePosition,
        int expiringCloneCount = 1,
        uint cycleId = 0
    )
    {
        if (cycleId != 0 && (cycleId == lastScheduledCycleId || cycleId == lastConsumedCycleId))
            return;

        if (owner.HasLastCloneCycleFrame && Main.GameUpdateCount == owner.LastCloneCycleFrame)
            return;

        owner.HasLastCloneCycleFrame = true;
        owner.LastCloneCycleFrame = Main.GameUpdateCount;
        if (cycleId != 0)
            lastConsumedCycleId = cycleId;

        expiringCloneCount = Math.Max(1, expiringCloneCount);

        if (cycleVolley.HasWork && WeepNet.Authority)
            Flush();

        GrantCycleRewards(clonePosition);

        int tier = Math.Clamp(expiringCloneCount, 1, 3);
        ComputeCycleMetrics(
            tier,
            expiringCloneCount,
            out int baseCuts,
            out int bonusCuts,
            out float baseCutMult,
            out float bonusCutMult,
            out float finaleMult,
            out NaughtBalanceProfile profile
        );

        NPC? slashTarget = owner.FindCycleSlashTarget(
            clonePosition,
            GetPendingDashHitsForCycle(cycleId)
        );
        if (slashTarget == null)
        {
            ClearPendingDashHitsForCycle(cycleId);
            return;
        }

        StartImmediateCycleVolley(
            tier,
            cycleId,
            baseCuts,
            bonusCuts,
            baseCutMult,
            bonusCutMult,
            finaleMult,
            profile,
            slashTarget,
            clonePosition
        );
    }

    private void StartImmediateCycleVolley(
        int tier,
        uint cycleId,
        int baseCuts,
        int bonusCuts,
        float baseCutMult,
        float bonusCutMult,
        float finaleMult,
        NaughtBalanceProfile profile,
        NPC slashTarget,
        Vector2 clonePosition
    )
    {
        TransferPendingDashHits(cycleId);
        ResetCloneBuffers();
        CollectCloneAnchors(
            clonePosition,
            cycleVolley.CloneAnchors!,
            cycleVolley.CloneSlots!,
            cycleVolley.ClonePoses!,
            cycleVolley.CloneFacings!
        );
        PopulateVolleyParameters(
            tier,
            cycleId,
            startDelay: 0,
            baseCuts,
            bonusCuts,
            baseCutMult,
            bonusCutMult,
            finaleMult,
            profile,
            slashTarget,
            clonePosition,
            deferRewards: false
        );
        BuildCollectorLegPlan(baseCuts, bonusCuts);

        if (!NihilityTimeStopSystem.IsFrozen && WeepNet.Authority)
            TryDispatchNextCycleStep();
    }

    private void ResetCloneBuffers()
    {
        cycleVolley.CloneAnchors ??= new List<Vector2>(8);
        cycleVolley.CloneSlots ??= new List<int>(8);
        cycleVolley.ClonePoses ??= new List<byte>(8);
        cycleVolley.CloneFacings ??= new List<sbyte>(8);
        cycleVolley.CloneAnchors.Clear();
        cycleVolley.CloneSlots.Clear();
        cycleVolley.ClonePoses.Clear();
        cycleVolley.CloneFacings.Clear();
    }

    public void Flush()
    {
        if (!WeepNet.Authority || !cycleVolley.HasWork)
            return;

        int totalFlushDmg = 0;
        if (cycleVolley.Legs != null)
            for (int i = cycleVolley.LegIndex; i < cycleVolley.Legs.Count; i++)
                if (cycleVolley.Legs[i].DealsDamage)
                    totalFlushDmg += cycleVolley.Legs[i].Damage;
        if (totalFlushDmg > 0)
        {
            NPC? target = ResolveVolleyTarget();
            if (target != null)
            {
                int hitDir = target.Center.X >= Player.MountedCenter.X ? 1 : -1;
                owner.StrikeNPC(
                    target,
                    totalFlushDmg,
                    hitDir,
                    crit: null,
                    knockBack: 3.5f,
                    isUltimate: false,
                    isE6InheritedUlt: true
                );
            }

            cycleVolley.BaseCutsRemaining = 0;
            cycleVolley.BonusCutsRemaining = 0;
        }

        if (cycleVolley.PendingFinale)
        {
            DispatchOctoboltFinale();
        }
        else
        {
            ConsumeRemainingVolleyClones();
            GrantDeferredCycleRewards();
            ClearVolleyState();
        }
    }
}
