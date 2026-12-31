using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimatePlayerPoseBuilder
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct PlayerPoseInput
    {
        public int VisualDrawDirection { get; init; }
        public UltCoord3D Hilt3D { get; init; }
        public UltCoord3D Tip3D { get; init; }
        public Vector2 SafeFrameOrigin { get; init; }
        public int LockedFacingDir { get; init; }
        public bool IsSheathPoseActive { get; init; }
        public bool IsSheathing { get; init; }
        public bool IsSwinging { get; init; }
        public int Timer { get; init; }
        public int UnsheathDuration { get; init; }
        public int SheathTimer { get; init; }
        public int SheathSlideDuration { get; init; }
    }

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
        in PlayerPoseInput input
    )
    {
        UltPlayerPose pose = EvaluatePlayerPose(owner, in input);
        for (int i = firstNewAfterimage; i < scene.Afterimages.Count; i++)
        {
            UltAfterimage3D ghost = scene.Afterimages[i];
            ghost.Pose = pose;
            scene.Afterimages[i] = ghost;
        }
        return pose;
    }

    private static UltPlayerPose EvaluatePlayerPose(Player owner, in PlayerPoseInput input)
    {
        int drawDir = input.VisualDrawDirection >= 0 ? 1 : -1;

        if (input.IsSheathPoseActive)
        {
            float progress = input.IsSheathing
                ? input.SheathTimer / (float)input.SheathSlideDuration
                : input.Timer / (float)input.UnsheathDuration;
            progress = MathHelper.Clamp(progress, 0f, 1f);
            float eased = ChrysosEasing.QuadOut(progress);
            float frontArmAngle =
                -drawDir * MathHelper.Lerp(0.28f, 0.58f, input.IsSheathing ? 1f - eased : eased);
            return CreatePlayerPose(
                owner,
                drawDir,
                frontArmAngle,
                -drawDir * 0.22f,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                Player.CompositeArmStretchAmount.ThreeQuarters
            );
        }

        Vector2 hilt2D = Ult3DProjection.Project(
            input.Hilt3D,
            input.SafeFrameOrigin,
            input.LockedFacingDir,
            out _
        );
        Vector2 tip2D = Ult3DProjection.Project(
            input.Tip3D,
            input.SafeFrameOrigin,
            input.LockedFacingDir,
            out _
        );
        float blade2DRot = (tip2D - hilt2D).ToRotation();

        float armAngle =
            drawDir > 0 ? blade2DRot - MathHelper.PiOver2 : 3f * MathHelper.PiOver2 - blade2DRot;
        return CreatePlayerPose(
            owner,
            drawDir,
            armAngle,
            -drawDir * 0.20f,
            input.IsSwinging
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
