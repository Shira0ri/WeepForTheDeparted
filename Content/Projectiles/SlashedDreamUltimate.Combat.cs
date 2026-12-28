using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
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

        var np = Owner.GetModPlayer<NaughtPlayer>();
        bool isHolding = np.UltimateHeld;
        bool hasBladesong = np != null && np.HasBladesongRain;
        bool hasSync = np != null && np.HasSynchronizedExecution;
        float abilityAnimSpeed = np != null ? np.GetAbilityAnimSpeed() : 1f;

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

        if (started.PlayWindupImmediately)
        {
            windupAudioPlayed = true;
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

    private void PrepareResurgeAnchorAndFacing()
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
    }
}
