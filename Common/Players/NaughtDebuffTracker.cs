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
    private ulong selfGlobalReadyAt;
    private ulong alliedGlobalReadyAt;

    internal uint Session { get; private set; }
    internal ulong MirageWeftDebuffReadyAt { get; set; }

    internal void AdvanceSession() => Session++;

    internal void ResetTimers()
    {
        selfCooldowns.Clear();
        alliedCooldowns.Clear();
        selfGlobalReadyAt = 0;
        alliedGlobalReadyAt = 0;
        MirageWeftDebuffReadyAt = 0;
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
