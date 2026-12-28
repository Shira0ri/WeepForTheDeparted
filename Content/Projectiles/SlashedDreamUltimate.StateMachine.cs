using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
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
        UltimateTimeline.UnsheathMilestones output = timeline.EvaluateUnsheath(Timer);

        // Act 0: Stance Preparation (Frame 1)
        if (output.Begin)
        {
            BeginUnsheathMilestone(naughtPlayer);
        }

        // Unsheath sound cue
        if (output.PlayDrawCue)
        {
            Cue(WeepCueId.UltUnsheath);
        }

        // Unsheath blade draw begins
        if (output.StartWave)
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
        if (output.Complete)
        {
            Cue(WeepCueId.UltReady);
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
        UltimateTimeline.PendingStrikeTrigger preemptive =
            timeline.TryFirePendingPreemptiveStrike();
        if (preemptive.Fired)
        {
            ExecutePreemptiveRainblade(preemptive.IndexOrStage, preemptive.Angle);
        }

        UltimateTimeline.PendingStrikeTrigger mainStrike = timeline.TryFirePendingMainStrike();
        if (mainStrike.Fired)
        {
            if (mainStrike.IndexOrStage < 4)
            {
                ExecuteRainblade(mainStrike.IndexOrStage, mainStrike.Angle);
            }
            else
            {
                ExecuteStygianResurge(mainStrike.Angle);
            }
        }

        timeline.AdvanceSwingAndCooldown();
    }

    private void UpdateSlashingWindow(NaughtPlayer naughtPlayer)
    {
        bool isHolding = naughtPlayer.UltimateHeld;
        bool justPressed = naughtPlayer.ConsumeUltimatePress();
        bool bladesongFast = naughtPlayer != null && naughtPlayer.HasBladesongRain;
        float abilityAnimSpeed = naughtPlayer != null ? naughtPlayer.GetAbilityAnimSpeed() : 1f;

        if (
            timeline.StepSlashingAdmission(
                SlashStage,
                isHolding,
                justPressed,
                bladesongFast,
                abilityAnimSpeed
            )
        )
            AdvanceSlash();
    }

    private bool AdvanceHitstop(NaughtPlayer naughtPlayer)
    {
        if (!timeline.TryConsumeHitstop(out bool continuePostSnapSheath))
            return false;
        if (continuePostSnapSheath)
            UpdateSheathingSequence(naughtPlayer);
        return true;
    }

    private bool UpdateSheathingSequence(NaughtPlayer naughtPlayer)
    {
        UltimateTimeline.SheathStepResult step = timeline.StepSheathing();
        if (!timeline.IsSheathing)
            return false;

        if (step.Started)
        {
            hiddenCameraReleased = false;
            sheathStartPos3D = PlayerPos3D;
            sheathStartLean = PlayerLeanShear;
            Cue(WeepCueId.UltSheath);
            if (WeepNet.Authority)
                DomainNet.BeginUltClosure(
                    naughtPlayer,
                    IsPartialDomain ? UltOrigin : naughtPlayer.Player.Bottom,
                    Math.Max(1, SheathSlideDuration)
                );
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDismember.ReassembleFactor = 0f;

        if (step.ClickReached)
        {
            UpdateFinisherProgress();
            Cue(WeepCueId.UltSheathClick);
            SpawnWaterRipple(
                new UltCoord3D(PlayerPos3D.F, WaterPlaneU, PlayerPos3D.Z),
                120f,
                30,
                0.70f,
                doubleRing: false
            );
        }

        if (step.DamageReached)
        {
            ExecuteSheathingSnap(naughtPlayer);
        }

        if (step.Completed)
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
                CasterProjectile.Slot(Projectile),
                randPos,
                randVel,
                new Color(245, 30, 55, 230),
                Main.rand.NextFloat(0.7f, 1.2f)
            );
        }

        Cue(WeepCueId.UltCast);
        if (naughtPlayer != null && naughtPlayer.Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            naughtPlayer.AddUltCameraRecoil(new Vector2(-LockedFacingDir * 7f, 0f));
            naughtPlayer.PunchUltCameraZoom(0.10f);
        }

        SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 90f, 34, 0.55f, doubleRing: true);
    }
}
