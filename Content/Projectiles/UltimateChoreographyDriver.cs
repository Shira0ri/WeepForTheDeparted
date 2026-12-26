using System;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class UltimateChoreographyDriver
{
    internal static UltimatePhaseFrameOutput EvaluateAdmission(
        int remainingTime,
        int holdTimer,
        int stage,
        int holdThreshold,
        int cooldown,
        bool held,
        bool pressed,
        bool pendingStrike,
        bool isSwinging
    )
    {
        bool locked = pendingStrike || isSwinging || cooldown > 0;
        int nextTime = locked ? remainingTime : Math.Max(0, remainingTime - 1);
        int nextHold = held ? holdTimer + 1 : 0;
        bool autoAdvance = stage >= 0 && stage < 4 && nextHold >= holdThreshold;
        bool advance =
            !pendingStrike
            && cooldown <= 0
            && (pressed || autoAdvance || (!locked && nextTime <= 0));
        return new UltimatePhaseFrameOutput(nextTime, nextHold, advance);
    }

    internal static UltimateUnsheathOutput EvaluateUnsheath(
        int timer,
        int cueTick,
        int waveTick,
        int duration
    ) => new(timer == 1, timer == cueTick, timer == waveTick, timer == duration);

    internal static UltimateReplicaTiming EvaluateReplicaTiming(
        int timer,
        int swingTimer,
        int sheathTimer,
        int hitstop,
        int elapsed,
        bool sheathDamageDone
    ) =>
        new(
            timer + elapsed,
            swingTimer + Math.Max(0, elapsed - hitstop),
            sheathTimer + (sheathDamageDone ? elapsed : Math.Max(0, elapsed - hitstop)),
            Math.Max(0, hitstop - elapsed)
        );
}
