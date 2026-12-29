using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void InitializeFreezeAnchor(NaughtPlayer naughtPlayer)
    {
        hasSetFreezePos = true;
        freezePosition = naughtPlayer.Player.position;
        UltOrigin = naughtPlayer.Player.MountedCenter;
        LockedFacingDir = ResolveInitialFacingDir(naughtPlayer.Player);
        choreo.VisualDrawDirection = LockedFacingDir;
        naughtPlayer.Player.direction = LockedFacingDir;

        Vector2 capturedScreenPos = Main.dedServ ? Vector2.Zero : Main.screenPosition;
        Vector2 baseAnchorScreenPos = Main.dedServ ? UltOrigin : ComputeCombatAnchorScreenPos();
        if (naughtPlayer != null && !Main.dedServ)
        {
            if (naughtPlayer.Player.whoAmI == Main.myPlayer)
                naughtPlayer.BeginUltCamera(capturedScreenPos, baseAnchorScreenPos);
            naughtPlayer.IsUltVisualActive = true;
        }
        SafeFrameOrigin = Main.dedServ
            ? UltOrigin
            : UltimateChoreoState.ComputeSafeFrameOrigin(UltOrigin, baseAnchorScreenPos);
    }

    private void ProcessUnsheathMilestones(NaughtPlayer naughtPlayer)
    {
        UltimateTimeline.UnsheathMilestones output = timeline.EvaluateUnsheath(Timer);

        if (output.Begin)
            BeginUnsheathMilestone(naughtPlayer);

        if (output.PlayDrawCue)
            Cue(WeepCueId.UltUnsheath);

        if (output.StartWave)
        {
            if (WeepNet.Authority && naughtPlayer != null)
                DomainNet.SetWave(
                    naughtPlayer,
                    1,
                    IsPartialDomain ? UltOrigin : naughtPlayer.Player.Bottom,
                    Math.Max(1, UnsheathDuration - UnsheathWaveTick)
                );
            UltimateFinisherBridge.SetSinglePlayerMusicSilence(1f);
        }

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
            UltimateChoreoState.SpawnWaterRipple(
                Scene,
                new UltCoord3D(0f, WaterPlaneU, 0f),
                SafeFrameOrigin,
                LockedFacingDir,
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
            ExecutePreemptiveRainblade(preemptive.IndexOrStage, preemptive.Angle);

        UltimateTimeline.PendingStrikeTrigger mainStrike = timeline.TryFirePendingMainStrike();
        if (mainStrike.Fired)
        {
            if (mainStrike.IndexOrStage < 4)
                ExecuteRainblade(mainStrike.IndexOrStage, mainStrike.Angle);
            else
                ExecuteStygianResurge(mainStrike.Angle);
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
            if (!Main.dedServ)
            {
                choreo.SheathStartPos3D = choreo.PlayerPos3D;
                choreo.SheathStartLean = choreo.PlayerLeanShear;
            }
            Cue(WeepCueId.UltSheath);
            if (WeepNet.Authority)
                DomainNet.BeginUltClosure(
                    naughtPlayer,
                    IsPartialDomain ? UltOrigin : naughtPlayer.Player.Bottom,
                    Math.Max(1, SheathSlideDuration)
                );
        }

        UltimateFinisherBridge.ResetSinglePlayerDismemberReassemble();

        if (step.ClickReached)
        {
            SyncFinisherAndMusic(canPresent: true, syncMusic: false);
            Cue(WeepCueId.UltSheathClick);
            UltimateChoreoState.SpawnWaterRipple(
                Scene,
                new UltCoord3D(choreo.PlayerPos3D.F, WaterPlaneU, choreo.PlayerPos3D.Z),
                SafeFrameOrigin,
                LockedFacingDir,
                120f,
                30,
                0.70f,
                doubleRing: false
            );
        }

        if (step.DamageReached)
            ExecuteSheathingSnap(naughtPlayer);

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
        UltimateVfxPresenter.SpawnUnsheathPetals(CasterProjectile.Slot(Projectile));
        Cue(WeepCueId.UltCast);
        if (naughtPlayer != null && naughtPlayer.Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            naughtPlayer.AddUltCameraRecoil(new Vector2(-LockedFacingDir * 7f, 0f));
            naughtPlayer.PunchUltCameraZoom(0.10f);
        }

        UltimateChoreoState.SpawnWaterRipple(
            Scene,
            new UltCoord3D(0f, WaterPlaneU, 0f),
            SafeFrameOrigin,
            LockedFacingDir,
            90f,
            34,
            0.55f,
            doubleRing: true
        );
    }
}
