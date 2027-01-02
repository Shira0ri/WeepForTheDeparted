using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunDomainEligibilityTests()
    {
        if (
            !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.Partial, false)
            || !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.Full, false)
            || NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.None, false)
            || !NaughtCombatMath.AllowsDomainE4(DomainEligibilityParams.None, true)
        )
            throw new InvalidOperationException("Any-domain eligibility mismatch.");

        VerifyRailOnlyFullDomainCrimsonNihilityGating();

        var player = new NaughtPlayer();
        var source = new Projectile();
        player.strikeState.IsInsideStrikeNPC = true;
        player.strikeState.StrikeDomainSource = source;
        player.strikeState.StrikeDomainEligibility = DomainEligibilityParams.Full;
        if (
            player.GetAttackDomainEligibility(source) != DomainEligibilityParams.Full
            || player.GetAttackDomainEligibility(new Projectile()) != DomainEligibilityParams.None
        )
            throw new InvalidOperationException("Strike eligibility escaped its source.");
        player.strikeState.StrikeDomainSource = null;
        if (player.GetAttackDomainEligibility(null) != DomainEligibilityParams.Full)
            throw new InvalidOperationException("Null-source strike lost scoped eligibility.");
        player.strikeState.IsInsideStrikeNPC = false;
        if (player.GetAttackDomainEligibility(null) != DomainEligibilityParams.None)
            throw new InvalidOperationException("Eligibility escaped its strike context.");
        VerifyDescendantPayload();
        player.QueueThunderCoreBarrage(
            -1,
            thunderCoreStacks: 2,
            eligibility: DomainEligibilityParams.Partial
        );
        if (
            player.ThunderBarrage.DomainEligibility != DomainEligibilityParams.Partial
            || player.ThunderBarrage.ThunderCoreStacks != 2
        )
            throw new InvalidOperationException("Barrage did not retain eligibility or stacks.");
        player.ClearPendingThunderBarrage();
        if (
            player.ThunderBarrage.DomainEligibility != DomainEligibilityParams.None
            || player.ThunderBarrage.PendingPulses != 0
            || player.ThunderBarrage.ThunderCoreStacks != 0
        )
            throw new InvalidOperationException("Canceled barrage retained eligibility.");
    }

    private static void VerifyDescendantPayload()
    {
        var bolt = new ThunderCoreBolt();
        var fissure = new VoidFissure();
        var wave = new NaughtExWave();
        if (
            NaughtCombatMath.GetModProjectileDomainEligibility(new NaughtClone())
            != DomainEligibilityParams.None
        )
            throw new InvalidOperationException("Unrelated clone inherited closure eligibility.");
        foreach (
            DomainEligibilityParams eligibility in new[]
            {
                DomainEligibilityParams.Partial,
                DomainEligibilityParams.Full,
            }
        )
        {
            bolt.DomainEligibilityParams = eligibility;
            fissure.DomainEligibilityParams = eligibility;
            wave.DomainEligibilityParams = eligibility;
            if (
                NaughtCombatMath.GetModProjectileDomainEligibility(bolt) != eligibility
                || NaughtCombatMath.GetModProjectileDomainEligibility(fissure) != eligibility
                || NaughtCombatMath.GetModProjectileDomainEligibility(wave) != eligibility
            )
                throw new InvalidOperationException("Attack-owned eligibility was lost.");
            if (
                NaughtCombatMath.GetModProjectileDomainEligibility(new VoidFissure())
                != DomainEligibilityParams.None
            )
                throw new InvalidOperationException("Fresh projectile retained eligibility.");
        }
    }

    private static void VerifyRailOnlyFullDomainCrimsonNihilityGating()
    {
        NPC?[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            var owner = new Player { whoAmI = 0, active = true };
            var head = new NPC
            {
                whoAmI = 4,
                active = true,
                life = 500,
                lifeMax = 500,
                realLife = 4,
            };
            var body = new NPC
            {
                whoAmI = 6,
                active = true,
                life = 500,
                lifeMax = 500,
                realLife = 4,
            };
            Main.npc[4] = head;
            Main.npc[6] = body;

            int appliedCount = 0;
            NPC? appliedAnchor = null;
            int appliedDuration = 0;
            int Capture(Player _, NPC anchor, int buffType, int duration)
            {
                appliedCount++;
                appliedAnchor = anchor;
                appliedDuration = duration;
                return duration;
            }

            var fullReq = new NaughtDebuffApplier.RailCrimsonNihilityRequest(
                owner,
                body,
                DamageDone: 120,
                HasAuthority: true,
                IsFullDomainActive: true,
                IsTargetInFullDomain: true,
                HasEidolon4: false
            );
            NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in fullReq, Capture);
            if (
                appliedCount != 1
                || !ReferenceEquals(appliedAnchor, head)
                || appliedDuration != WeepBalance.ActiveDomainShredDurationTicks(false)
            )
                throw new InvalidOperationException(
                    "Full-domain rail hit did not apply Crimson Nihility to worm anchor."
                );

            var e4Req = fullReq with { HasEidolon4 = true };
            NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in e4Req, Capture);
            if (
                appliedCount != 2
                || appliedDuration != WeepBalance.ActiveDomainShredDurationTicks(true)
            )
                throw new InvalidOperationException("E4 Crimson Nihility duration mismatch.");

            VerifyRailCrimsonNihilityRejections(in fullReq, Capture, expectedCount: 2, () =>
                appliedCount
            );
        }
        finally
        {
            for (int i = 0; i < Main.maxNPCs; i++)
                Main.npc[i] = savedNpcs[i];
        }
    }

    private static void VerifyRailCrimsonNihilityRejections(
        in NaughtDebuffApplier.RailCrimsonNihilityRequest fullReq,
        Func<Player, NPC, int, int, int> capture,
        int expectedCount,
        Func<int> readCount
    )
    {
        var rejected = new[]
        {
            fullReq with
            {
                IsFullDomainActive = false,
            },
            fullReq with
            {
                IsTargetInFullDomain = false,
            },
            fullReq with
            {
                DamageDone = 0,
            },
            fullReq with
            {
                HasAuthority = false,
            },
        };
        foreach (var req in rejected)
            NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in req, capture);
        if (readCount() != expectedCount)
            throw new InvalidOperationException(
                "Crimson Nihility applied despite failing Full-Domain / authority / damage gate."
            );
    }

    private static NPC?[] SnapshotAndClearNpcs()
    {
        var saved = new NPC?[Main.maxNPCs];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            saved[i] = Main.npc[i];
            Main.npc[i] = new NPC { whoAmI = i };
        }
        return saved;
    }
}
