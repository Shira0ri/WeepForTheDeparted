using System;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunDomainRewardCooldownTests()
    {
        var receiver = new NaughtPlayer();
        var ally = new NaughtPlayer();
        var anotherAlly = new NaughtPlayer();
        const ulong start = 100;
        ulong selfCd = (ulong)SelfDebuffCooldownTicks;
        ulong alliedCd = (ulong)AlliedDebuffCooldownTicks;
        CheckDomainReward(receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start), true);
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start + selfCd - 1),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start + selfCd),
            true
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.ShadowFlame, start + selfCd),
            true
        );
        CheckDomainReward(receiver.TryAwardDebuffDream(ally, BuffID.OnFire, start), true);
        CheckDomainReward(
            receiver.TryAwardDebuffDream(anotherAlly, BuffID.OnFire, start + alliedCd - 1),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(ally, BuffID.OnFire, start + alliedCd),
            true
        );
        if (receiver.SlashedDream != 5)
            throw new InvalidOperationException(
                "Debuff refresh rewards did not use the existing cooldown pools."
            );
    }

    private static void CheckDomainReward(bool actual, bool expected)
    {
        if (actual != expected)
            throw new InvalidOperationException("Debuff reward cooldown admission failed.");
    }
}
