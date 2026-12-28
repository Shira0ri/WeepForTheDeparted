using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimatePlayerPoseBuilder
{
    internal static UltPlayerPose CreateFallback(Player owner, int direction) =>
        CreatePlayerPose(
            owner,
            direction,
            -0.28f * direction,
            -0.22f * direction,
            Player.CompositeArmStretchAmount.ThreeQuarters,
            Player.CompositeArmStretchAmount.ThreeQuarters
        );

    internal static UltPlayerPose EvaluateAndApplyToAfterimages(
        Ult3DScene scene,
        int firstNewAfterimage,
        Player owner,
        int visualDrawDirection,
        UltCoord3D hilt3D,
        UltCoord3D tip3D,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        bool isSheathPoseActive,
        bool isSheathing,
        bool isSwinging,
        int timer,
        int unsheathDuration,
        int sheathTimer,
        int sheathSlideDuration
    )
    {
        UltPlayerPose pose = EvaluatePlayerPose(
            owner,
            visualDrawDirection,
            hilt3D,
            tip3D,
            safeFrameOrigin,
            lockedFacingDir,
            isSheathPoseActive,
            isSheathing,
            isSwinging,
            timer,
            unsheathDuration,
            sheathTimer,
            sheathSlideDuration
        );
        for (int i = firstNewAfterimage; i < scene.Afterimages.Count; i++)
        {
            UltAfterimage3D ghost = scene.Afterimages[i];
            ghost.Pose = pose;
            scene.Afterimages[i] = ghost;
        }
        return pose;
    }

    private static UltPlayerPose EvaluatePlayerPose(
        Player owner,
        int visualDrawDirection,
        UltCoord3D hilt3D,
        UltCoord3D tip3D,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        bool isSheathPoseActive,
        bool isSheathing,
        bool isSwinging,
        int timer,
        int unsheathDuration,
        int sheathTimer,
        int sheathSlideDuration
    )
    {
        int drawDir = visualDrawDirection >= 0 ? 1 : -1;

        if (isSheathPoseActive)
        {
            float progress = isSheathing
                ? sheathTimer / (float)sheathSlideDuration
                : timer / (float)unsheathDuration;
            progress = MathHelper.Clamp(progress, 0f, 1f);
            float eased = ChrysosEasing.QuadOut(progress);
            float frontArmAngle =
                -drawDir * MathHelper.Lerp(0.28f, 0.58f, isSheathing ? 1f - eased : eased);
            return CreatePlayerPose(
                owner,
                drawDir,
                frontArmAngle,
                -drawDir * 0.22f,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                Player.CompositeArmStretchAmount.ThreeQuarters
            );
        }

        Vector2 hilt2D = Ult3DProjection.Project(hilt3D, safeFrameOrigin, lockedFacingDir, out _);
        Vector2 tip2D = Ult3DProjection.Project(tip3D, safeFrameOrigin, lockedFacingDir, out _);
        float blade2DRot = (tip2D - hilt2D).ToRotation();

        float armAngle =
            drawDir > 0 ? blade2DRot - MathHelper.PiOver2 : 3f * MathHelper.PiOver2 - blade2DRot;
        return CreatePlayerPose(
            owner,
            drawDir,
            armAngle,
            -drawDir * 0.20f,
            isSwinging
                ? Player.CompositeArmStretchAmount.Full
                : Player.CompositeArmStretchAmount.ThreeQuarters,
            Player.CompositeArmStretchAmount.Quarter
        );
    }

    private static UltPlayerPose CreatePlayerPose(
        Player owner,
        int direction,
        float frontAngle,
        float backAngle,
        Player.CompositeArmStretchAmount frontStretch,
        Player.CompositeArmStretchAmount backStretch
    )
    {
        Rectangle bodyFrame = owner.bodyFrame;
        bodyFrame.Y = 0;
        return new UltPlayerPose(
            direction,
            owner.gravDir,
            bodyFrame,
            owner.legFrame,
            new Player.CompositeArmData(true, frontStretch, frontAngle),
            new Player.CompositeArmData(true, backStretch, backAngle)
        );
    }
}
