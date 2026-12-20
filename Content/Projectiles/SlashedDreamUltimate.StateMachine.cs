using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void InitializeFreezeAnchor(NaughtPlayer naughtPlayer)
    {
        hasSetFreezePos = true;
        freezePosition = naughtPlayer.Player.position;
        UltOrigin = naughtPlayer.Player.MountedCenter;
        LockedFacingDir = ResolveInitialFacingDir(naughtPlayer.Player);
        VisualDrawDirection = LockedFacingDir;
        naughtPlayer.Player.direction = LockedFacingDir;

        Vector2 capturedScreenPos = Main.dedServ ? Vector2.Zero : Main.screenPosition;
        Vector2 baseAnchorScreenPos = Main.dedServ ? UltOrigin : ComputeCombatAnchorScreenPos();
        if (naughtPlayer != null && !Main.dedServ)
        {
            if (naughtPlayer.Player.whoAmI == Main.myPlayer && !Main.dedServ)
            {
                naughtPlayer.BeginUltCamera(capturedScreenPos, baseAnchorScreenPos);
            }
            naughtPlayer.IsUltVisualActive = true;
        }
        SafeFrameOrigin = Main.dedServ
            ? UltOrigin
            : Ult3DProjection.ComputeSafeFrameOrigin(UltOrigin, baseAnchorScreenPos);
    }

    private void ProcessUnsheathMilestones(NaughtPlayer naughtPlayer)
    {
        // Act 0: Stance Preparation (Frame 1)
        if (Timer == 1)
        {
            BeginUnsheathMilestone(naughtPlayer);
        }

        // Unsheath sound cue
        if (Timer == UnsheathCueTick)
        {
            Cue(5);
        }

        // Unsheath blade draw begins
        if (Timer == UnsheathWaveTick)
        {
            if (WeepNet.Authority && naughtPlayer != null)
                DomainNet.SetWave(
                    naughtPlayer,
                    1,
                    IsPartialDomain ? UltOrigin : naughtPlayer.Player.Bottom,
                    Math.Max(1, UnsheathDuration - UnsheathWaveTick)
                );
            if (Main.netMode == NetmodeID.SinglePlayer)
                NihilityDomainSystem.TargetMusicSilence = 1f;
        }

        // At frame 240: blade fully drawn, enter Ready Zanshin stance
        if (Timer == UnsheathDuration)
        {
            Cue(6);
            if (
                naughtPlayer != null
                && naughtPlayer.Player.whoAmI == Main.myPlayer
                && !Main.dedServ
            )
            {
                naughtPlayer.AddUltCameraRecoil(new Vector2(LockedFacingDir * 9f, 0f));
                naughtPlayer.PunchUltCameraZoom(-0.18f);
            }
            SpawnWaterRipple(
                new UltCoord3D(0f, WaterPlaneU, 0f),
                130f,
                32,
                0.72f,
                doubleRing: true
            );
            StartUltMusic();
        }
    }

    private void ProcessPendingStrikes()
    {
        // Process dedicated preemptive slash hit before main dash-blur strike
        if (hasPendingPreemptiveStrike)
        {
            preemptiveDelayTimer--;
            if (preemptiveDelayTimer <= 0)
            {
                hasPendingPreemptiveStrike = false;
                if (!preemptiveHitDone)
                {
                    preemptiveHitDone = true;
                    ExecutePreemptiveRainblade(preemptiveStrikeStage, preemptiveStrikeAngle);
                }
            }
        }

        // Process delayed impact strike at the apex of the dash-blur
        if (hasPendingStrike)
        {
            impactDelayTimer--;
            if (impactDelayTimer <= 0)
            {
                hasPendingStrike = false;
                if (pendingStrikeIndex < 4)
                {
                    ExecuteRainblade(pendingStrikeIndex, pendingStrikeAngle);
                }
                else
                {
                    ExecuteStygianResurge(pendingStrikeAngle);
                }
            }
        }

        if (isSwinging)
        {
            swingTimer++;
            if (swingTimer >= swingDuration)
            {
                isSwinging = false;
            }
        }

        if (slashCooldown > 0)
        {
            slashCooldown--;
        }
    }

    private void UpdateSlashingWindow(NaughtPlayer naughtPlayer)
    {
        remainingSlashingTime--;

        bool isHolding = naughtPlayer.UltimateHeld;
        bool justPressed = naughtPlayer.ConsumeUltimatePress();

        if (isHolding)
        {
            holdTimer++;
        }
        else
        {
            holdTimer = 0;
        }

        // BladesongRain scales Stages 0-2 by 0.65f; melee attack speed and ult speedup scale all 4 slash holds
        bool bladesongFast = naughtPlayer != null && naughtPlayer.HasBladesongRain;
        bool fastUlt = IsFastUltimateEnabled;
        float animSpeed = ChrysosAnimSpeed.CombineWithCinematicSpeed(
            naughtPlayer != null ? naughtPlayer.GetAbilityAnimSpeed() : 1f,
            cinematicSpeed
        );
        int rainbladeHoldMin = fastUlt ? 2 : 8;
        int resurgeHoldMin = fastUlt ? 2 : 10;
        int stage1Hold = NaughtAttackSpeed.ScaleDurationTicks(
            bladesongFast ? (int)(22 * 0.65f) : 22,
            animSpeed,
            minTicks: rainbladeHoldMin
        );
        int stage2Hold = NaughtAttackSpeed.ScaleDurationTicks(
            bladesongFast ? (int)(22 * 0.65f) : 22,
            animSpeed,
            minTicks: rainbladeHoldMin
        );
        int stage3Hold = NaughtAttackSpeed.ScaleDurationTicks(
            bladesongFast ? (int)(24 * 0.65f) : 24,
            animSpeed,
            minTicks: rainbladeHoldMin
        );
        int resurgeHold = NaughtAttackSpeed.ScaleDurationTicks(
            30,
            animSpeed,
            minTicks: resurgeHoldMin
        );

        bool autoAdvance =
            (SlashStage == 0 && holdTimer >= stage1Hold)
            || (SlashStage == 1 && holdTimer >= stage2Hold)
            || (SlashStage == 2 && holdTimer >= stage3Hold)
            || (SlashStage == 3 && holdTimer >= resurgeHold);

        bool timedOut = remainingSlashingTime <= 0;

        if (
            ((justPressed && slashCooldown <= 0 && !hasPendingStrike) || autoAdvance || timedOut)
            && !hasPendingStrike
        )
        {
            AdvanceSlash();
        }
    }

    private bool AdvanceHitstop(NaughtPlayer naughtPlayer)
    {
        if (hitstopFrames <= 0)
            return false;
        hitstopFrames--;
        if (isSheathing && sheathDamageDone)
            UpdateSheathingSequence(naughtPlayer);
        return true;
    }

    private bool UpdateSheathingSequence(NaughtPlayer naughtPlayer)
    {
        // Post-Resurge: Wait for follow-through to settle, then begin reverse sheathing
        if (isSwinging || hasPendingStrike)
            return false;

        if (!isSheathing)
        {
            isSheathing = true;
            sheathTimer = 0;
            sheathClickDone = false;
            sheathDamageDone = false;
            sheathStartPos3D = PlayerPos3D;
            sheathStartLean = PlayerLeanShear;
            Cue(11);
            if (WeepNet.Authority)
                DomainNet.BeginUltClosure(
                    naughtPlayer,
                    IsPartialDomain ? UltOrigin : naughtPlayer.Player.Bottom,
                    Math.Max(1, SheathSlideDuration)
                );
        }

        sheathTimer++;
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDismember.ReassembleFactor = 0f;

        if (sheathTimer >= SheathSlideDuration && !sheathClickDone)
        {
            sheathClickDone = true;
            Cue(12);
            SpawnWaterRipple(
                new UltCoord3D(0f, WaterPlaneU, 0f),
                120f,
                30,
                0.70f,
                doubleRing: false
            );
        }

        if (sheathTimer >= SheathSlideDuration && !sheathDamageDone)
        {
            sheathDamageDone = true;
            ExecuteSheathingSnap(naughtPlayer);
        }

        if (sheathTimer >= SheathSlideDuration + SheathFinishDelay)
        {
            Projectile.Kill();
            return true;
        }

        return false;
    }

    private void BeginUnsheathMilestone(NaughtPlayer naughtPlayer)
    {
        NihilityTimeStopSystem.Enter("SlashedDreamUltimate");

        for (int i = 0; !Main.dedServ && i < 35; i++)
        {
            Vector2 randPos =
                Main.screenPosition
                + new Vector2(
                    Main.rand.NextFloat(Main.screenWidth),
                    Main.rand.NextFloat(Main.screenHeight)
                );
            Vector2 randVel = new(
                Main.rand.NextFloat(-1.8f, -0.4f),
                Main.rand.NextFloat(0.6f, 1.8f)
            );
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                Projectile.owner,
                randPos,
                randVel,
                new Color(245, 30, 55, 230),
                Main.rand.NextFloat(0.7f, 1.2f)
            );
        }

        Cue(4);
        if (naughtPlayer != null && naughtPlayer.Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            naughtPlayer.AddUltCameraRecoil(new Vector2(-LockedFacingDir * 7f, 0f));
            naughtPlayer.PunchUltCameraZoom(0.10f);
        }

        SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 90f, 34, 0.55f, doubleRing: true);
    }
}
