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

        var released = UltimateChoreographyDriver.EvaluateAdmission(
            10,
            5,
            0,
            8,
            0,
            false,
            false,
            false,
            false
        );
        if (released.HoldTimer != 0 || released.RemainingSlashingTime != 9)
            throw new InvalidOperationException("Admission counters did not update on release.");
    }

    private static void TestUnsheath()
    {
        for (int tick = 0; tick <= 241; tick++)
        {
            var output = UltimateChoreographyDriver.EvaluateUnsheath(tick, 50, 100, 240);
            if (
                output.Begin != (tick == 1)
                || output.PlayDrawCue != (tick == 50)
                || output.StartWave != (tick == 100)
                || output.Complete != (tick == 240)
            )
                throw new InvalidOperationException($"Unsheath mismatch at tick {tick}.");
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
                    var output = UltimateChoreographyDriver.EvaluateReplicaTiming(
                        100,
                        12,
                        8,
                        hitstop,
                        elapsed,
                        damageDone
                    );
                    int active = Math.Max(0, elapsed - hitstop);
                    if (
                        output.Timer != 100 + elapsed
                        || output.SwingTimer != 12 + active
                        || output.SheathTimer != 8 + (damageDone ? elapsed : active)
                        || output.Hitstop != Math.Max(0, hitstop - elapsed)
                    )
                        throw new InvalidOperationException("Replica timing mismatch.");
                }
            }
        }
    }

    private static void TestFlowerLockoutScalingAndHitstop()
    {
        int baseTicks = SlashedDreamUltimate.ComputeFlowerScaledTotalTicks(1f, 1f, false);
        float baseScale = SlashedDreamUltimate.ComputeFlowerDurationScale(baseTicks);
        int baseRealLockout = SlashedDreamUltimate.ComputeFlowerLockoutRealTicks(1, baseScale);
        if (baseTicks != 150 || baseRealLockout != 30)
            throw new InvalidOperationException(
                $"Baseline flower lockout mismatch: total={baseTicks}, lockout={baseRealLockout}."
            );

        int bladesongTicks = SlashedDreamUltimate.ComputeFlowerScaledTotalTicks(1f, 1f, true);
        int speedAndBladesongTicks = SlashedDreamUltimate.ComputeFlowerScaledTotalTicks(
            1.5f,
            1f,
            true
        );
        int fastUltTicks = SlashedDreamUltimate.ComputeFlowerScaledTotalTicks(1f, 4f, false);
        int extremeTicks = SlashedDreamUltimate.ComputeFlowerScaledTotalTicks(1.5f, 10f, true);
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
            float scale = SlashedDreamUltimate.ComputeFlowerDurationScale(scaledTicks);
            float totalSec = RainbladeFlowerSystem.ComputeTotalDuration(1, scale);
            foreach (int hitstop in new[] { 0, 1, 3, 5 })
            {
                int realLockout = SlashedDreamUltimate.ComputeFlowerLockoutRealTicks(1, scale);
                int cooldown = SlashedDreamUltimate.ComputeFlowerLockoutCooldownTicks(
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
                float unlockTick = RainbladeFlowerSystem.NormalizedTick(unlockAgeSec, totalSec);
                var stateAtUnlock = RainbladeFlowerSystem.EvaluateTimelineAtAge(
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
                    float prevTick = RainbladeFlowerSystem.NormalizedTick(prevAgeSec, totalSec);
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
        var output = UltimateChoreographyDriver.EvaluateAdmission(
            time,
            hold,
            stage,
            threshold,
            cooldown,
            held,
            pressed,
            pending,
            swinging
        );
        if (output.AdvanceSlash != expected || output.RemainingSlashingTime != expectedTime)
            throw new InvalidOperationException(
                $"Admission mismatch at stage {stage}: advance={output.AdvanceSlash} (expected {expected}), time={output.RemainingSlashingTime} (expected {expectedTime})."
            );
    }
}
