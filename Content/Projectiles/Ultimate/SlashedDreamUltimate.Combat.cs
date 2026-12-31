using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void AdvanceSlash()
    {
        if (Owner == null)
            return;

        var np = Owner.GetModPlayer<NaughtPlayer>();
        bool isHolding = np.UltimateHeld;
        bool hasBladesong = np.HasBladesongRain;
        bool hasSync = np.HasSynchronizedExecution;
        float abilityAnimSpeed = np.GetAbilityAnimSpeed();

        // Synchronized Execution: clones mirror Rainblade strikes 1-3
        if (hasSync && SlashStage < 3)
            MirrorRainbladeWithClones();

        if (!Main.dedServ)
        {
            choreo.StageStartPos3D = choreo.PlayerPos3D;
            choreo.StageStartLean = choreo.PlayerLeanShear;
            choreo.ResetSwingFlags();
        }

        if (SlashStage == 3)
        {
            PrepareResurgeAnchorAndFacing();
        }

        UltimateTimeline.SlashStartResult started = timeline.BeginSlash(
            SlashStage,
            LockedFacingDir,
            isHolding,
            hasBladesong,
            abilityAnimSpeed
        );
        SlashStage = started.NextSlashStage;
        rainbladeExecutor.ResetSwingCueState(windupAlreadySent: started.PlayWindupImmediately);

        if (started.PlayWindupImmediately)
        {
            PlayWindupSounds();
        }

        if (started.EmitRainblade3Audio)
        {
            WeepCueRouter.Emit(
                Owner.GetModPlayer<NaughtPlayer>(),
                WeepCueId.UltRainblade3Audio,
                Projectile.Center
            );
        }
    }

    private void MirrorRainbladeWithClones()
    {
        if (Owner == null)
            return;

        try
        {
            CollectActiveSyncClones(Owner.whoAmI, syncClonesScratch);
            syncClonesScratch.Sort(static (a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
            float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClonesScratch.Count);
            Vector2 mirrorDir = new(LockedFacingDir, 0f);
            for (int i = 0; i < syncClonesScratch.Count; i++)
                syncClonesScratch[i].PerformMirrorRainblade(SlashStage, mirrorDir, syncScale);
        }
        finally
        {
            syncClonesScratch.Clear();
        }
    }

    private void PrepareResurgeAnchorAndFacing()
    {
        // Stygian Resurge: Calm Lethal Windup on Seam -> Instant Flash-Step Cleave Through Primary Target
        NPC? primary = FindPrimaryTarget();
        int nextFacing = UltimateStrikePlanner.ResolveResurgeFacingDir(
            LockedFacingDir,
            UltOrigin,
            primary
        );
        if (nextFacing != LockedFacingDir)
        {
            int prevFacing = LockedFacingDir;
            LockedFacingDir = nextFacing;
            if (!Main.dedServ)
                choreo.ReprojectOnFacingFlip(
                    SafeFrameOrigin,
                    prevFacing,
                    nextFacing,
                    syncStageStart: true
                );
            if (Owner != null)
                Owner.direction = nextFacing;
        }

        finaleExecutor.PrepareResurgeAnchor(primary, SafeFrameOrigin);
        if (!Main.dedServ)
        {
            cameraDirector.ResetResurgeCapture();
            choreo.ResurgeSettlePos3D = UltCoord3D.Zero;
        }
    }
}
