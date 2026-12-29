using System;

namespace WeepForTheDeparted.Common.Systems;

internal static class DebuffRewardPolicy
{
    private const int StackAllocReceiverThreshold = 256;

    internal static DebuffRewardDecision Decide(
        DebuffApplicationFact fact,
        ReadOnlySpan<DebuffRecipientFact> candidates
    )
    {
        Span<int> receiverBuffer =
            candidates.Length <= StackAllocReceiverThreshold
                ? stackalloc int[candidates.Length]
                : new int[candidates.Length];
        DebuffRewardDecision decision = Decide(
            fact,
            candidates,
            receiverBuffer,
            out int receiverCount
        );
        return receiverCount == 0
            ? decision
            : decision with
            {
                Receivers = receiverBuffer[..receiverCount].ToArray(),
            };
    }

    internal static DebuffRewardDecision Decide(
        DebuffApplicationFact fact,
        ReadOnlySpan<DebuffRecipientFact> candidates,
        Span<int> receiverBuffer,
        out int receiverCount
    )
    {
        receiverCount = 0;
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

        receiverCount = SelectRecipients(fact, candidates, competing, receiverBuffer);
        if (receiverCount == 0)
            return Reject(fact, owner);
        return new DebuffRewardDecision(
            true,
            competing ? owner : fact.Inflictor,
            Array.Empty<int>(),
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

    private static int SelectRecipients(
        DebuffApplicationFact fact,
        ReadOnlySpan<DebuffRecipientFact> candidates,
        bool competing,
        Span<int> destination
    )
    {
        if (destination.IsEmpty)
            return 0;

        DebuffRecipientFact inflictor = default;
        foreach (var candidate in candidates)
            if (candidate.Player == fact.Inflictor)
                inflictor = candidate;
        if (fact.Source != DebuffRewardSource.Normal && IsEligible(inflictor, inflictor, competing))
        {
            destination[0] = inflictor.Player;
            return 1;
        }

        int count = 0;
        foreach (var candidate in candidates)
        {
            if (fact.Source != DebuffRewardSource.Normal && candidate.Player == fact.Inflictor)
                continue;
            if (!IsEligible(candidate, inflictor, competing))
                continue;
            if (count >= destination.Length)
                break;
            destination[count++] = candidate.Player;
            if (fact.Source != DebuffRewardSource.Normal)
                break;
        }
        return count;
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
