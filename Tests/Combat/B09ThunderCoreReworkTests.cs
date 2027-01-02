using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using static WeepForTheDeparted.Content.Projectiles.Charms.ThunderCoreChainPlanner;

namespace WeepForTheDeparted.Tests;

internal static class B09ThunderCoreReworkTests
{
    internal static void Run()
    {
        TestEmptyAirHoldExpiration();
        TestResumeFromInvulnerabilityAndFallbackRanking();
        TestBattleStartAndDeathClearPendingPulses();
        TestBfsWavePropagationAndNoDoubleHitLoops();
        TestSafetyCapAt128Targets();
        TestNormalAndIndependentEoWBudgets();
        TestSharedWormBossDamageBudgets();
        TestRainbladeStackCountingAndMultiplierRamp();
        TestCombatFlagsNormalCritZeroRefundAndRetiredBuff();
        TestMultiplayerArcSyncRoundtripAndValidation();
        TestReducedVfxQualityScaling();
    }

    private static void TestEmptyAirHoldExpiration()
    {
        NPC[] savedNpcs = Main.npc;
        try
        {
            Main.npc = CreateEmptyNpcArray();
            var controller = new ThunderCoreBarrageController();
            Vector2 playerCenter = new(2000f, 2000f);

            controller.Queue(primaryTargetWhoAmI: 1, stacks: 2, DomainEligibilityParams.Full);
            Check(
                controller.PendingPulses == 6 && controller.ThunderCoreStacks == 2,
                "Queue must initialize 6 pulses and retain clamped stacks."
            );

            for (int tick = 0; tick < WeepBalance.ThunderCoreHoldTimeoutTicks - 1; tick++)
            {
                bool fired = controller.TryTickAndPreparePulse(
                    playerCenter,
                    frozen: false,
                    out NPC? target,
                    out _,
                    out _
                );
                Check(!fired && target == null, "Must never fire on empty air.");
            }
            Check(
                controller.PendingPulses == 6
                    && controller.HoldTicks == WeepBalance.ThunderCoreHoldTimeoutTicks - 1,
                "Hold ticks must accumulate to 179 without consuming pulses."
            );

            Main.npc[2] = MakeEnemyNpc(
                2,
                playerCenter + new Vector2(120f, 0f),
                500,
                dontTakeDamage: true
            );
            Main.npc[3] = MakeEnemyNpc(
                3,
                playerCenter + new Vector2(ChrysosLibTuning.AoeScreenHalfWidthPx + 400f, 0f),
                500
            );
            bool expiredFired = controller.TryTickAndPreparePulse(
                playerCenter,
                frozen: false,
                out _,
                out _,
                out _
            );
            Check(
                !expiredFired && controller.PendingPulses == 0 && controller.HoldTicks == 0,
                "Pending pulses must expire cleanly after 180-tick (3s) hold timeout."
            );
        }
        finally
        {
            Main.npc = savedNpcs;
        }
    }

    private static void TestResumeFromInvulnerabilityAndFallbackRanking()
    {
        NPC[] savedNpcs = Main.npc;
        try
        {
            var controller = new ThunderCoreBarrageController();
            Vector2 playerCenter = new(2000f, 2000f);
            Main.npc = CreateEmptyNpcArray();
            Main.npc[4] = MakeEnemyNpc(
                4,
                playerCenter + new Vector2(200f, 0f),
                1000,
                dontTakeDamage: true
            );
            controller.Queue(primaryTargetWhoAmI: 4, stacks: 3, DomainEligibilityParams.Partial);
            for (int tick = 0; tick < 60; tick++)
            {
                Check(
                    !controller.TryTickAndPreparePulse(playerCenter, false, out _, out _, out _),
                    "Must hold while primary target is invulnerable."
                );
            }
            Check(
                controller.HoldTicks == 60 && controller.PendingPulses == 6,
                "Expected 60 hold ticks."
            );

            Main.npc[4].dontTakeDamage = false;
            bool resumed = controller.TryTickAndPreparePulse(
                playerCenter,
                frozen: false,
                out NPC? hitTarget,
                out int hitStacks,
                out DomainEligibilityParams elig
            );
            Check(
                resumed
                    && hitTarget?.whoAmI == 4
                    && hitStacks == 3
                    && elig == DomainEligibilityParams.Partial
                    && controller.PendingPulses == 5
                    && controller.HoldTicks == 0,
                "Must resume immediately, reset hold timer, and prefer Primary Target when damageable."
            );

            Main.npc[4].active = false;
            Main.npc[5] = MakeEnemyNpc(
                5,
                playerCenter + new Vector2(80f, 0f),
                99999,
                type: NPCID.TargetDummy
            );
            Main.npc[6] = MakeEnemyNpc(6, playerCenter + new Vector2(180f, 0f), 200);
            Main.npc[7] = MakeEnemyNpc(7, playerCenter + new Vector2(360f, 0f), 4000, boss: true);

            for (int tick = 0; tick < WeepBalance.ThunderCorePulseIntervalTicks - 1; tick++)
            {
                Check(
                    !controller.TryTickAndPreparePulse(playerCenter, false, out _, out _, out _),
                    "Must respect 18-tick interval cooldown between pulses."
                );
            }

            bool fallbackFired = controller.TryTickAndPreparePulse(
                playerCenter,
                frozen: false,
                out NPC? fallbackTarget,
                out _,
                out _
            );
            Check(
                fallbackFired && fallbackTarget?.whoAmI == 7 && controller.PendingPulses == 4,
                "Fallback selection must follow B01 Primary Target ranking (Boss > Normal > TargetDummy)."
            );
        }
        finally
        {
            Main.npc = savedNpcs;
        }
    }

    private static void TestBattleStartAndDeathClearPendingPulses()
    {
        var owner = new Player { whoAmI = 0, active = true };
        var np = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);

        np.QueueThunderCoreBarrage(primaryTargetWhoAmI: 1, thunderCoreStacks: 2);
        Check(np.ThunderBarrage.PendingPulses == 6, "Expected 6 queued pulses before boss start.");
        np.ClearKitTimersForBossStart();
        Check(
            np.ThunderBarrage.PendingPulses == 0
                && np.ThunderBarrage.HoldTicks == 0
                && np.ThunderBarrage.ThunderCoreStacks == 0,
            "Battle Start clean-slate reset must clear pending Thunder Core pulses immediately."
        );

        np.QueueThunderCoreBarrage(primaryTargetWhoAmI: 1, thunderCoreStacks: 3);
        np.UpdateDead();
        Check(
            np.ThunderBarrage.PendingPulses == 0 && np.ThunderBarrage.ThunderCoreStacks == 0,
            "Player death must clear pending Thunder Core pulses immediately."
        );
    }

    private static void TestBfsWavePropagationAndNoDoubleHitLoops()
    {
        // Primary (0) at x=0
        // Blast target (1) at x=100 (within 128px blast)
        // Wave 1 targets: (2) at x=180 (11.25 tiles from 0, outside blast 128px, inside 240px hop from 0 & 1),
        //                 (3) at x=310 (210px from 1, inside 240px hop)
        // Wave 2 target:  (4) at x=520 (210px from 3, outside 240px from 0,1,2)
        // Unreachable:    (5) at x=900 (380px from 4, outside 240px)
        var candidates = new ChainCandidate[]
        {
            MakeCandidate(0, 0, new Vector2(0f, 0f)),
            MakeCandidate(1, 1, new Vector2(100f, 0f)),
            MakeCandidate(2, 2, new Vector2(180f, 0f)),
            MakeCandidate(3, 3, new Vector2(310f, 0f)),
            MakeCandidate(4, 4, new Vector2(520f, 0f)),
            MakeCandidate(5, 5, new Vector2(900f, 0f)),
        };

        var visited = new HashSet<int>();
        var wave = new List<ChainHitStep>();
        var frontier = new List<FrontierNode>();

        ThunderCoreChainPlanner.PlanWave0(
            primaryWhoAmI: 0,
            candidates,
            WeepBalance.ThunderCoreBlastRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            visited,
            wave
        );
        Check(
            wave.Count == 2
                && wave[0].TargetWhoAmI == 0
                && wave[0].IsPrimary
                && wave[1].TargetWhoAmI == 1
                && wave[1].SourceWhoAmI == 0,
            "Wave 0 must strike Primary (0) and Blast enemy within 8 tiles (1) only."
        );

        frontier.Add(new FrontierNode(0, candidates[0].Center));
        frontier.Add(new FrontierNode(1, candidates[1].Center));
        ThunderCoreChainPlanner.PlanNextWave(
            CollectionsMarshal.AsSpan(frontier),
            candidates,
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            waveIndex: 1,
            visited,
            wave
        );
        Check(
            wave.Count == 2
                && wave[0].TargetWhoAmI == 2
                && wave[0].SourceWhoAmI == 1
                && wave[1].TargetWhoAmI == 3
                && wave[1].SourceWhoAmI == 1,
            "Wave 1 must link each newly hit target to its closest source in previous wave."
        );

        frontier.Clear();
        foreach (ChainHitStep step in wave)
            frontier.Add(new FrontierNode(step.TargetWhoAmI, step.TargetPos));
        ThunderCoreChainPlanner.PlanNextWave(
            CollectionsMarshal.AsSpan(frontier),
            candidates,
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            waveIndex: 2,
            visited,
            wave
        );
        Check(
            wave.Count == 1 && wave[0].TargetWhoAmI == 4 && wave[0].SourceWhoAmI == 3,
            "Wave 2 must ripple to target (4) from closest Wave 1 source (3) without revisiting 0/1/2."
        );

        frontier.Clear();
        frontier.Add(new FrontierNode(4, candidates[4].Center));
        ThunderCoreChainPlanner.PlanNextWave(
            CollectionsMarshal.AsSpan(frontier),
            candidates,
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            waveIndex: 3,
            visited,
            wave
        );
        Check(
            wave.Count == 0 && !visited.Contains(5),
            "Wave 3 must terminate when no unhit target is within 15 tiles."
        );
    }

    private static void TestSafetyCapAt128Targets()
    {
        var candidates = new ChainCandidate[160];
        for (int i = 0; i < candidates.Length; i++)
            candidates[i] = MakeCandidate(i, i, new Vector2(i * 12f, 0f));

        var visited = new HashSet<int>();
        var wave = new List<ChainHitStep>();
        var frontier = new List<FrontierNode>();

        ThunderCoreChainPlanner.PlanWave0(
            0,
            candidates,
            WeepBalance.ThunderCoreBlastRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            visited,
            wave
        );
        int waveIdx = 0;
        while (wave.Count > 0)
        {
            frontier.Clear();
            foreach (ChainHitStep step in wave)
                frontier.Add(new FrontierNode(step.TargetWhoAmI, step.TargetPos));
            waveIdx++;
            ThunderCoreChainPlanner.PlanNextWave(
                CollectionsMarshal.AsSpan(frontier),
                candidates,
                WeepBalance.ThunderCoreChainHopRadius,
                WeepBalance.ThunderCoreMaxTargetsPerPulse,
                waveIdx,
                visited,
                wave
            );
        }

        Check(
            visited.Count == 128,
            $"Chain must hard-cap total zapped targets per pulse at 128 (got {visited.Count})."
        );
    }

    private static void TestNormalAndIndependentEoWBudgets()
    {
        NaughtBalanceProfile prof = WeepBalance.Vanilla;
        const int PrimaryDamage = 100;

        var normalBudget = new DamageBudget();
        normalBudget.Reset(
            PrimaryDamage,
            prof.ThunderCoreNonPrimaryRatio,
            prof.ThunderCoreWormBonusPoolRatio
        );
        Check(normalBudget.AllocateDamage(10, isPrimary: true) == 100, "Primary must take 100%.");
        Check(
            normalBudget.AllocateDamage(11, isPrimary: false) == 50,
            "Normal non-primary must take 50%."
        );
        Check(
            normalBudget.AllocateDamage(12, isPrimary: false) == 50,
            "Second normal non-primary must take 50%."
        );

        var eowCandidates = new ChainCandidate[50];
        for (int i = 0; i < 50; i++)
            eowCandidates[i] = MakeCandidate(i, anchorWhoAmI: i, new Vector2(i * 28f, 0f));
        var eowExtra = new Dictionary<int, int>();
        ThunderCoreChainPlanner.CountReachableExtraSegmentsPerAnchor(
            0,
            eowCandidates,
            WeepBalance.ThunderCoreBlastRadius,
            WeepBalance.ThunderCoreChainHopRadius,
            WeepBalance.ThunderCoreMaxTargetsPerPulse,
            eowExtra
        );
        Check(
            eowExtra.Count == 0,
            "Independent-HP EoW segments must not be grouped under a shared worm anchor."
        );
        var eowBudget = new DamageBudget();
        eowBudget.Reset(
            PrimaryDamage,
            prof.ThunderCoreNonPrimaryRatio,
            prof.ThunderCoreWormBonusPoolRatio,
            eowExtra
        );
        int eowTotal = eowBudget.AllocateDamage(0, isPrimary: true);
        for (int i = 1; i < 50; i++)
            eowTotal += eowBudget.AllocateDamage(i, isPrimary: false);
        Check(
            eowTotal == 100 + 49 * 50,
            $"EoW segments must each take standard non-primary 50% (got {eowTotal})."
        );
    }

    private static void TestSharedWormBossDamageBudgets()
    {
        NaughtBalanceProfile prof = WeepBalance.Vanilla;
        const int PrimaryDamage = 100;

        foreach (int segmentCount in new[] { 50, 80 })
        {
            var wormCandidates = new ChainCandidate[segmentCount];
            for (int i = 0; i < segmentCount; i++)
                wormCandidates[i] = MakeCandidate(
                    10 + i,
                    anchorWhoAmI: 10,
                    new Vector2(i * 28f, 0f)
                );

            var wormExtra = new Dictionary<int, int>();
            ThunderCoreChainPlanner.CountReachableExtraSegmentsPerAnchor(
                10,
                wormCandidates,
                WeepBalance.ThunderCoreBlastRadius,
                WeepBalance.ThunderCoreChainHopRadius,
                WeepBalance.ThunderCoreMaxTargetsPerPulse,
                wormExtra
            );
            Check(
                wormExtra.TryGetValue(10, out int extraCount) && extraCount == segmentCount - 1,
                $"Expected {segmentCount - 1} planned extra worm segments."
            );

            var wormBudget = new DamageBudget();
            wormBudget.Reset(
                PrimaryDamage,
                prof.ThunderCoreNonPrimaryRatio,
                prof.ThunderCoreWormBonusPoolRatio,
                wormExtra
            );
            int primaryHit = wormBudget.AllocateDamage(10, isPrimary: true);
            int bonusTotal = 0;
            for (int i = 1; i < segmentCount; i++)
                bonusTotal += wormBudget.AllocateDamage(10, isPrimary: false);
            Check(
                primaryHit == 100 && bonusTotal == 60,
                $"Shared-HP {segmentCount}-segment primary worm must take exactly 100 + 60 = 160 total (got {primaryHit} + {bonusTotal})."
            );

            var nonPrimaryWormBudget = new DamageBudget();
            nonPrimaryWormBudget.Reset(
                PrimaryDamage,
                prof.ThunderCoreNonPrimaryRatio,
                prof.ThunderCoreWormBonusPoolRatio,
                wormExtra
            );
            int firstNonPrimary = nonPrimaryWormBudget.AllocateDamage(10, isPrimary: false);
            int nonPrimaryBonus = 0;
            for (int i = 1; i < segmentCount; i++)
                nonPrimaryBonus += nonPrimaryWormBudget.AllocateDamage(10, isPrimary: false);
            Check(
                firstNonPrimary == 50 && nonPrimaryBonus == 30,
                $"Shared-HP {segmentCount}-segment non-primary worm must take 50 + 30 = 80 total (got {firstNonPrimary} + {nonPrimaryBonus})."
            );
        }
    }

    private static void TestRainbladeStackCountingAndMultiplierRamp()
    {
        var finale = new UltimateFinaleExecutor();
        Check(finale.KnottedRainbladeCount == 0, "Initial knotted Rainblade count must be 0.");

        // Resurge index 0 must not increment Rainblade stack count
        finale.RecordRainbladeKnotDetonation(0);
        Check(
            finale.KnottedRainbladeCount == 0,
            "Non-Rainblade index 0 must not grant a Thunder Core stack."
        );

        // Multiple enemies detonated by Rainblade 1 count as 1 stack only
        finale.RecordRainbladeKnotDetonation(1);
        finale.RecordRainbladeKnotDetonation(1);
        Check(
            finale.KnottedRainbladeCount == 1,
            "Rainblade 1 detonating multiple targets must count as 1 stack."
        );

        finale.RecordRainbladeKnotDetonation(2);
        Check(finale.KnottedRainbladeCount == 2, "Rainblades 1+2 must yield 2 stacks.");

        finale.RecordRainbladeKnotDetonation(3);
        Check(finale.KnottedRainbladeCount == 3, "Rainblades 1+2+3 must yield 3 stacks.");

        // Multiplier ramp: +0% / +15% / +30% / +45% (clamped 0..3)
        NaughtBalanceProfile prof = WeepBalance.Vanilla;
        float m0 = WeepBalance.ComputeThunderCorePulseMultiplier(prof, 0);
        float m1 = WeepBalance.ComputeThunderCorePulseMultiplier(prof, 1);
        float m2 = WeepBalance.ComputeThunderCorePulseMultiplier(prof, 2);
        float m3 = WeepBalance.ComputeThunderCorePulseMultiplier(prof, 3);
        float mClampedHigh = WeepBalance.ComputeThunderCorePulseMultiplier(prof, 9);
        float mClampedLow = WeepBalance.ComputeThunderCorePulseMultiplier(prof, -2);
        Check(
            MathF.Abs(m0 - prof.ThunderCorePulseMult) < 1e-5f
                && MathF.Abs(m1 - prof.ThunderCorePulseMult * 1.15f) < 1e-5f
                && MathF.Abs(m2 - prof.ThunderCorePulseMult * 1.30f) < 1e-5f
                && MathF.Abs(m3 - prof.ThunderCorePulseMult * 1.45f) < 1e-5f
                && MathF.Abs(mClampedHigh - m3) < 1e-5f
                && MathF.Abs(mClampedLow - m0) < 1e-5f,
            "Thunder Core stack ramp must scale +0%/+15%/+30%/+45% and clamp cleanly to 0..3."
        );
    }

    private static void TestCombatFlagsNormalCritZeroRefundAndRetiredBuff()
    {
        var bolt = new ThunderCoreBolt();
        Check(
            bolt.ProjectileKind
                == (
                    WeepBalance.ProjectileKind.ThunderCoreBolt
                    | WeepBalance.ProjectileKind.TrueUltimateStrike
                )
                && bolt.DebuffRewardSource == DebuffRewardSource.ThunderCore,
            "ThunderCoreBolt must preserve TrueUltimateStrike + ThunderCoreBolt kinds and ThunderCore debuff source."
        );

        // Electrified stays a normal non-Void-Affliction debuff
        Check(
            !WeepVoidAfflictions.IsVoidAffliction(BuffID.Electrified),
            "BuffID.Electrified must remain a normal non-Void-Affliction debuff."
        );

        // Zero Slashed Dream / Crimson Knot refund under DebuffRewardSource.ThunderCore
        var fact = new DebuffApplicationFact(
            Authoritative: true,
            Inflictor: 0,
            Before: 0,
            After: WeepBalance.ThunderCoreElectrifiedDurationTicks,
            PreviousOwner: -1,
            Source: DebuffRewardSource.ThunderCore,
            Tick: 500,
            MirageReadyAt: 0,
            MirageCooldown: 60,
            Sync: true
        );
        DebuffRecipientFact[] recipients = [new DebuffRecipientFact(0, true, false, 0, true)];
        DebuffRewardDecision decision = DebuffRewardPolicy.Decide(fact, recipients);
        Check(
            !decision.Accepted
                && decision.Receivers.Length == 0
                && decision.KnotDelta == 0
                && decision.NewOwner == 0,
            "ThunderCore Electrified must grant 0 Slashed Dream and 0 Crimson Knot while retaining owner attribution."
        );

        // Retired post-Ult flat DMG buff symbols must not exist on NaughtPlayer, NaughtBalanceProfile, or SyncTimer
        Check(
            typeof(NaughtPlayer).GetProperty("IsThunderCoreActive") == null
                && typeof(NaughtBalanceProfile).GetProperty("ThunderCoreBuffDamage") == null
                && typeof(NaughtBalanceProfile).GetProperty("ThunderCoreBuffTicks") == null
                && !Enum.IsDefined(typeof(NaughtNetSyncState.SyncTimer), "ThunderCoreBuff"),
            "Retired ThunderCoreBuff / IsThunderCoreActive / SyncTimer.ThunderCoreBuff must be completely removed."
        );
    }

    private static void TestMultiplayerArcSyncRoundtripAndValidation()
    {
        var writerProj = new Projectile();
        var writerBolt = (ThunderCoreBolt)new ThunderCoreBolt().NewInstance(writerProj);

        using var seedStream = new MemoryStream();
        using (var sw = new BinaryWriter(seedStream, Encoding.UTF8, leaveOpen: true))
            WriteSeededArcPayload(sw);
        seedStream.Position = 0;
        using (var sr = new BinaryReader(seedStream))
            writerBolt.ReadState(sr, accepted: true);

        using var roundtripStream = new MemoryStream();
        using (var w = new BinaryWriter(roundtripStream, Encoding.UTF8, leaveOpen: true))
            writerBolt.WriteState(w);

        var readerProj = new Projectile();
        var readerBolt = (ThunderCoreBolt)new ThunderCoreBolt().NewInstance(readerProj);
        roundtripStream.Position = 0;
        using (var r = new BinaryReader(roundtripStream, Encoding.UTF8, leaveOpen: true))
            readerBolt.ReadState(r, accepted: true);

        Check(
            readerBolt.PrimaryPos == new Vector2(640f, 360f)
                && readerBolt.PrimaryWhoAmI == 5
                && readerBolt.PrimaryHitboxSize == new Vector2(80f, 96f)
                && readerBolt.PulseAgeTicks == 4
                && readerBolt.Projectile.timeLeft == 18
                && readerBolt.ChainFinished
                && !readerBolt.SoloCoronaActive
                && readerBolt.ActiveArcs.Count == 2
                && readerBolt.ActiveArcs[0].SourceWhoAmI == 5
                && readerBolt.ActiveArcs[0].TargetWhoAmI == 8
                && readerBolt.ActiveArcs[1].WaveIndex == 1
                && readerBolt.ActiveArcs[1].TargetWhoAmI == 12,
            "ThunderCoreBolt WriteState/ReadState roundtrip lost chain arc payload."
        );

        roundtripStream.Position = 0;
        var rejectedProj = new Projectile { Center = new Vector2(12f, 34f), timeLeft = 11 };
        var rejectedBolt = (ThunderCoreBolt)new ThunderCoreBolt().NewInstance(rejectedProj);
        using (var r = new BinaryReader(roundtripStream))
            rejectedBolt.ReadState(r, accepted: false);
        Check(
            rejectedBolt.ActiveArcs.Count == 0 && rejectedProj.Center == new Vector2(12f, 34f),
            "Unaccepted ThunderCoreBolt state must be ignored."
        );
    }

    private static void WriteSeededArcPayload(BinaryWriter sw)
    {
        sw.Write(640f);
        sw.Write(360f);
        sw.Write((short)5);
        sw.Write(80f);
        sw.Write(96f);
        sw.Write(0.37f);
        sw.Write((ushort)4);
        sw.Write((ushort)18);
        sw.Write((byte)3);
        sw.Write((byte)2);
        sw.Write((short)5);
        sw.Write((short)8);
        sw.Write(640f);
        sw.Write(360f);
        sw.Write(720f);
        sw.Write(360f);
        sw.Write((ushort)0);
        sw.Write((byte)0);
        sw.Write((short)8);
        sw.Write((short)12);
        sw.Write(720f);
        sw.Write(360f);
        sw.Write(900f);
        sw.Write(390f);
        sw.Write((ushort)2);
        sw.Write((byte)1);
    }

    private static void TestReducedVfxQualityScaling()
    {
        Check(
            ThunderCoreChainPlanner.GetBranchIntensity(DomainVfxQuality.Reduced)
                < ThunderCoreChainPlanner.GetBranchIntensity(DomainVfxQuality.Full),
            "Reduced VFX quality must lower uBranch side-branch intensity."
        );
        Check(
            ThunderCoreChainPlanner.GetSparkCount(DomainVfxQuality.Reduced, 10) == 5
                && ThunderCoreChainPlanner.GetSparkCount(DomainVfxQuality.Full, 10) == 10,
            "Reduced VFX quality must halve VoidSparkPrt spawns."
        );
        Check(
            ThunderCoreChainPlanner.GetMaxVisualArcsPerWave(DomainVfxQuality.Reduced) == 16
                && ThunderCoreChainPlanner.GetMaxVisualArcsPerWave(DomainVfxQuality.Full)
                    == WeepBalance.ThunderCoreMaxTargetsPerPulse,
            "Reduced VFX quality must cap visual arcs per wave at 16 while Full allows up to 128."
        );
    }

    private static ChainCandidate MakeCandidate(int whoAmI, int anchorWhoAmI, Vector2 center) =>
        new(
            whoAmI,
            anchorWhoAmI,
            center,
            new Rectangle((int)(center.X - 16f), (int)(center.Y - 16f), 32, 32)
        );

    private static NPC[] CreateEmptyNpcArray()
    {
        var arr = new NPC[Main.maxNPCs];
        for (int i = 0; i < arr.Length; i++)
            arr[i] = new NPC { whoAmI = i };
        return arr;
    }

    private static NPC MakeEnemyNpc(
        int whoAmI,
        Vector2 center,
        int life,
        bool boss = false,
        bool dontTakeDamage = false,
        int type = NPCID.BlueSlime
    ) =>
        new()
        {
            whoAmI = whoAmI,
            active = true,
            type = type,
            life = life,
            lifeMax = life,
            boss = boss,
            dontTakeDamage = dontTakeDamage,
            realLife = -1,
            width = 32,
            height = 32,
            position = center - new Vector2(16f, 16f),
            friendly = false,
        };

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
