using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

/// <summary>
/// Stateful, deterministic timeline owning Slashed Dream ultimate phase timing,
/// slashing-window admission, delayed strike cadence, hitstop, sheathing progression,
/// and multiplayer replica reconstruction.
/// </summary>
internal sealed partial class UltimateTimeline
{
    internal const int MaxSlashingTime = 540;
    internal const int BaseUnsheathDuration = 240;

    private const int BaseUnsheathCueTick = 35;
    private const int BaseUnsheathWaveTick = 60;
    private const int BaseUnsheathGleamEndTick = 85;
    private const int BaseUnsheathEndGleamStartTick = 220;

    private const int BaseSheathSlideDuration = 154;
    private const int BaseSheathGleamDuration = 20;
    private const int BaseSheathFinishDelay = 25;
    private const int BaseSheathSettleDuration = 42;

    internal readonly record struct UnsheathMilestones(
        bool Begin,
        bool PlayDrawCue,
        bool StartWave,
        bool Complete
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct PendingStrikeTrigger(bool Fired, int IndexOrStage, float Angle);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SlashStartResult(
        int NextSlashStage,
        bool PlayWindupImmediately,
        bool EmitRainblade3Audio
    );

    internal readonly record struct SheathStepResult(
        bool Started,
        bool ClickReached,
        bool DamageReached,
        bool Completed
    );

    internal float CinematicSpeed { get; private set; } = ChrysosAnimSpeed.MinCinematicSpeed;
    internal bool IsFastUltimateEnabled => CinematicSpeed > ChrysosAnimSpeed.MinCinematicSpeed;

    internal int ScaleTicks(int baseTicks, int minTicks = 1) =>
        ChrysosAnimSpeed.ScaleCinematicTicks(baseTicks, CinematicSpeed, minTicks);

    internal int UnsheathDuration => ScaleTicks(BaseUnsheathDuration, minTicks: 12);
    internal int UnsheathCueTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathCueTick,
            CinematicSpeed,
            2,
            UnsheathDuration - 3
        );
    internal int UnsheathWaveTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathWaveTick,
            CinematicSpeed,
            UnsheathCueTick + 1,
            UnsheathDuration - 2
        );
    internal int UnsheathGleamEndTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathGleamEndTick,
            CinematicSpeed,
            UnsheathWaveTick + 1,
            UnsheathDuration
        );
    internal int UnsheathEndGleamStartTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathEndGleamStartTick,
            CinematicSpeed,
            UnsheathWaveTick + 1,
            UnsheathDuration - 1
        );

    internal int SheathSlideDuration => ScaleTicks(BaseSheathSlideDuration, minTicks: 6);
    internal int SheathGleamDuration => ScaleTicks(BaseSheathGleamDuration, minTicks: 2);
    internal int SheathFinishDelay => ScaleTicks(BaseSheathFinishDelay, minTicks: 2);
    internal int SheathSettleDuration => ScaleTicks(BaseSheathSettleDuration, minTicks: 3);

    internal int RemainingSlashingTime { get; private set; } = MaxSlashingTime;
    internal int SlashCooldown { get; private set; }
    internal int HoldTimer { get; private set; }
    internal int HitstopFrames { get; private set; }

    internal bool IsSwinging { get; private set; }
    internal int SwingTimer { get; private set; }
    internal int SwingDuration { get; private set; } = 34;
    internal int SwingType { get; private set; }
    internal int PrePhaseEndTick { get; private set; } = 12;
    internal int CoilEndTick { get; private set; } = 17;
    internal int BlurEndTick { get; private set; } = 20;

    internal bool HasPendingStrike { get; private set; }
    internal int PendingStrikeIndex { get; private set; }
    internal float PendingStrikeAngle { get; private set; }
    internal int ImpactDelayTimer { get; private set; }

    internal bool HasPendingPreemptiveStrike { get; private set; }
    internal int PreemptiveStrikeStage { get; private set; }
    internal float PreemptiveStrikeAngle { get; private set; }
    internal int PreemptiveDelayTimer { get; private set; }
    internal bool PreemptiveHitDone { get; private set; }

    internal bool IsSheathing { get; private set; }
    internal int SheathTimer { get; private set; }
    internal bool SheathClickDone { get; private set; }
    internal bool SheathDamageDone { get; private set; }

    internal void SetCinematicSpeed(float speed) => CinematicSpeed = speed;

    internal void ApplyHitstop(int baseTicks, int minTicks = 0) =>
        HitstopFrames = ScaleTicks(baseTicks, minTicks);

    internal void ExtendSlashCooldown(int minCooldown) =>
        SlashCooldown = Math.Max(SlashCooldown, minCooldown);

    internal bool TryConsumeHitstop(out bool continuePostSnapSheath)
    {
        if (HitstopFrames <= 0)
        {
            continuePostSnapSheath = false;
            return false;
        }

        HitstopFrames--;
        continuePostSnapSheath = IsSheathing && SheathDamageDone;
        return true;
    }

    internal UnsheathMilestones EvaluateUnsheath(int timer) =>
        new(
            timer == 1,
            timer == UnsheathCueTick,
            timer == UnsheathWaveTick,
            timer == UnsheathDuration
        );

    internal PendingStrikeTrigger TryFirePendingPreemptiveStrike()
    {
        if (!HasPendingPreemptiveStrike)
            return default;

        PreemptiveDelayTimer--;
        if (PreemptiveDelayTimer > 0)
            return default;

        HasPendingPreemptiveStrike = false;
        if (PreemptiveHitDone)
            return default;

        PreemptiveHitDone = true;
        return new PendingStrikeTrigger(true, PreemptiveStrikeStage, PreemptiveStrikeAngle);
    }

    internal PendingStrikeTrigger TryFirePendingMainStrike()
    {
        if (!HasPendingStrike)
            return default;

        ImpactDelayTimer--;
        if (ImpactDelayTimer > 0)
            return default;

        HasPendingStrike = false;
        return new PendingStrikeTrigger(true, PendingStrikeIndex, PendingStrikeAngle);
    }

    internal void AdvanceSwingAndCooldown()
    {
        if (IsSwinging)
        {
            SwingTimer++;
            if (SwingTimer >= SwingDuration)
                IsSwinging = false;
        }

        if (SlashCooldown > 0)
            SlashCooldown--;
    }

    internal int ComputeHoldThreshold(int slashStage, bool bladesongFast, float abilityAnimSpeed)
    {
        bool fastUlt = IsFastUltimateEnabled;
        float animSpeed = ChrysosAnimSpeed.CombineWithCinematicSpeed(
            abilityAnimSpeed,
            CinematicSpeed
        );
        int rainbladeHoldMin = fastUlt ? 2 : 8;
        int resurgeHoldMin = fastUlt ? 2 : 10;
        int baseTicks = slashStage switch
        {
            0 or 1 => bladesongFast ? (int)(22 * 0.65f) : 22,
            2 => bladesongFast ? (int)(24 * 0.65f) : 24,
            _ => 30,
        };
        int minTicks = slashStage is >= 0 and <= 2 ? rainbladeHoldMin : resurgeHoldMin;
        return NaughtAttackSpeed.ScaleDurationTicks(baseTicks, animSpeed, minTicks: minTicks);
    }

    internal bool StepSlashingAdmission(
        int slashStage,
        bool held,
        bool pressed,
        bool bladesongFast,
        float abilityAnimSpeed
    )
    {
        int threshold = ComputeHoldThreshold(slashStage, bladesongFast, abilityAnimSpeed);
        return StepSlashingAdmission(slashStage, threshold, held, pressed);
    }

    internal bool StepSlashingAdmission(int slashStage, int holdThreshold, bool held, bool pressed)
    {
        bool locked = HasPendingStrike || IsSwinging || SlashCooldown > 0;
        RemainingSlashingTime = locked
            ? RemainingSlashingTime
            : Math.Max(0, RemainingSlashingTime - 1);
        HoldTimer = held ? HoldTimer + 1 : 0;
        bool autoAdvance = slashStage >= 0 && slashStage < 4 && HoldTimer >= holdThreshold;
        return !HasPendingStrike
            && SlashCooldown <= 0
            && (pressed || autoAdvance || (!locked && RemainingSlashingTime <= 0));
    }

    internal SheathStepResult StepSheathing()
    {
        if (IsSwinging || HasPendingStrike)
            return default;

        bool started = false;
        if (!IsSheathing)
        {
            IsSheathing = true;
            SheathTimer = 0;
            SheathClickDone = false;
            SheathDamageDone = false;
            started = true;
        }

        SheathTimer++;

        bool clickReached = false;
        if (SheathTimer >= SheathSlideDuration && !SheathClickDone)
        {
            SheathClickDone = true;
            clickReached = true;
        }

        bool damageReached = false;
        if (SheathTimer >= SheathSlideDuration && !SheathDamageDone)
        {
            SheathDamageDone = true;
            damageReached = true;
        }

        bool completed = SheathTimer >= SheathSlideDuration + SheathFinishDelay;
        return new SheathStepResult(started, clickReached, damageReached, completed);
    }

    internal byte ComputeNetPhase(int timer)
    {
        if (IsSheathing)
            return 4;
        if (IsSwinging)
            return 3;
        return timer >= UnsheathDuration ? (byte)2 : (byte)1;
    }

    internal byte ComputeSheathNetFlags() =>
        (byte)((SheathClickDone ? 1 : 0) | (SheathDamageDone ? 2 : 0));

    internal void ApplyReplicaSnapshot(
        float cinematicSpeed,
        byte phase,
        int timer,
        int swingTimer,
        int swingDuration,
        byte swingType,
        int sheathTimer,
        int remainingSlashingTime,
        int hitstop,
        bool sheathClickDone,
        bool sheathDamageDone,
        int elapsed,
        out int reconstructedTimer,
        out bool isNewSwing
    )
    {
        isNewSwing = phase == 3 && (!IsSwinging || SwingType != swingType);
        CinematicSpeed = cinematicSpeed;
        int active = Math.Max(0, elapsed - hitstop);
        reconstructedTimer = timer + elapsed;
        IsSwinging = phase == 3;
        IsSheathing = phase == 4;
        SwingType = swingType;
        SwingDuration = swingDuration;
        HitstopFrames = Math.Max(0, hitstop - elapsed);
        SwingTimer = swingTimer + active;
        SheathTimer = sheathTimer + (sheathDamageDone ? elapsed : active);
        RemainingSlashingTime = remainingSlashingTime;
        SheathClickDone = sheathClickDone;
        SheathDamageDone = sheathDamageDone;
        PartitionActiveSwingTiming();
    }

    internal void StepReplicaFrame(ref int timer)
    {
        timer++;
        if (HitstopFrames > 0)
        {
            HitstopFrames--;
            if (IsSheathing && SheathDamageDone)
                SheathTimer++;
        }
        else if (IsSwinging && SwingTimer < SwingDuration)
        {
            SwingTimer++;
        }
        else if (IsSheathing)
        {
            SheathTimer++;
        }
    }

    internal void ClearPendingStrikes()
    {
        HasPendingPreemptiveStrike = false;
        HasPendingStrike = false;
        PreemptiveHitDone = false;
    }
}
