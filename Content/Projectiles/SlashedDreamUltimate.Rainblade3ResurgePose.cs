using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EvaluateRainblade3(UltCoord3D prevPos)
    {
        // Chains directly from Upper-Left (+U, -Z) end-pose of Rainblade 2 with ZERO preemptive slash!
        UltCoord3D coilHighPos = Screen3D(-20f, 144f, -296f);
        UltCoord3D crashLowPos = Screen3D(42f, -78f, 178f);
        UltCoord3D zanshinLowPos = Screen3D(44f, -82f, 174f);

        if (swingTimer < coilEndTick)
        {
            EvaluateRainblade3Coil(coilHighPos);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateRainblade3Dash(prevPos, coilHighPos, crashLowPos);
        }
        else
        {
            EvaluateRainblade3Zanshin(crashLowPos, zanshinLowPos);
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }

    private void EvaluateStygianResurge(UltCoord3D prevPos)
    {
        UpdateResurgeAnchor();
        ResolveResurgeSeamGeometry(
            out Vector2 windupWorld,
            out Vector2 flashEndWorld,
            out Vector2 finalSettleWorld,
            out Vector2 epicenterWorld,
            out float worldSeamAngle,
            out float ribbonZoom
        );
        resurgeSettlePos3D = WorldPosTo3DAtZ(finalSettleWorld, 0f);

        if (swingTimer < coilEndTick)
        {
            EvaluateResurgeWindup(prevPos, windupWorld);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateResurgeDash(
                prevPos,
                windupWorld,
                flashEndWorld,
                epicenterWorld,
                worldSeamAngle,
                ribbonZoom
            );
        }
        else
        {
            EvaluateResurgeZanshin(
                windupWorld,
                flashEndWorld,
                finalSettleWorld,
                epicenterWorld,
                worldSeamAngle,
                ribbonZoom
            );
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }

    private void UpdateResurgeAnchor()
    {
        bool isRemoteSpectator =
            !WeepNet.Authority && Owner != null && Owner.whoAmI != Main.myPlayer;
        if (isRemoteSpectator)
        {
            if (!resurgeAnchorInitialized)
            {
                resurgeAnchorWorld = SafeFrameOrigin;
                resurgeAnchorInitialized = true;
            }
            return;
        }

        if (!resurgeAnchorInitialized)
        {
            NPC? initial = FindPrimaryTarget();
            resurgeAnchorWorld = initial != null ? initial.Center : SafeFrameOrigin;
            resurgeAnchorInitialized = true;
        }

        if (!resurgeAnchorLocked)
        {
            NPC? primary = FindPrimaryTarget();
            if (primary != null)
                resurgeAnchorWorld = primary.Center;
            if (WeepNet.Authority && swingTimer >= coilEndTick)
                resurgeAnchorLocked = true;
        }
    }

    internal static (
        Vector2 WindupWorld,
        Vector2 FlashEndWorld,
        Vector2 FinalSettleWorld,
        Vector2 EpicenterWorld,
        float WorldSeamAngle
    ) ComputeResurgeSeamPointsForViewport(
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    )
    {
        var (epicenterWorld, worldSeamAngle) = ScreenBreakFinisherSystem.GetResurgeSeamWorld(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );
        Vector2 windupWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeWindupArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 flashEndWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeOvershootArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 finalSettleWorld = ScreenBreakFinisherSystem.ScreenPosToWorld(
            ScreenBreakFinisherSystem.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeHoldArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        return (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle);
    }

    private static Vector2 ComputeFallbackSeamPoint(
        Vector2 anchorWorld,
        float canonicalArtX,
        int facingDir
    )
    {
        float dir = facingDir < 0 ? -1f : 1f;
        float slope = MathF.Tan(ScreenBreakFinisherTuning.SlashAngleRad);
        float dxCanon =
            (canonicalArtX - ScreenBreakFinisherTuning.CanonicalEpicenterX)
            * ScreenBreakFinisherTuning.CanonicalWidth;
        float scale = ScreenBreakFinisherTuning.ResurgeFallbackWorldScale;
        return anchorWorld + new Vector2(dxCanon * dir * scale, dxCanon * slope * scale);
    }

    private void ResolveResurgeSeamGeometry(
        out Vector2 windupWorld,
        out Vector2 flashEndWorld,
        out Vector2 finalSettleWorld,
        out Vector2 epicenterWorld,
        out float worldSeamAngle,
        out float ribbonZoom
    )
    {
        Vector2 anchor = resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin;
        bool isLocalOwner = Owner != null && Owner.whoAmI == Main.myPlayer;
        bool projectFromViewport =
            !Main.dedServ
            && Main.screenWidth > 0
            && Main.screenHeight > 0
            && (
                isLocalOwner
                || (Owner != null && ScreenBreakFinisherSystem.IsPresentingFor(Owner.whoAmI))
            );
        if (!projectFromViewport)
        {
            epicenterWorld = anchor;
            worldSeamAngle = ScreenBreakFinisherSystem.GetSeamAngle(LockedFacingDir);
            windupWorld = ComputeFallbackSeamPoint(
                anchor,
                ScreenBreakFinisherTuning.ResurgeWindupArtX,
                LockedFacingDir
            );
            flashEndWorld = ComputeFallbackSeamPoint(
                anchor,
                ScreenBreakFinisherTuning.ResurgeOvershootArtX,
                LockedFacingDir
            );
            finalSettleWorld = ComputeFallbackSeamPoint(
                anchor,
                ScreenBreakFinisherTuning.ResurgeHoldArtX,
                LockedFacingDir
            );
            ribbonZoom = 1f;
            return;
        }

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        NaughtPlayer? np = isLocalOwner ? Owner!.GetModPlayer<NaughtPlayer>() : null;
        Matrix viewTransform = ResolveResurgeViewTransform(np, screenSize, out ribbonZoom);
        Vector2 screenOrigin =
            isLocalOwner && np != null
                ? ComputeResurgeFrameScreenPos(anchor, LockedFacingDir, screenSize, viewTransform)
                : Main.screenPosition;

        (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle) =
            ComputeResurgeSeamPointsForViewport(
                screenOrigin,
                screenSize,
                viewTransform,
                LockedFacingDir,
                anchor
            );
    }
}
