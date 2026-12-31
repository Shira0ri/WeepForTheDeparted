using System;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

public static class UltimateChoreographyTests
{
    public static void Run()
    {
        TestUnsheath();
        TestReplicaTiming();
        TestMultiPhaseAuthorityLifecycle();
        TestSlashVariantsAndCooldownExtension();
        TestReplicaFrameStepping();
        TestFlowerLockoutScalingAndHitstop();
        for (int stage = 0; stage < 4; stage++)
        {
            Check(false, 99, 100, 0, stage, 3, 0, false, false, false, false);
            Check(false, 100, 100, 2, stage, 3, 50, true, false, false, false);
            Check(true, 99, 100, 2, stage, 3, 0, true, false, false, false);
            Check(true, 99, 100, 0, stage, 3, 0, false, true, false, false);
            Check(false, 100, 100, 0, stage, 3, 1, false, true, false, false);
            Check(false, 1, 1, 0, stage, 3, 99, false, false, false, false);
            Check(false, 1, 1, 0, stage, 3, 0, false, false, false, true);
            Check(true, 0, 1, 0, stage, 3, 0, false, false, false, false);
            Check(true, 0, 0, 0, stage, 3, 0, false, false, false, false);
            Check(false, 1, 1, 2, stage, 3, 0, true, true, true, false);
        }

        var timeline = new UltimateTimeline();
        timeline.ConfigureAdmissionForTest(
            remainingTime: 10,
            holdTimer: 5,
            cooldown: 0,
            pendingStrike: false,
            isSwinging: false
        );
        _ = timeline.StepSlashingAdmission(0, 8, false, false);
        if (timeline.HoldTimer != 0 || timeline.RemainingSlashingTime != 9)
            throw new InvalidOperationException("Admission counters did not update on release.");
    }

    private static void TestUnsheath()
    {
        foreach (float speed in new[] { 1f, 2f, 4f })
        {
            var timeline = new UltimateTimeline();
            timeline.SetCinematicSpeed(speed);
            int cueTick = timeline.UnsheathCueTick;
            int waveTick = timeline.UnsheathWaveTick;
            int duration = timeline.UnsheathDuration;

            for (int tick = 0; tick <= duration + 1; tick++)
            {
                var output = timeline.EvaluateUnsheath(tick);
                if (
                    output.Begin != (tick == 1)
                    || output.PlayDrawCue != (tick == cueTick)
                    || output.StartWave != (tick == waveTick)
                    || output.Complete != (tick == duration)
                )
                    throw new InvalidOperationException(
                        $"Unsheath mismatch at speed {speed}, tick {tick}."
                    );
            }
        }
    }

    private static void TestReplicaTiming()
    {
        for (int hitstop = 0; hitstop < 5; hitstop++)
        {
            for (int elapsed = 0; elapsed < 8; elapsed++)
            {
                foreach (bool damageDone in new[] { false, true })
                {
                    var timeline = new UltimateTimeline();
                    timeline.ApplyReplicaSnapshot(
                        cinematicSpeed: 1f,
                        phase: 4,
                        timer: 100,
                        swingTimer: 12,
                        swingDuration: 34,
                        swingType: 3,
                        sheathTimer: 8,
                        remainingSlashingTime: 250,
                        hitstop: hitstop,
                        sheathClickDone: damageDone,
                        sheathDamageDone: damageDone,
                        elapsed: elapsed,
                        out int reconstructedTimer,
                        out _
                    );
                    int active = Math.Max(0, elapsed - hitstop);
                    if (
                        reconstructedTimer != 100 + elapsed
                        || timeline.SwingTimer != 12 + active
                        || timeline.SheathTimer != 8 + (damageDone ? elapsed : active)
                        || timeline.HitstopFrames != Math.Max(0, hitstop - elapsed)
                    )
                        throw new InvalidOperationException("Replica timing mismatch.");
                }
            }
        }
    }

    private static void TestMultiPhaseAuthorityLifecycle()
    {
        foreach (float speed in new[] { 1f, 2.5f })
            RunSingleAuthorityLifecycle(speed);
    }

    private static void RunSingleAuthorityLifecycle(float speed)
    {
        var timeline = new UltimateTimeline();
        timeline.SetCinematicSpeed(speed);
        int timer = 0,
            stage = 0,
            preemptiveCount = 0,
            mainCount = 0;
        bool sheathStarted = false,
            sheathClicked = false,
            sheathDamaged = false,
            completed = false;

        for (int frame = 0; frame < 1500 && !completed; frame++)
        {
            timer++;
            if (timeline.TryConsumeHitstop(out bool postSnapSheath))
            {
                if (postSnapSheath)
                    completed |= timeline.StepSheathing().Completed;
                continue;
            }

            if (timeline.TryFirePendingPreemptiveStrike().Fired)
            {
                preemptiveCount++;
                timeline.ApplyHitstop(1, minTicks: 0);
            }

            var main = timeline.TryFirePendingMainStrike();
            if (main.Fired)
            {
                mainCount++;
                timeline.ApplyHitstop(main.IndexOrStage >= 3 ? 5 : 3, minTicks: 0);
            }

            timeline.AdvanceSwingAndCooldown();
            if (timer <= timeline.UnsheathDuration)
                continue;

            if (stage < 4)
            {
                if (timeline.StepSlashingAdmission(stage, true, false, false, 1f))
                    stage = timeline.BeginSlash(stage, 1, true, false, 1f).NextSlashStage;
            }
            else
            {
                var sheath = timeline.StepSheathing();
                sheathStarted |= sheath.Started;
                sheathClicked |= sheath.ClickReached;
                if (sheath.DamageReached)
                {
                    sheathDamaged = true;
                    timeline.ApplyHitstop(8, minTicks: 1);
                }
                completed |= sheath.Completed;
            }
        }

        if (
            stage != 4
            || preemptiveCount != 2
            || mainCount != 4
            || !sheathStarted
            || !sheathClicked
            || !sheathDamaged
            || !completed
            || timeline.ComputeNetPhase(timer) != 4
            || timeline.ComputeSheathNetFlags() != 3
        )
            throw new InvalidOperationException(
                $"Multi-phase ultimate lifecycle failed at speed {speed}: stage={stage}, pre={preemptiveCount}, main={mainCount}."
            );
    }

    private static void TestSlashVariantsAndCooldownExtension()
    {
        var baseTimeline = new UltimateTimeline();
        var bladesongTimeline = new UltimateTimeline();
        var baseStart = baseTimeline.BeginSlash(
            0,
            facingDir: -1,
            isHolding: false,
            hasBladesong: false,
            1f
        );
        var fastStart = bladesongTimeline.BeginSlash(
            0,
            facingDir: -1,
            isHolding: false,
            hasBladesong: true,
            1f
        );
        if (
            baseStart.NextSlashStage != 1
            || fastStart.NextSlashStage != 1
            || bladesongTimeline.SwingDuration >= baseTimeline.SwingDuration
            || baseTimeline.PreemptiveStrikeAngle <= 1.5f
        )
            throw new InvalidOperationException(
                "Left-facing or BladesongRain Rainblade 1 scheduling mismatch."
            );

        // ExtendSlashCooldown must raise SlashCooldown before AdvanceSwingAndCooldown decrements it.
        int extended = baseTimeline.SlashCooldown + 12;
        baseTimeline.ExtendSlashCooldown(extended);
        baseTimeline.AdvanceSwingAndCooldown();
        if (baseTimeline.SlashCooldown != extended - 1)
            throw new InvalidOperationException(
                "ExtendSlashCooldown + AdvanceSwingAndCooldown ordering mismatch."
            );
    }

    private static void TestReplicaFrameStepping()
    {
        var timeline = new UltimateTimeline();
        timeline.ApplyReplicaSnapshot(
            cinematicSpeed: 1f,
            phase: 3,
            timer: 250,
            swingTimer: 4,
            swingDuration: 6,
            swingType: 2,
            sheathTimer: 0,
            remainingSlashingTime: 500,
            hitstop: 2,
            sheathClickDone: false,
            sheathDamageDone: false,
            elapsed: 0,
            out int timer,
            out bool newSwing
        );
        if (!newSwing || timer != 250 || timeline.HitstopFrames != 2)
            throw new InvalidOperationException("Initial replica swing snapshot mismatch.");

        // Hitstop freezes swingTimer for 2 ticks, then swingTimer advances up to SwingDuration.
        timeline.StepReplicaFrame(ref timer);
        timeline.StepReplicaFrame(ref timer);
        if (timer != 252 || timeline.HitstopFrames != 0 || timeline.SwingTimer != 4)
            throw new InvalidOperationException("Replica hitstop did not freeze swingTimer.");

        timeline.StepReplicaFrame(ref timer);
        timeline.StepReplicaFrame(ref timer);
        timeline.StepReplicaFrame(ref timer);
        if (timer != 255 || timeline.SwingTimer != 6)
            throw new InvalidOperationException(
                "Replica swingTimer did not clamp at SwingDuration."
            );

        // Post-snap sheathing advances sheathTimer even during hitstop.
        timeline.ApplyReplicaSnapshot(
            cinematicSpeed: 1f,
            phase: 4,
            timer: 400,
            swingTimer: 0,
            swingDuration: 10,
            swingType: 3,
            sheathTimer: 154,
            remainingSlashingTime: 100,
            hitstop: 3,
            sheathClickDone: true,
            sheathDamageDone: true,
            elapsed: 0,
            out timer,
            out newSwing
        );
        timeline.StepReplicaFrame(ref timer);
        if (newSwing || timer != 401 || timeline.HitstopFrames != 2 || timeline.SheathTimer != 155)
            throw new InvalidOperationException(
                "Replica post-snap sheathing did not advance sheathTimer during hitstop."
            );

        VerifyReplicaNewSwingDetection();
    }

    private static void VerifyReplicaNewSwingDetection()
    {
        var timeline = new UltimateTimeline();
        timeline.ApplyReplicaSnapshot(
            1f,
            3,
            250,
            4,
            6,
            2,
            0,
            500,
            2,
            false,
            false,
            0,
            out _,
            out bool first
        );
        timeline.ApplyReplicaSnapshot(
            1f,
            3,
            250,
            4,
            6,
            2,
            0,
            500,
            2,
            false,
            false,
            0,
            out _,
            out bool same
        );
        timeline.ApplyReplicaSnapshot(
            1f,
            3,
            250,
            0,
            10,
            3,
            0,
            500,
            0,
            false,
            false,
            0,
            out _,
            out bool changed
        );
        if (!first || same || !changed)
            throw new InvalidOperationException("Replica isNewSwing transition mismatch.");
    }

    private static void TestFlowerLockoutScalingAndHitstop()
    {
        int baseTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(1f, 1f, false);
        float baseScale = UltimateStrikePlanner.ComputeFlowerDurationScale(baseTicks);
        int baseRealLockout = UltimateStrikePlanner.ComputeFlowerLockoutRealTicks(1, baseScale);
        if (baseTicks != 150 || baseRealLockout != 30)
            throw new InvalidOperationException(
                $"Baseline flower lockout mismatch: total={baseTicks}, lockout={baseRealLockout}."
            );

        int bladesongTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(1f, 1f, true);
        int speedAndBladesongTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(
            1.5f,
            1f,
            true
        );
        int fastUltTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(1f, 4f, false);
        int extremeTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(1.5f, 10f, true);
        if (
            !(
                bladesongTicks < baseTicks
                && speedAndBladesongTicks < bladesongTicks
                && fastUltTicks < speedAndBladesongTicks
                && extremeTicks >= 2
                && extremeTicks < fastUltTicks
            )
        )
            throw new InvalidOperationException(
                "Flower duration did not monotonically shorten with BladesongRain, attack speed, and Fast Ultimate."
            );

        int[] testTotalTicks =
        [
            baseTicks,
            bladesongTicks,
            speedAndBladesongTicks,
            fastUltTicks,
            extremeTicks,
        ];
        foreach (int scaledTicks in testTotalTicks)
        {
            float scale = UltimateStrikePlanner.ComputeFlowerDurationScale(scaledTicks);
            float totalSec = RainbladeFlowerSystem.ComputeTotalDuration(1, scale);
            foreach (int hitstop in new[] { 0, 1, 3, 5 })
            {
                int realLockout = UltimateStrikePlanner.ComputeFlowerLockoutRealTicks(1, scale);
                int cooldown = UltimateStrikePlanner.ComputeFlowerLockoutCooldownTicks(
                    1,
                    scale,
                    hitstop
                );
                // Simulate impact frame decrement, hitstop pause, then post-hitstop frames.
                int remainingCooldown = cooldown - 1;
                if (remainingCooldown <= 0)
                    throw new InvalidOperationException(
                        $"Flower lockout unlocked on the impact frame itself (scaledTicks={scaledTicks}, hitstop={hitstop})."
                    );
                int realFrames = hitstop;
                while (remainingCooldown > 0)
                {
                    remainingCooldown--;
                    realFrames++;
                }

                int expectedFrames = Math.Max(realLockout, hitstop + 1);
                if (realFrames != expectedFrames)
                    throw new InvalidOperationException(
                        $"Hitstop-adjusted flower lockout mismatch: expected {expectedFrames}, got {realFrames} (scaledTicks={scaledTicks}, hitstop={hitstop})."
                    );

                float unlockAgeSec = realFrames / RainbladeFlowerTuning.TicksPerSecond;
                float unlockTick = RainbladeFlowerTimeline.NormalizedTick(unlockAgeSec, totalSec);
                var stateAtUnlock = RainbladeFlowerTimeline.EvaluateTimelineAtAge(
                    unlockAgeSec,
                    totalSec
                );
                if (
                    unlockTick < RainbladeFlowerTuning.PetalHalfGoneTick - 1e-4f
                    || (
                        stateAtUnlock.Active
                        && stateAtUnlock.ErodeFront
                            < RainbladeFlowerTuning.ErodeHalfGoneFront - 1e-4f
                    )
                )
                    throw new InvalidOperationException(
                        $"Slash unlocked before Rainblade flower reached halfway petal point (scaledTicks={scaledTicks}, hitstop={hitstop}, unlockTick={unlockTick})."
                    );
                if (realFrames > hitstop + 1)
                {
                    float prevAgeSec = (realFrames - 1) / RainbladeFlowerTuning.TicksPerSecond;
                    float prevTick = RainbladeFlowerTimeline.NormalizedTick(prevAgeSec, totalSec);
                    if (prevTick >= RainbladeFlowerTuning.PetalHalfGoneTick + 1e-4f)
                        throw new InvalidOperationException(
                            $"Slash stayed locked past halfway petal point (scaledTicks={scaledTicks}, hitstop={hitstop}, prevTick={prevTick})."
                        );
                }
            }
        }
    }

    private static void Check(
        bool expected,
        int expectedTime,
        int time,
        int hold,
        int stage,
        int threshold,
        int cooldown,
        bool held,
        bool pressed,
        bool pending,
        bool swinging
    )
    {
        var timeline = new UltimateTimeline();
        timeline.ConfigureAdmissionForTest(time, hold, cooldown, pending, swinging);
        bool advance = timeline.StepSlashingAdmission(stage, threshold, held, pressed);
        if (advance != expected || timeline.RemainingSlashingTime != expectedTime)
            throw new InvalidOperationException(
                $"Admission mismatch at stage {stage}: advance={advance} (expected {expected}), time={timeline.RemainingSlashingTime} (expected {expectedTime})."
            );
    }
}
