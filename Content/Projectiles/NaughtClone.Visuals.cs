using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !poseCaptured || Owner == null || !Owner.active)
            return false;

        if (syncCrossSlashTimer > 0)
        {
            DrawSyncCrossSlashShaderEffects();
        }

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        float fadeIn = ChrysosEasing.QuadOut(MathHelper.Clamp(Age / 12f, 0f, 1f));
        float collectElapsed = WeepOctoboltTuning.CloneCollectionPopTicks - collectPopTimer;
        float collectFade = IsBeingCollected
            ? 1f
                - ChrysosEasing.QuadIn(
                    MathHelper.Clamp(
                        collectElapsed / Math.Max(1f, WeepOctoboltTuning.CloneCollectionSplitTicks),
                        0f,
                        1f
                    )
                )
            : 1f;
        float fadeOut;
        if (SyncDissipating)
            fadeOut =
                1f
                - ChrysosEasing.QuadIn(
                    MathHelper.Clamp(syncDissipateTimer / (float)SyncDissipateDuration, 0f, 1f)
                );
        else if (naughtPlayer != null && naughtPlayer.IsInUltimate)
            fadeOut = 1f;
        else
            fadeOut = ChrysosEasing.QuadOut(MathHelper.Clamp(Projectile.timeLeft / 35f, 0f, 1f));

        float visibility = fadeIn * fadeOut * collectFade;
        if (visibility <= 0.01f && collectionPulseTimer <= 0)
            return false;

        if (visibility > 0.01f && naughtPlayer != null)
            DrawCloneUpgradeEffects(naughtPlayer, fadeIn, fadeOut);

        DrawCloneSilhouette(visibility);

        if (visibility > 0.01f)
            DrawSheathAtHip(visibility * 0.55f);

        return false;
    }

    private void DrawCloneUpgradeEffects(NaughtPlayer naughtPlayer, float fadeIn, float fadeOut)
    {
        // Shadow Marionette: Draw distinct pure-crimson puppet strings with multi-clone tension escalation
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
                    DrawPuppetString(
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

        // Shadow Crucible: Draw upgraded 18-block furnace aura ring
        if (naughtPlayer.HasShadowCrucible)
        {
            Vector2 cloneCenter = Projectile.Center - Main.screenPosition;
            DrawCrucibleAuraRing(
                Main.spriteBatch,
                cloneCenter,
                fadeIn * fadeOut,
                CrucibleActiveOverlapMax,
                CrucibleHasBurningTarget
            );
        }
    }

    private void DrawOctoboltCollectionGlint(Vector2 cloneCenter, in OctoboltClonePosePreset pose)
    {
        if (collectionPulseTimer <= 0)
            return;

        var scope = OctoboltVfxRenderer.PassScope.Begin();
        if (!scope.IsValid)
            return;

        try
        {
            scope.DomainRed = DomainRed;
            float seed = (Projectile.identity % 19) * 0.17f;
            float starProg =
                1f
                - MathHelper.Clamp(
                    collectionPulseTimer / (float)WeepOctoboltTuning.CloneCollectionPulseTicks,
                    0f,
                    1f
                );
            scope.DrawStarGlint(
                cloneCenter,
                WeepOctoboltTuning.CloneCollectionStarHalfSize,
                pose.CrescentAngleOffset + 0.35f,
                starProg,
                1f,
                seed + 0.29f
            );
            scope.DrawCrescentArc(
                cloneCenter,
                WeepOctoboltTuning.CloneCollectionCrescentRadius,
                pose.CrescentAngleOffset,
                WeepOctoboltTuning.CloneCollectionCrescentArcSpan,
                WeepOctoboltTuning.CloneCollectionCrescentThick,
                snapshotDirection >= 0 ? 1f : -1f,
                starProg,
                MathHelper.Clamp(1f - starProg * 1.65f, 0f, 1f),
                0.96f,
                seed + 0.53f,
                ellipseY: WeepOctoboltTuning.CloneCollectionCrescentEllipseY
            );
        }
        finally
        {
            scope.End();
        }
    }
}
