using System;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Tests;

internal static class DebuffRewardPolicyTests
{
    internal static void Run()
    {
        var self = new DebuffRecipientFact(1, true, true, 1, true);
        var ally = new DebuffRecipientFact(2, true, true, 1, true);
        var enemy = new DebuffRecipientFact(3, true, true, 2, true);
        var far = new DebuffRecipientFact(4, true, false, 0, false);
        DebuffRecipientFact[] players = { self, ally, enemy, far };
        var fact = new DebuffApplicationFact(
            true,
            1,
            0,
            100,
            -1,
            DebuffRewardSource.Normal,
            4,
            100,
            0,
            0,
            50,
            true
        );
        var decision = DebuffRewardPolicy.Decide(fact, players);
        Check(
            decision.Accepted && decision.NewOwner == 1 && decision.KnotDelta == 1 && decision.Sync,
            "first owner"
        );
        Check(
            decision.Receivers.Length == 2
                && decision.Receivers[0] == 1
                && decision.Receivers[1] == 2,
            "team and range"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Before = 100,
                After = 160,
                PreviousOwner = 2,
            },
            players
        );
        Check(
            decision.Accepted && decision.NewOwner == 2 && decision.Receivers.Length == 1,
            "short competing refresh"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Before = 100,
                After = 161,
                PreviousOwner = 2,
            },
            players
        );
        Check(decision.NewOwner == 1 && decision.Receivers.Length == 2, "long competing refresh");
        VerifyCaps(fact, players);
        VerifySpanOverload(fact, players);
    }

    private static void VerifySpanOverload(
        DebuffApplicationFact fact,
        DebuffRecipientFact[] players
    )
    {
        Span<int> receiverBuffer = stackalloc int[players.Length];
        var decision = DebuffRewardPolicy.Decide(fact, players, receiverBuffer, out int count);
        Check(
            decision.Accepted
                && decision.Receivers.Length == 0
                && count == 2
                && receiverBuffer[0] == 1
                && receiverBuffer[1] == 2,
            "span overload matches array overload"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Authoritative = false,
            },
            players,
            receiverBuffer,
            out count
        );
        Check(!decision.Accepted && count == 0, "span overload rejects non-authoritative");
    }

    private static void VerifyCaps(DebuffApplicationFact fact, DebuffRecipientFact[] players)
    {
        var decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Source = DebuffRewardSource.MirageWeft,
            },
            players
        );
        Check(
            decision.Accepted && decision.Receivers.Length == 1 && decision.MirageReadyAt == 150,
            "mirage update"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Source = DebuffRewardSource.MirageWeft,
                MirageReadyAt = 101,
            },
            players
        );
        Check(
            !decision.Accepted && decision.NewOwner == 1 && decision.KnotDelta == 0,
            "mirage cap retains first owner"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Source = DebuffRewardSource.ThunderCore,
            },
            players
        );
        Check(
            decision.Accepted && decision.LastThunderBarrage == 4 && decision.Receivers.Length == 1,
            "thunder update"
        );
        decision = DebuffRewardPolicy.Decide(
            fact with
            {
                Source = DebuffRewardSource.ThunderCore,
                LastThunderBarrage = 4,
            },
            players
        );
        Check(!decision.Accepted && decision.KnotDelta == 0, "thunder cap");
        decision = DebuffRewardPolicy.Decide(fact with { Authoritative = false }, players);
        Check(
            !decision.Accepted
                && decision.NewOwner == -1
                && decision.Receivers.Length == 0
                && !decision.Sync,
            "client rejection"
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
