using System;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

public static class UltimateChoreographyTests
{
    public static void Run()
    {
        TestUnsheath();
        TestReplicaTiming();
        for (int stage = 0; stage < 4; stage++)
        {
            Check(false, 100, 0, stage, 3, 0, false, false, false);
            Check(true, 100, 2, stage, 3, 50, true, false, false);
            Check(true, 100, 0, stage, 3, 0, false, true, false);
            Check(false, 100, 0, stage, 3, 1, false, true, false);
            Check(true, 1, 0, stage, 3, 99, false, false, false);
            Check(false, 1, 2, stage, 3, 0, true, true, true);
        }

        var released = UltimateChoreographyDriver.EvaluateAdmission(
            10,
            5,
            0,
            8,
            0,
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

    private static void Check(
        bool expected,
        int time,
        int hold,
        int stage,
        int threshold,
        int cooldown,
        bool held,
        bool pressed,
        bool pending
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
            pending
        );
        if (output.AdvanceSlash != expected)
            throw new InvalidOperationException($"Admission mismatch at stage {stage}.");
    }
}
