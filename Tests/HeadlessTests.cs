using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Utilities;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Tests;

public static partial class HeadlessTests
{
    public static void RunAll() => RunAll(updateSnapshots: false);

    public static void RunAll(bool updateSnapshots)
    {
        SnapshotAssert.UpdateSnapshots = updateSnapshots;
        try
        {
            Terraria.Program.SavePath = AppContext.BaseDirectory;
            Run(nameof(VerifyPublicReferenceContracts), VerifyPublicReferenceContracts);
            Run(nameof(NaughtPlayer.RunModalInputTests), NaughtPlayer.RunModalInputTests);
            Run("Wave4RegressionTests.Run", Wave4RegressionTests.Run);
            Run("Wave5RegressionTests.Run", Wave5RegressionTests.Run);
            Run("Wave6RegressionTests.Run", Wave6RegressionTests.Run);
            Run("Wave7RegressionTests.Run", Wave7RegressionTests.Run);
            Run("VisualDagTests.Run", VisualDagTests.Run);
            Run(
                nameof(NaughtPlayer.RunRemoteInputTransitionTests),
                NaughtPlayer.RunRemoteInputTransitionTests
            );
            Run(
                nameof(VerifyExplicitSparkColorKeepsRandomSequence),
                VerifyExplicitSparkColorKeepsRandomSequence
            );
            Run(
                nameof(NihilityDismemberRender.RunCaptureAdmissionTests),
                NihilityDismemberRender.RunCaptureAdmissionTests
            );
            Run(nameof(DomainWater.RunWakeLifecycleTests), DomainWater.RunWakeLifecycleTests);
            Run(
                nameof(DomainStarSystem.RunAuthoredStarTests),
                DomainStarSystem.RunAuthoredStarTests
            );
            Run(nameof(DomainStarSystem.RunStarLensingTests), DomainStarSystem.RunStarLensingTests);
            Run("NaughtReflectionTests.Run", NaughtReflectionTests.Run);
            Run("NaughtDomainAttackVisualTests.Run", NaughtDomainAttackVisualTests.Run);
            Run(
                nameof(DomainNet.RunAttackVisualSnapshotTests),
                DomainNet.RunAttackVisualSnapshotTests
            );
            Run(nameof(DomainNet.RunBladeSpriteTests), DomainNet.RunBladeSpriteTests);
            Run(nameof(DomainNet.RunDomainWaveTimingTests), DomainNet.RunDomainWaveTimingTests);
            Run(
                nameof(SlashedDreamUltimate.RunWaveDurationTests),
                SlashedDreamUltimate.RunWaveDurationTests
            );
            Run(
                nameof(NaughtPlayer.RunDomainRewardCooldownTests),
                NaughtPlayer.RunDomainRewardCooldownTests
            );
            Run(
                nameof(NihilityDomainSystem.RunActiveDomainAdmissionTests),
                NihilityDomainSystem.RunActiveDomainAdmissionTests
            );
            Run(nameof(WeepCueRouter.RunAuthoredCueTests), WeepCueRouter.RunAuthoredCueTests);
            Run("RainbladeFlowerTests.Run", RainbladeFlowerTests.Run);
            Run(nameof(NihilityDismember.RunShardCapTests), NihilityDismember.RunShardCapTests);
            Run(nameof(DismemberNet.RunCutAgeTests), DismemberNet.RunCutAgeTests);
            RunReworkBatchSuites();
            RunCombatAndVisualSuites();
        }
        finally
        {
            SnapshotAssert.UpdateSnapshots = false;
        }
    }

    private static void RunReworkBatchSuites()
    {
        Run("B01TargetingAndBossResetTests.Run", B01TargetingAndBossResetTests.Run);
        Run("B03CalamityRipperLifecycleTests.Run", B03CalamityRipperLifecycleTests.Run);
        Run(
            "B05VoidAfflictionsAndWitheredRiverTests.Run",
            B05VoidAfflictionsAndWitheredRiverTests.Run
        );
        Run(
            "B06VoidRendingSlashAndCrimsonNihilityTests.Run",
            B06VoidRendingSlashAndCrimsonNihilityTests.Run
        );
        Run("B07RedOniReworkTests.Run", B07RedOniReworkTests.Run);
        Run("B08AbyssReworkTests.Run", B08AbyssReworkTests.Run);
        Run("B09ThunderCoreReworkTests.Run", B09ThunderCoreReworkTests.Run);
        Run("B10BalanceAndUltEconomyTests.Run", B10BalanceAndUltEconomyTests.Run);
        Run("PassingShoreAnomalyTests.Run", PassingShoreAnomalyTests.Run);
        Run("RedBladeLightningTuningTests.Run", RedBladeLightningTuningTests.Run);
    }

    private static void RunCombatAndVisualSuites()
    {
        Run("WeepProjectileBucketClassifierTests.Run", WeepProjectileBucketClassifierTests.Run);
        Run("ScreenBreakFinisherTests.Run", ScreenBreakFinisherTests.Run);
        Run("UltimateChoreographyTests.Run", UltimateChoreographyTests.Run);
        Run("NaughtPlayerStateTests.Run", NaughtPlayerStateTests.Run);
        Run("KnotVisualPolicyTests.Run", KnotVisualPolicyTests.Run);
        Run("DebuffRewardPolicyTests.Run", DebuffRewardPolicyTests.Run);
        Run(nameof(NihilityAfterimageRenderer.RunRimTests), NihilityAfterimageRenderer.RunRimTests);
        Run(nameof(CasterProjectile.RunPacketFramingTests), CasterProjectile.RunPacketFramingTests);
        Run(
            nameof(CasterProjectile.RunCasterContractTests),
            CasterProjectile.RunCasterContractTests
        );
        Run("DomainAttackPayloadTests.Run", DomainAttackPayloadTests.Run);
        Run(nameof(NaughtPlayer.RunDomainEligibilityTests), NaughtPlayer.RunDomainEligibilityTests);
        Run("AcheronLightConeTests.Run", AcheronLightConeTests.Run);
        Run("AcheronUiTests.Run", AcheronUiTests.Run);
        Run("WeepModPanelStyleTests.Run", WeepModPanelStyleTests.Run);
        Run("AcheronStatusRegistrationTests.Run", AcheronStatusRegistrationTests.Run);
        Run("NaughtAttackSpeedTests.Run", NaughtAttackSpeedTests.Run);
        Run(nameof(NaughtPlayer.RunWave2AuditTests), NaughtPlayer.RunWave2AuditTests);
        Run("Beat3HitGeometryTests.Run", Beat3HitGeometryTests.Run);
        Run("NaughtSureHitAndE4Tests.Run", NaughtSureHitAndE4Tests.Run);
        Run(nameof(NaughtExWave.RunScratchLifetimeTests), NaughtExWave.RunScratchLifetimeTests);
        Run(nameof(NaughtExWave.RunTargetGenerationTests), NaughtExWave.RunTargetGenerationTests);
        Run(
            nameof(SlashedDreamUltimate.RunCastIsolationTests),
            SlashedDreamUltimate.RunCastIsolationTests
        );
        Run(
            nameof(SlashedDreamUltimate.RunMissingOwnerRetirementTests),
            SlashedDreamUltimate.RunMissingOwnerRetirementTests
        );
        Run(
            nameof(NaughtPlayer.RunDashRollbackVelocityTests),
            NaughtPlayer.RunDashRollbackVelocityTests
        );
        Run(
            nameof(SlashedDreamUltimate.RunPhase2UltimateTests),
            SlashedDreamUltimate.RunPhase2UltimateTests
        );
        Run("Phase2AuditFixTests.Run", Phase2AuditFixTests.Run);
        Run("Stage5CandidateDTests.Run", Stage5CandidateDTests.Run);
        Run("Stage6CleanupTests.Run", Stage6CleanupTests.Run);
        var owner = new NihilityDismember();
        Run(nameof(owner.OnWorldLoad), () => VerifyReset(owner.OnWorldLoad));
        Run(nameof(owner.ClearWorld), () => VerifyReset(owner.ClearWorld));
        Run(nameof(owner.OnWorldUnload), () => VerifyReset(owner.OnWorldUnload));
        Run(nameof(owner.Unload), () => VerifyReset(owner.Unload));
    }

    private static void Run(string name, Action action)
    {
        action();
        Console.WriteLine($"PASS {name}");
    }

    private static void VerifyExplicitSparkColorKeepsRandomSequence()
    {
        UnifiedRandom saved = Main.rand;
        try
        {
            Main.rand = new UnifiedRandom(42);
            var expected = new UnifiedRandom(42);
            var spark = new VoidSparkPrt().Configure(20, Color.White);
            spark.OnConfigured();
            if (Main.rand.Next() != expected.Next() || spark.Color != Color.White)
                throw new InvalidOperationException(
                    "Explicit spark color consumed fallback randomness."
                );
            var fallback = new VoidSparkPrt().Configure(20, default);
            fallback.OnConfigured();
            expected.NextBool();
            if (Main.rand.Next() != expected.Next() || fallback.Color == default)
                throw new InvalidOperationException(
                    "Default spark color did not consume one fallback draw."
                );
        }
        finally
        {
            Main.rand = saved;
        }
    }

    private static void VerifyReset(Action reset)
    {
        NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 2 });
        // Reset releases target owners by key, so no GPU resource is needed here.
        NihilityDismember.Targets.Add((1, 0, 2u), null!);
        NihilityDismember.ReassembleFactor = 0.75f;
        reset();
        if (
            NihilityDismember.Actors.Count != 0
            || NihilityDismember.Targets.Count != 0
            || NihilityDismember.ReassembleFactor != 0f
        )
            throw new InvalidOperationException("Dismember reset retained session state.");
        reset();
    }
}
