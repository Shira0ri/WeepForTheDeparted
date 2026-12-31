using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed partial class UltimateTimeline
{
    internal SlashStartResult BeginSlash(
        int currentSlashStage,
        int facingDir,
        bool isHolding,
        bool hasBladesong,
        float abilityAnimSpeed
    )
    {
        HoldTimer = 0;
        HasPendingPreemptiveStrike = false;
        PreemptiveHitDone = false;

        float animSpeed = ChrysosAnimSpeed.CombineWithCinematicSpeed(
            abilityAnimSpeed,
            CinematicSpeed
        );
        return currentSlashStage switch
        {
            0 => BeginPreemptiveRainblade(0, 1, facingDir, isHolding, hasBladesong, animSpeed),
            1 => BeginPreemptiveRainblade(1, 2, facingDir, isHolding, hasBladesong, animSpeed),
            2 => BeginThirdRainblade(isHolding, hasBladesong, animSpeed),
            3 => BeginResurge(isHolding, animSpeed),
            _ => new SlashStartResult(currentSlashStage, false, false),
        };
    }

    internal void PartitionActiveSwingTiming()
    {
        if (SwingType < 2)
        {
            PartitionPreemptiveStageTiming(
                SwingDuration,
                out int preEnd,
                out int coilEnd,
                out int blurEnd
            );
            PrePhaseEndTick = preEnd;
            CoilEndTick = coilEnd;
            BlurEndTick = blurEnd;
            return;
        }

        PrePhaseEndTick = 0;
        if (SwingType == 2)
        {
            PartitionRainblade3Timing(SwingDuration, out int coilEnd, out int blurEnd);
            CoilEndTick = coilEnd;
            BlurEndTick = blurEnd;
        }
        else
        {
            PartitionResurgeTiming(SwingDuration, out int coilEnd, out int blurEnd);
            CoilEndTick = coilEnd;
            BlurEndTick = blurEnd;
        }
    }

    internal void PartitionPreemptiveStageTiming(
        int duration,
        out int preEnd,
        out int coilEnd,
        out int blurEnd
    )
    {
        if (!IsFastUltimateEnabled)
        {
            preEnd = Math.Max(4, (int)MathF.Round(duration * 0.36f));
            coilEnd = Math.Max(preEnd + 2, (int)MathF.Round(duration * 0.50f));
            blurEnd = Math.Max(
                coilEnd + 2,
                Math.Min(duration - 4, (int)MathF.Round(duration * 0.59f))
            );
            return;
        }

        preEnd = Math.Clamp((int)MathF.Round(duration * 0.36f), 2, duration - 3);
        coilEnd = Math.Clamp((int)MathF.Round(duration * 0.50f), preEnd + 1, duration - 2);
        blurEnd = Math.Clamp((int)MathF.Round(duration * 0.65f), coilEnd + 1, duration - 1);
    }

    internal void PartitionRainblade3Timing(int duration, out int coilEnd, out int blurEnd)
    {
        if (IsFastUltimateEnabled)
        {
            coilEnd = Math.Clamp((int)MathF.Round(duration * 0.24f), 1, Math.Max(1, duration - 2));
            blurEnd = Math.Clamp(
                (int)MathF.Round(duration * 0.34f),
                coilEnd + 1,
                Math.Max(coilEnd + 1, duration - 1)
            );
            return;
        }

        coilEnd = Math.Max(3, (int)MathF.Round(duration * 0.24f));
        blurEnd = Math.Max(coilEnd + 2, Math.Min(duration - 5, (int)MathF.Round(duration * 0.34f)));
    }

    internal void PartitionResurgeTiming(int duration, out int coilEnd, out int blurEnd)
    {
        if (IsFastUltimateEnabled)
        {
            coilEnd = Math.Clamp((int)MathF.Round(duration * 0.40f), 1, Math.Max(1, duration - 2));
            blurEnd = Math.Min(
                Math.Max(coilEnd + 1, duration - 1),
                coilEnd + Math.Max(1, ScaleTicks(2, minTicks: 1))
            );
            return;
        }

        coilEnd = Math.Max(4, (int)MathF.Round(duration * 0.40f));
        blurEnd = coilEnd + 2;
    }

    internal void ConfigureAdmissionForTest(
        int remainingTime,
        int holdTimer,
        int cooldown,
        bool pendingStrike,
        bool isSwinging
    )
    {
        RemainingSlashingTime = remainingTime;
        HoldTimer = holdTimer;
        SlashCooldown = cooldown;
        HasPendingStrike = pendingStrike;
        IsSwinging = isSwinging;
    }

    internal void ConfigurePoseTimingForTest(
        int preEnd,
        int coilEnd,
        int blurEnd,
        int duration,
        int swingTimer
    )
    {
        PrePhaseEndTick = preEnd;
        CoilEndTick = coilEnd;
        BlurEndTick = blurEnd;
        SwingDuration = duration;
        SwingTimer = swingTimer;
    }

    internal void SetSwingTimerForTest(int swingTimer) => SwingTimer = swingTimer;

    internal void ConfigureSwingForReplicaTest(int swingType, int swingDuration)
    {
        SwingType = swingType;
        SwingDuration = swingDuration;
    }

    internal void SeedPendingStrikesForTest()
    {
        HasPendingPreemptiveStrike = true;
        HasPendingStrike = true;
        PreemptiveHitDone = true;
    }

    private SlashStartResult BeginPreemptiveRainblade(
        int swingType,
        int strikeIndex,
        int facingDir,
        bool isHolding,
        bool hasBladesong,
        float animSpeed
    )
    {
        bool fastUlt = IsFastUltimateEnabled;
        int duration = isHolding ? 22 : 34;
        if (hasBladesong)
            duration = Math.Max(12, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(
            duration,
            animSpeed,
            minTicks: fastUlt ? 5 : 12
        );

        PartitionPreemptiveStageTiming(duration, out int preEnd, out int coilEnd, out int blurEnd);
        int preDelay = ComputePreemptiveImpactDelay(preEnd);
        int impactDelay = ComputeImpactDelay(duration, blurEnd);
        float preAngle;
        float angle;
        if (strikeIndex == 1)
        {
            preAngle = facingDir > 0 ? MathHelper.ToRadians(8f) : MathHelper.ToRadians(172f);
            angle = facingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f;
        }
        else
        {
            preAngle = facingDir > 0 ? MathHelper.ToRadians(26f) : MathHelper.ToRadians(154f);
            angle = MathHelper.ToRadians(-146f);
        }

        StartSwing(swingType, duration, preEnd, coilEnd, blurEnd);
        SchedulePreemptive(strikeIndex, preAngle, preDelay);
        ScheduleMain(strikeIndex, angle, impactDelay);
        SlashCooldown = ComputeSlashCooldown(duration, impactDelay, fastUlt);
        return new SlashStartResult(
            strikeIndex,
            PlayWindupImmediately: false,
            EmitRainblade3Audio: false
        );
    }

    private SlashStartResult BeginThirdRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        bool fastUlt = IsFastUltimateEnabled;
        int duration = isHolding ? 24 : 38;
        if (hasBladesong)
            duration = Math.Max(13, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(
            duration,
            animSpeed,
            minTicks: fastUlt ? 4 : 11
        );

        PartitionRainblade3Timing(duration, out int coilEnd, out int blurEnd);
        int impactDelay = ComputeImpactDelay(duration, blurEnd);
        StartSwing(2, duration, 0, coilEnd, blurEnd);
        ScheduleMain(3, MathHelper.ToRadians(34f), impactDelay);
        SlashCooldown = ComputeSlashCooldown(duration, impactDelay, fastUlt);
        return new SlashStartResult(3, PlayWindupImmediately: true, EmitRainblade3Audio: true);
    }

    private SlashStartResult BeginResurge(bool isHolding, float animSpeed)
    {
        bool fastUlt = IsFastUltimateEnabled;
        int duration = NaughtAttackSpeed.ScaleDurationTicks(
            isHolding ? 28 : 46,
            animSpeed,
            minTicks: fastUlt ? 4 : 14
        );
        PartitionResurgeTiming(duration, out int coilEnd, out int blurEnd);
        int impactDelay = ComputeImpactDelay(duration, blurEnd);
        StartSwing(3, duration, 0, coilEnd, blurEnd);
        ScheduleMain(4, MathHelper.Pi, impactDelay);
        return new SlashStartResult(4, PlayWindupImmediately: true, EmitRainblade3Audio: false);
    }

    private int ComputePreemptiveImpactDelay(int preEnd) =>
        Math.Clamp(
            (int)MathF.Round(preEnd * 0.60f),
            IsFastUltimateEnabled ? 1 : 2,
            Math.Max(1, preEnd - 1)
        );

    private static int ComputeImpactDelay(int duration, int blurEnd) =>
        Math.Clamp(blurEnd - 1, 1, duration - 2);

    private static int ComputeSlashCooldown(int duration, int impactDelay, bool fastUlt) =>
        fastUlt
            ? Math.Clamp(impactDelay + 1, 1, duration - 1)
            : Math.Max(impactDelay + 2, duration - 4);

    private void StartSwing(int type, int duration, int preEnd, int coilEnd, int blurEnd)
    {
        IsSwinging = true;
        SwingTimer = 0;
        SwingDuration = duration;
        SwingType = type;
        PrePhaseEndTick = preEnd;
        CoilEndTick = coilEnd;
        BlurEndTick = blurEnd;
    }

    private void SchedulePreemptive(int stageIndex, float angle, int delay)
    {
        HasPendingPreemptiveStrike = true;
        PreemptiveStrikeStage = stageIndex;
        PreemptiveStrikeAngle = angle;
        PreemptiveDelayTimer = Math.Max(1, delay);
        PreemptiveHitDone = false;
    }

    private void ScheduleMain(int index, float angle, int delay)
    {
        HasPendingStrike = true;
        PendingStrikeIndex = index;
        PendingStrikeAngle = angle;
        ImpactDelayTimer = delay;
    }
}
