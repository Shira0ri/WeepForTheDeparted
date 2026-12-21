using System;
using System.Collections.Generic;

namespace WeepForTheDeparted.Common.Systems;

internal static class DebuffRewardPolicy
{
    internal static DebuffRewardDecision Decide(
        DebuffApplicationFact fact,
        ReadOnlySpan<DebuffRecipientFact> candidates
    )
    {
        int owner = fact.PreviousOwner;
        if (!fact.Authoritative || fact.Before < 0 || fact.After <= fact.Before)
            return Reject(fact, owner);
        if (fact.Before == 0)
            owner = fact.Inflictor;
        bool competing = owner >= 0 && owner != fact.Inflictor && fact.After - fact.Before <= 60;
        if (
            (fact.Source == DebuffRewardSource.MirageWeft && fact.Tick < fact.MirageReadyAt)
            || (
                fact.Source == DebuffRewardSource.ThunderCore
                && fact.BarrageId <= fact.LastThunderBarrage
            )
        )
            return Reject(fact, owner);

        var selected = SelectRecipients(fact, candidates, competing);
        if (selected.Length == 0)
            return Reject(fact, owner);
        return new DebuffRewardDecision(
            true,
            competing ? owner : fact.Inflictor,
            selected,
            fact.Source == DebuffRewardSource.MirageWeft
                ? fact.Tick + (uint)fact.MirageCooldown
                : fact.MirageReadyAt,
            fact.Source == DebuffRewardSource.ThunderCore
                ? fact.BarrageId
                : fact.LastThunderBarrage,
            1,
            fact.Sync
        );
    }

    private static DebuffRewardDecision Reject(DebuffApplicationFact fact, int owner) =>
        new(
            false,
            owner,
            Array.Empty<int>(),
            fact.MirageReadyAt,
            fact.LastThunderBarrage,
            0,
            false
        );

    private static int[] SelectRecipients(
        DebuffApplicationFact fact,
        ReadOnlySpan<DebuffRecipientFact> candidates,
        bool competing
    )
    {
        var result = new List<int>();
        DebuffRecipientFact inflictor = default;
        foreach (var candidate in candidates)
            if (candidate.Player == fact.Inflictor)
                inflictor = candidate;
        if (fact.Source != DebuffRewardSource.Normal && IsEligible(inflictor, inflictor, competing))
            return new[] { inflictor.Player };
        foreach (var candidate in candidates)
        {
            if (fact.Source != DebuffRewardSource.Normal && candidate.Player == fact.Inflictor)
                continue;
            if (!IsEligible(candidate, inflictor, competing))
                continue;
            result.Add(candidate.Player);
            if (fact.Source != DebuffRewardSource.Normal)
                break;
        }
        return result.ToArray();
    }

    private static bool IsEligible(
        DebuffRecipientFact receiver,
        DebuffRecipientFact source,
        bool competing
    ) =>
        receiver.Eligible
        && receiver.InRange
        && (!competing || receiver.Player == source.Player)
        && (
            receiver.Player == source.Player
            || !receiver.Hostile
            || !source.Hostile
            || (receiver.Team != 0 && receiver.Team == source.Team)
        );
}
