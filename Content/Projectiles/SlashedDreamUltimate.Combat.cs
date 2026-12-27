using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void AdvanceSlash()
    {
        if (Owner == null)
            return;

        holdTimer = 0;
        var np = Owner.GetModPlayer<NaughtPlayer>();
        bool isHolding = np.UltimateHeld;
        bool hasBladesong = np != null && np.HasBladesongRain;
        bool hasSync = np != null && np.HasSynchronizedExecution;
        float animSpeed = ChrysosAnimSpeed.CombineWithCinematicSpeed(
            np != null ? np.GetAbilityAnimSpeed() : 1f,
            cinematicSpeed
        );

        // Synchronized Execution: clones mirror Rainblade strikes 1-3
        if (hasSync && SlashStage < 3)
        {
            MirrorRainbladeWithClones();
        }

        stageStartPos3D = PlayerPos3D;
        stageStartLean = PlayerLeanShear;
        preRibbonSpawned = false;
        preRippleSpawned = false;
        windupAudioPlayed = false;
        realRibbonSpawned = false;
        resurgeWindupFlashSpawned = false;
        hasPendingPreemptiveStrike = false;
        preemptiveHitDone = false;

        if (SlashStage == 0)
        {
            BeginFirstRainblade(isHolding, hasBladesong, animSpeed);
        }
        else if (SlashStage == 1)
        {
            BeginSecondRainblade(isHolding, hasBladesong, animSpeed);
        }
        else if (SlashStage == 2)
        {
            BeginThirdRainblade(isHolding, hasBladesong, animSpeed);
        }
        else if (SlashStage == 3)
        {
            BeginResurgeSwing(isHolding, animSpeed);
        }
    }

    private void PartitionPreemptiveStageTiming(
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

    private void SchedulePreemptiveImpact(int stageIndex, float angle, int delay)
    {
        hasPendingPreemptiveStrike = true;
        preemptiveStrikeStage = stageIndex;
        preemptiveStrikeAngle = angle;
        preemptiveDelayTimer = Math.Max(1, delay);
        preemptiveHitDone = false;
    }

    private void StartSwingState(int type, int duration)
    {
        isSwinging = true;
        swingTimer = 0;
        swingDuration = duration;
        swingType = type;
    }

    private void ScheduleImpact(int index, float angle, int delay, bool playWindupImmediately)
    {
        hasPendingStrike = true;
        pendingStrikeIndex = index;
        pendingStrikeAngle = angle;
        impactDelayTimer = delay;

        if (playWindupImmediately)
        {
            windupAudioPlayed = true;
            PlayWindupSounds();
        }
    }

    private void PartitionRainblade3Timing(int duration, out int coilEnd, out int blurEnd)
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

    private void PartitionResurgeTiming(int duration, out int coilEnd, out int blurEnd)
    {
        if (IsFastUltimateEnabled)
        {
            coilEnd = Math.Clamp((int)MathF.Round(duration * 0.40f), 1, Math.Max(1, duration - 2));
            blurEnd = Math.Min(
                Math.Max(coilEnd + 1, duration - 1),
                coilEnd + Math.Max(1, ScaleUltTicks(2, minTicks: 1))
            );
            return;
        }

        coilEnd = Math.Max(4, (int)MathF.Round(duration * 0.40f));
        blurEnd = coilEnd + 2;
    }

    private void MirrorRainbladeWithClones()
    {
        if (Owner == null)
            return;

        int cloneType = ModContent.ProjectileType<NaughtClone>();
        syncClonesScratch.Clear();
        try
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (
                    p.active
                    && CasterProjectile.Slot(p) == Owner.whoAmI
                    && p.type == cloneType
                    && p.ModProjectile is NaughtClone clone
                    && !clone.SyncDissipating
                    && !clone.IsBeingCollected
                )
                    syncClonesScratch.Add(clone);
            }

            syncClonesScratch.Sort(static (a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
            float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClonesScratch.Count);
            Vector2 mirrorDir = new(LockedFacingDir, 0f);
            for (int i = 0; i < syncClonesScratch.Count; i++)
            {
                syncClonesScratch[i].PerformMirrorRainblade(SlashStage, mirrorDir, syncScale);
            }
        }
        finally
        {
            syncClonesScratch.Clear();
        }
    }

    private void BeginFirstRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        // Rainblade 1: Committed Forward-into-Background (+F, -Z) preemptive cut -> Explosive Forward-to-Screen (+F, +Z) cleave
        bool fastUlt = IsFastUltimateEnabled;
        int duration = isHolding ? 22 : 34;
        if (hasBladesong)
            duration = Math.Max(12, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(
            duration,
            animSpeed,
            minTicks: fastUlt ? 5 : 12
        );

        PartitionPreemptiveStageTiming(
            duration,
            out prePhaseEndTick,
            out coilEndTick,
            out blurEndTick
        );
        int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
        int impactDelay = ComputeImpactDelay(duration, blurEndTick);
        float preAngle =
            LockedFacingDir > 0 ? MathHelper.ToRadians(8f) : MathHelper.ToRadians(172f);
        float angle = LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f;

        StartSwingState(0, duration);
        SchedulePreemptiveImpact(1, preAngle, preDelay);
        ScheduleImpact(1, angle, impactDelay, playWindupImmediately: false);
        SlashStage = 1;
        slashCooldown = ComputeSlashCooldown(duration, impactDelay, fastUlt);
    }

    private void BeginSecondRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        // Rainblade 2: Forward-Low-to-Screen (+F, -U, +Z) preemptive draw-slash -> Rising Diagonal Bottom-Right (-U, +Z) to Upper-Left (+U, -Z)
        bool fastUlt = IsFastUltimateEnabled;
        int duration = isHolding ? 22 : 34;
        if (hasBladesong)
            duration = Math.Max(12, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(
            duration,
            animSpeed,
            minTicks: fastUlt ? 5 : 12
        );

        PartitionPreemptiveStageTiming(
            duration,
            out prePhaseEndTick,
            out coilEndTick,
            out blurEndTick
        );
        int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
        int impactDelay = ComputeImpactDelay(duration, blurEndTick);
        float preAngle =
            LockedFacingDir > 0 ? MathHelper.ToRadians(26f) : MathHelper.ToRadians(154f);
        float angle = MathHelper.ToRadians(-146f);

        StartSwingState(1, duration);
        SchedulePreemptiveImpact(2, preAngle, preDelay);
        ScheduleImpact(2, angle, impactDelay, playWindupImmediately: false);
        SlashStage = 2;
        slashCooldown = ComputeSlashCooldown(duration, impactDelay, fastUlt);
    }

    private void BeginThirdRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        if (Owner == null)
            return;

        // Rainblade 3: Direct continuation from Upper-Left (+U, -Z) -> Big Descending Diagonal to Bottom-Right (-U, +Z)
        bool fastUlt = IsFastUltimateEnabled;
        int duration = isHolding ? 24 : 38;
        if (hasBladesong)
            duration = Math.Max(13, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(
            duration,
            animSpeed,
            minTicks: fastUlt ? 4 : 11
        );

        prePhaseEndTick = 0;
        PartitionRainblade3Timing(duration, out coilEndTick, out blurEndTick);
        int impactDelay = ComputeImpactDelay(duration, blurEndTick);
        float angle = MathHelper.ToRadians(34f);

        StartSwingState(2, duration);
        ScheduleImpact(3, angle, impactDelay, playWindupImmediately: true);
        SlashStage = 3;
        slashCooldown = ComputeSlashCooldown(duration, impactDelay, fastUlt);

        WeepCueRouter.Emit(
            Owner.GetModPlayer<NaughtPlayer>(),
            WeepCueId.UltRainblade3Audio,
            Projectile.Center
        );
    }

    internal static int ResolveResurgeFacingDir(
        int currentFacing,
        Vector2 referenceWorld,
        NPC? primary
    )
    {
        if (primary != null)
        {
            float dx = primary.Center.X - referenceWorld.X;
            if (MathF.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        return currentFacing >= 0 ? 1 : -1;
    }

    private void BeginResurgeSwing(bool isHolding, float animSpeed)
    {
        // Stygian Resurge: Calm Lethal Windup on Seam -> Instant Flash-Step Cleave Through Primary Target
        NPC? primary = FindPrimaryTarget();
        int nextFacing = ResolveResurgeFacingDir(LockedFacingDir, UltOrigin, primary);
        if (nextFacing != LockedFacingDir)
        {
            Vector2 prevWorld = Ult3DProjection.Project(
                stageStartPos3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out _
            );
            LockedFacingDir = nextFacing;
            VisualDrawDirection = nextFacing;
            stageStartPos3D = WorldPosTo3DAtZ(prevWorld, stageStartPos3D.Z);
            PlayerPos3D = stageStartPos3D;
            if (Owner != null)
                Owner.direction = nextFacing;
        }

        resurgeAnchorWorld = primary != null ? primary.Center : SafeFrameOrigin;
        resurgeAnchorInitialized = true;
        resurgeAnchorLocked = false;
        resurgeCamStartCaptured = false;
        resurgeSettlePos3D = UltCoord3D.Zero;

        bool fastUlt = IsFastUltimateEnabled;
        int duration = NaughtAttackSpeed.ScaleDurationTicks(
            isHolding ? 28 : 46,
            animSpeed,
            minTicks: fastUlt ? 4 : 14
        );
        prePhaseEndTick = 0;
        PartitionResurgeTiming(duration, out coilEndTick, out blurEndTick);
        int impactDelay = ComputeImpactDelay(duration, blurEndTick);
        float angle = MathHelper.Pi;

        StartSwingState(3, duration);
        ScheduleImpact(4, angle, impactDelay, playWindupImmediately: true);
        SlashStage = 4;
    }
}
