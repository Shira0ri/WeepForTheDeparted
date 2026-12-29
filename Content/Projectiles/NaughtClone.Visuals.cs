using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed partial class NaughtClone
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !poseCaptured || Owner == null || !Owner.active)
            return false;

        if (syncCrossSlashTimer > 0)
            NaughtCloneOverlayRenderer.DrawSyncCrossSlashShaderEffects(
                syncCrossSlashTimer,
                SyncCrossSlashDuration,
                syncCrossSlashStart,
                syncCrossSlashEnd,
                syncCrossSlashTargetCenter,
                syncEmitRuptureFlash,
                syncShaderSeed
            );

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        NaughtClonePoseRenderer.ComputeFade(
            Age,
            Projectile.timeLeft,
            collectPopTimer,
            IsBeingCollected,
            SyncDissipating,
            syncDissipateTimer,
            SyncDissipateDuration,
            naughtPlayer != null && naughtPlayer.IsInUltimate,
            out float fadeIn,
            out float fadeOut,
            out float visibility
        );

        if (visibility <= 0.01f && collectionPulseTimer <= 0)
            return false;

        if (visibility > 0.01f && naughtPlayer != null)
            DrawCloneUpgradeEffects(naughtPlayer, fadeIn, fadeOut);

        Vector2 drawPos = Projectile.position + snapshotDrawOffset;
        var poseState = new NaughtClonePoseRenderer.ClonePoseState(
            drawPos,
            snapshotDirection,
            snapshotGravDir,
            snapshotBodyFrame,
            snapshotLegFrame,
            PoseVariant,
            Age,
            IsBeingCollected,
            collectionPulseTimer,
            DomainRed,
            Projectile.identity
        );
        NaughtClonePoseRenderer.DrawCloneSilhouette(Owner, in poseState, visibility);

        if (visibility > 0.01f)
            NaughtClonePoseRenderer.DrawSheathAtHip(
                Owner,
                drawPos,
                snapshotDirection,
                snapshotGravDir,
                DomainRed,
                visibility * 0.55f
            );

        return false;
    }

    private void DrawCloneUpgradeEffects(NaughtPlayer naughtPlayer, float fadeIn, float fadeOut)
    {
        if (naughtPlayer.HasShadowMarionette && MarionetteTetherNPCs.Count > 0)
        {
            float stringVisibility = fadeIn * fadeOut;
            Vector2 cloneCenter = Projectile.Center - Main.screenPosition;
            for (int i = 0; i < MarionetteTetherNPCs.Count; i++)
            {
                if (MarionetteTetherNPCs[i].Resolve() is { } targetNpc)
                {
                    int tetherStack = targetNpc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(
                        out var knotData
                    )
                        ? Math.Clamp(knotData.MarionetteTetherCount, 1, MaxMarionetteClones)
                        : 1;
                    NaughtCloneOverlayRenderer.DrawPuppetString(
                        cloneCenter,
                        targetNpc.Center - Main.screenPosition,
                        Vector2.Distance(Projectile.Center, targetNpc.Center),
                        tetherStack,
                        stringVisibility,
                        i
                    );
                }
            }
        }

        if (naughtPlayer.HasShadowCrucible)
        {
            Vector2 cloneCenter = Projectile.Center - Main.screenPosition;
            NaughtCloneOverlayRenderer.DrawCrucibleAuraRing(
                Main.spriteBatch,
                cloneCenter,
                fadeIn * fadeOut,
                CrucibleActiveOverlapMax,
                CrucibleHasBurningTarget
            );
        }
    }
}
