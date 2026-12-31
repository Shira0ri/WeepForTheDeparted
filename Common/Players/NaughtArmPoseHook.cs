using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Players;

internal static class NaughtArmPoseHook
{
    internal readonly record struct PoseOverride(
        bool HasUltPose,
        UltPlayerPose UltPose,
        bool HasSwingPose,
        float SwingFrontRotation,
        Player.CompositeArmStretchAmount SwingFrontStretch,
        float SwingBackRotation,
        Player.CompositeArmStretchAmount SwingBackStretch,
        bool IsDashPose,
        bool IsIdleSheathPose
    )
    {
        public static PoseOverride FromUlt(UltPlayerPose pose) =>
            new(true, pose, false, 0f, default, 0f, default, false, false);

        public static PoseOverride FromSwing(
            float frontRotation,
            Player.CompositeArmStretchAmount frontStretch,
            float backRotation,
            Player.CompositeArmStretchAmount backStretch
        ) =>
            new(
                false,
                default,
                true,
                frontRotation,
                frontStretch,
                backRotation,
                backStretch,
                false,
                false
            );

        public static PoseOverride Dash =>
            new(false, default, false, 0f, default, 0f, default, true, false);

        public static PoseOverride IdleSheath =>
            new(false, default, false, 0f, default, 0f, default, false, true);
    }

    internal static bool IsWorldPlayer(Player player) =>
        player != null
        && (uint)player.whoAmI < Main.maxPlayers
        && ReferenceEquals(Main.player[player.whoAmI], player);

    internal static bool IsHoldingNaught(Player player) =>
        player != null
        && player.active
        && !player.dead
        && !player.ghost
        && player.HeldItem != null
        && WeepProjectileKinds.IsNaughtItemType(player.HeldItem.type);

    internal static void DrawWithSavedPose(
        On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
        LegacyPlayerRenderer renderer,
        Camera camera,
        Player drawPlayer,
        Vector2 position,
        float rotation,
        Vector2 rotationOrigin,
        float shadow,
        float alpha,
        float scale,
        bool headOnly,
        in PoseOverride poseOverride
    )
    {
        var frontArm = drawPlayer.compositeFrontArm;
        var backArm = drawPlayer.compositeBackArm;
        var bodyFrame = drawPlayer.bodyFrame;
        int direction = drawPlayer.direction;
        float gravDir = drawPlayer.gravDir;
        try
        {
            ApplyPoseOverride(drawPlayer, in poseOverride);
            orig(
                renderer,
                camera,
                drawPlayer,
                position,
                rotation,
                rotationOrigin,
                shadow,
                alpha,
                scale,
                headOnly
            );
        }
        finally
        {
            drawPlayer.compositeFrontArm = frontArm;
            drawPlayer.compositeBackArm = backArm;
            if (poseOverride.HasUltPose)
            {
                drawPlayer.bodyFrame = bodyFrame;
                drawPlayer.direction = direction;
                drawPlayer.gravDir = gravDir;
            }
        }
    }

    private static void ApplyPoseOverride(Player drawPlayer, in PoseOverride poseOverride)
    {
        if (poseOverride.HasUltPose)
        {
            UltPlayerPose pose = poseOverride.UltPose;
            drawPlayer.direction = pose.Direction;
            drawPlayer.gravDir = pose.GravDir;
            drawPlayer.bodyFrame = pose.BodyFrame;
            drawPlayer.compositeFrontArm = pose.FrontArm;
            drawPlayer.compositeBackArm = pose.BackArm;
            return;
        }

        if (poseOverride.HasSwingPose)
        {
            drawPlayer.SetCompositeArmFront(
                true,
                poseOverride.SwingFrontStretch,
                poseOverride.SwingFrontRotation
            );
            drawPlayer.SetCompositeArmBack(
                true,
                poseOverride.SwingBackStretch,
                poseOverride.SwingBackRotation
            );
            return;
        }

        if (poseOverride.IsDashPose)
        {
            float dir = drawPlayer.direction;
            float g = drawPlayer.gravDir;
            drawPlayer.SetCompositeArmFront(
                true,
                Player.CompositeArmStretchAmount.Full,
                -dir * 1.35f * g
            );
            drawPlayer.SetCompositeArmBack(
                true,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                dir * 0.85f * g
            );
            return;
        }

        if (poseOverride.IsIdleSheathPose)
        {
            float idleRotation = -drawPlayer.direction * 0.28f * drawPlayer.gravDir;
            drawPlayer.SetCompositeArmFront(
                true,
                Player.CompositeArmStretchAmount.Quarter,
                idleRotation
            );
        }
    }
}
