using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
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
        float animSpeed = np != null ? np.GetAbilityAnimSpeed() : 1f;

        // Synchronized Execution: clones mirror Rainblade strikes 1-3
        if (hasSync && SlashStage < 3)
        {
            MirrorRainbladeWithClones();
        }

        stageStartPos3D = PlayerPos3D;
        stageStartLean = PlayerLeanShear;
        preRibbonSpawned = false;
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

    private static void PartitionPreemptiveStageTiming(
        int duration,
        out int preEnd,
        out int coilEnd,
        out int blurEnd
    )
    {
        preEnd = Math.Max(4, (int)MathF.Round(duration * 0.36f));
        coilEnd = Math.Max(preEnd + 2, (int)MathF.Round(duration * 0.50f));
        blurEnd = Math.Max(coilEnd + 2, Math.Min(duration - 4, (int)MathF.Round(duration * 0.59f)));
    }

    private static int ComputePreemptiveImpactDelay(int preEnd) =>
        Math.Max(2, Math.Min(preEnd - 1, (int)MathF.Round(preEnd * 0.60f)));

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

    private void MirrorRainbladeWithClones()
    {
        if (Owner == null)
            return;

        int cloneType = ModContent.ProjectileType<NaughtClone>();
        var syncClones = new List<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == Owner.whoAmI
                && p.type == cloneType
                && p.ModProjectile is NaughtClone clone
                && !clone.SyncDissipating
            )
                syncClones.Add(clone);
        }

        syncClones.Sort(static (a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
        float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClones.Count);
        Vector2 mirrorDir = new(LockedFacingDir, 0f);
        for (int i = 0; i < syncClones.Count; i++)
        {
            syncClones[i].PerformMirrorRainblade(SlashStage, mirrorDir, syncScale);
        }
    }

    private void BeginFirstRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        // Rainblade 1: Committed Forward-into-Background (+F, -Z) preemptive cut -> Explosive Forward-to-Screen (+F, +Z) cleave
        int duration = isHolding ? 22 : 34;
        if (hasBladesong)
            duration = Math.Max(12, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(duration, animSpeed, minTicks: 12);

        PartitionPreemptiveStageTiming(
            duration,
            out prePhaseEndTick,
            out coilEndTick,
            out blurEndTick
        );
        int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
        int impactDelay = blurEndTick - 1;
        float preAngle =
            LockedFacingDir > 0 ? MathHelper.ToRadians(8f) : MathHelper.ToRadians(172f);
        float angle = LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f;

        StartSwingState(0, duration);
        SchedulePreemptiveImpact(1, preAngle, preDelay);
        ScheduleImpact(1, angle, impactDelay, playWindupImmediately: false);
        SlashStage = 1;
        slashCooldown = Math.Max(impactDelay + 2, duration - 4);
    }

    private void BeginSecondRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        // Rainblade 2: Forward-Low-to-Screen (+F, -U, +Z) preemptive draw-slash -> Rising Diagonal Bottom-Right (-U, +Z) to Upper-Left (+U, -Z)
        int duration = isHolding ? 22 : 34;
        if (hasBladesong)
            duration = Math.Max(12, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(duration, animSpeed, minTicks: 12);

        PartitionPreemptiveStageTiming(
            duration,
            out prePhaseEndTick,
            out coilEndTick,
            out blurEndTick
        );
        int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
        int impactDelay = blurEndTick - 1;
        float preAngle =
            LockedFacingDir > 0 ? MathHelper.ToRadians(26f) : MathHelper.ToRadians(154f);
        float angle = MathHelper.ToRadians(-146f);

        StartSwingState(1, duration);
        SchedulePreemptiveImpact(2, preAngle, preDelay);
        ScheduleImpact(2, angle, impactDelay, playWindupImmediately: false);
        SlashStage = 2;
        slashCooldown = Math.Max(impactDelay + 2, duration - 4);
    }

    private void BeginThirdRainblade(bool isHolding, bool hasBladesong, float animSpeed)
    {
        if (Owner == null)
            return;

        // Rainblade 3: Direct continuation from Upper-Left (+U, -Z) -> Big Descending Diagonal to Bottom-Right (-U, +Z)
        int duration = isHolding ? 24 : 38;
        if (hasBladesong)
            duration = Math.Max(13, (int)(duration * 0.65f));
        duration = NaughtAttackSpeed.ScaleDurationTicks(duration, animSpeed, minTicks: 11);

        prePhaseEndTick = 0;
        coilEndTick = Math.Max(3, (int)MathF.Round(duration * 0.24f));
        blurEndTick = Math.Max(
            coilEndTick + 2,
            Math.Min(duration - 5, (int)MathF.Round(duration * 0.34f))
        );
        int impactDelay = blurEndTick - 1;
        float angle = MathHelper.ToRadians(34f);

        StartSwingState(2, duration);
        ScheduleImpact(3, angle, impactDelay, playWindupImmediately: true);
        SlashStage = 3;
        slashCooldown = Math.Max(impactDelay + 2, duration - 4);

        if (!Main.dedServ)
            SoundEngine.PlaySound(
                SoundID.Item30 with
                {
                    Pitch = 0.45f,
                    Volume = 0.75f,
                },
                Owner.Center
            );
    }

    private void BeginResurgeSwing(bool isHolding, float animSpeed)
    {
        // Stygian Resurge: Calm Lethal Windup in Foreground Right (+Z) -> Instant Flash-Step Cleave Right (+Z) to Left (-Z)
        int duration = NaughtAttackSpeed.ScaleDurationTicks(
            isHolding ? 28 : 46,
            animSpeed,
            minTicks: 14
        );
        prePhaseEndTick = 0;
        coilEndTick = Math.Max(4, (int)MathF.Round(duration * 0.40f));
        blurEndTick = coilEndTick + 2;
        int impactDelay = blurEndTick - 1;
        float angle = MathHelper.Pi;

        StartSwingState(3, duration);
        ScheduleImpact(4, angle, impactDelay, playWindupImmediately: true);
        SlashStage = 4;
    }
}
