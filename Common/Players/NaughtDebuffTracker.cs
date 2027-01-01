using System;
using System.Collections.Generic;
using ChrysosLib;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned per-player debuff-dream cooldown tracker and attribution session counter.
/// Pure 0-cycle leaf with zero combat-peer SCC references.
/// </summary>
internal sealed class NaughtDebuffTracker
{
    private readonly Dictionary<int, ulong> selfCooldowns = new();
    private readonly Dictionary<int, ulong> alliedCooldowns = new();
    private readonly HashSet<int> lastHitReadyDebuffs = new();
    private ulong selfGlobalReadyAt;
    private ulong alliedGlobalReadyAt;
    private ulong lastHitTick;
    private bool hasLastHitTick;

    internal uint Session { get; private set; }
    internal ulong MirageWeftDebuffReadyAt { get; set; }
    internal int ReplicaSelfGlobalCooldown { get; set; }
    internal int ReplicaAlliedGlobalCooldown { get; set; }
    internal int ReplicaMirageWeftCooldown { get; set; }
    internal int LastHitReadyDebuffCount { get; private set; }
    internal uint LastHitUpdateSequence { get; private set; }

    internal void AdvanceSession() => Session++;

    internal void ResetTimers()
    {
        selfCooldowns.Clear();
        alliedCooldowns.Clear();
        selfGlobalReadyAt = 0;
        alliedGlobalReadyAt = 0;
        MirageWeftDebuffReadyAt = 0;
        ReplicaSelfGlobalCooldown = 0;
        ReplicaAlliedGlobalCooldown = 0;
        ReplicaMirageWeftCooldown = 0;
        ClearLastHitCount();
    }

    internal NaughtNetSyncState.ExtraHudSyncState CaptureExtraHud(ulong debuffTick) =>
        new(
            GetSelfGlobalCooldownRemaining(debuffTick),
            GetAlliedGlobalCooldownRemaining(debuffTick),
            GetMirageWeftCooldownRemaining(debuffTick),
            LastHitReadyDebuffCount
        );

    internal void ApplyExtraHud(in NaughtNetSyncState.ExtraHudSyncState extra)
    {
        ReplicaSelfGlobalCooldown = extra.SelfDebuffGlobalCd;
        ReplicaAlliedGlobalCooldown = extra.AlliedDebuffGlobalCd;
        ReplicaMirageWeftCooldown = extra.MirageWeftCd;
        SetReplicaLastHitCount(extra.LastHitReadyDebuffs);
    }

    internal void ClearLastHitCount()
    {
        lastHitReadyDebuffs.Clear();
        lastHitTick = 0;
        hasLastHitTick = false;
        LastHitReadyDebuffCount = 0;
    }

    internal void SetReplicaLastHitCount(int count)
    {
        int clamped = Math.Clamp(count, 0, ushort.MaxValue);
        if (clamped != LastHitReadyDebuffCount)
        {
            LastHitReadyDebuffCount = clamped;
            LastHitUpdateSequence++;
        }
    }

    internal int GetSelfGlobalCooldownRemaining(ulong now) =>
        GetRemainingTicks(selfGlobalReadyAt, now);

    internal int GetAlliedGlobalCooldownRemaining(ulong now) =>
        GetRemainingTicks(alliedGlobalReadyAt, now);

    internal int GetMirageWeftCooldownRemaining(ulong now) =>
        GetRemainingTicks(MirageWeftDebuffReadyAt, now);

    internal void TickReplicaTimers(bool frozen)
    {
        if (ChrysosDebug.NoPassiveCooldowns)
        {
            ReplicaSelfGlobalCooldown = 0;
            ReplicaAlliedGlobalCooldown = 0;
            ReplicaMirageWeftCooldown = 0;
            return;
        }

        if (frozen)
            return;

        if (ReplicaSelfGlobalCooldown > 0)
            ReplicaSelfGlobalCooldown--;
        if (ReplicaAlliedGlobalCooldown > 0)
            ReplicaAlliedGlobalCooldown--;
        if (ReplicaMirageWeftCooldown > 0)
            ReplicaMirageWeftCooldown--;
    }

    internal void RecordDebuffApplication(bool isSelf, int debuffType, ulong applicationTick)
    {
        Dictionary<int, ulong> pool = isSelf ? selfCooldowns : alliedCooldowns;
        bool ready =
            ChrysosDebug.NoPassiveCooldowns
            || !pool.TryGetValue(debuffType, out ulong readyAt)
            || applicationTick >= readyAt;

        if (!hasLastHitTick || applicationTick != lastHitTick)
        {
            hasLastHitTick = true;
            lastHitTick = applicationTick;
            lastHitReadyDebuffs.Clear();
            if (ready)
                lastHitReadyDebuffs.Add(debuffType);
            LastHitReadyDebuffCount = lastHitReadyDebuffs.Count;
            LastHitUpdateSequence++;
            return;
        }

        if (ready && lastHitReadyDebuffs.Add(debuffType))
        {
            LastHitReadyDebuffCount = lastHitReadyDebuffs.Count;
            LastHitUpdateSequence++;
        }
    }

    private static int GetRemainingTicks(ulong readyAt, ulong now)
    {
        if (ChrysosDebug.NoPassiveCooldowns || readyAt <= now)
            return 0;
        ulong delta = readyAt - now;
        return delta > ushort.MaxValue ? ushort.MaxValue : (int)delta;
    }

    internal bool CanAwardDream(bool isSelf, int debuffType, ulong applicationTick)
    {
        if (ChrysosDebug.NoPassiveCooldowns)
            return true;

        ulong globalReadyAt = isSelf ? selfGlobalReadyAt : alliedGlobalReadyAt;
        Dictionary<int, ulong> pool = isSelf ? selfCooldowns : alliedCooldowns;
        return applicationTick >= globalReadyAt
            && (!pool.TryGetValue(debuffType, out ulong readyAt) || applicationTick >= readyAt);
    }

    internal bool TryConsumeDreamCooldown(
        bool isSelf,
        int debuffType,
        bool isSharedDebuff,
        ulong applicationTick
    )
    {
        if (!CanAwardDream(isSelf, debuffType, applicationTick))
            return false;

        NaughtBalanceProfile profile = WeepBalance.Active;
        int globalCooldown = isSelf
            ? profile.SelfDebuffGlobalCooldownTicks
            : profile.AlliedDebuffGlobalCooldownTicks;
        ref ulong globalReadyAt = ref isSelf ? ref selfGlobalReadyAt : ref alliedGlobalReadyAt;

        int defaultCooldown = isSelf
            ? profile.SelfDebuffCooldownTicks
            : profile.AlliedDebuffCooldownTicks;
        int cooldown = isSharedDebuff ? WeepBalance.BalefireBindCooldownTicks : defaultCooldown;
        Dictionary<int, ulong> pool = isSelf ? selfCooldowns : alliedCooldowns;

        int effectiveGlobalCooldown = ChrysosDebug.PassiveCooldown(globalCooldown);
        globalReadyAt =
            effectiveGlobalCooldown > 0 ? applicationTick + (uint)effectiveGlobalCooldown : 0;

        int effectiveCooldown = ChrysosDebug.PassiveCooldown(cooldown);
        if (effectiveCooldown > 0)
            pool[debuffType] = applicationTick + (uint)effectiveCooldown;
        else
            pool.Remove(debuffType);

        return true;
    }
}
