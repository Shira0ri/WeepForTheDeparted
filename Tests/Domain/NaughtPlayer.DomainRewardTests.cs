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
        ulong selfGlobalCd = (ulong)SelfDebuffGlobalCooldownTicks;
        ulong selfCd = (ulong)SelfDebuffCooldownTicks;
        ulong alliedGlobalCd = (ulong)AlliedDebuffGlobalCooldownTicks;
        ulong alliedCd = (ulong)AlliedDebuffCooldownTicks;

        CheckDomainReward(receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start), true);
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.ShadowFlame, start + selfGlobalCd - 1),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.ShadowFlame, start + selfGlobalCd),
            true
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start + selfCd - 1),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(receiver, BuffID.OnFire, start + selfCd),
            true
        );
        CheckDomainReward(receiver.TryAwardDebuffDream(ally, BuffID.OnFire, start), true);
        CheckDomainReward(
            receiver.TryAwardDebuffDream(
                anotherAlly,
                BuffID.ShadowFlame,
                start + alliedGlobalCd - 1
            ),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(anotherAlly, BuffID.ShadowFlame, start + alliedGlobalCd),
            true
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(anotherAlly, BuffID.OnFire, start + alliedCd - 1),
            false
        );
        CheckDomainReward(
            receiver.TryAwardDebuffDream(ally, BuffID.OnFire, start + alliedCd),
            true
        );
        if (receiver.SlashedDream != 6)
            throw new InvalidOperationException(
                "Debuff refresh rewards did not enforce global and per-debuff cooldown pools."
            );
    }

    private static void CheckDomainReward(bool actual, bool expected)
    {
        if (actual != expected)
            throw new InvalidOperationException("Debuff reward cooldown admission failed.");
    }
}
