using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash
{
    private void DrawMovingCollectorClone(Vector2 wStart, Vector2 wEnd)
    {
        if (Owner == null)
            return;

        float g = Owner.gravDir >= 0f ? 1f : -1f;
        UnpackPose(srcPosePacked, out byte srcPose, out int srcDir);
        UnpackPose(dstPosePacked, out byte dstPose, out int dstDir);

        if (IsFinalLunge)
        {
            DrawFinalCloneFollowThrough(wStart, g, srcPose, srcDir);
            return;
        }

        if (timer > travelTicks)
            return;

        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f);
        float u = FlowEase(rawU);
        var headPos = Vector2.Lerp(wStart, wEnd, u);
        int travelDir = (wEnd.X - wStart.X) >= 0f ? 1 : -1;
        float speedFactor = MathF.Pow(1f - rawU, 1.4f);

        NihilityAfterimageRenderer.SyncAppearance(Owner);
        DrawCollectorAfterimages(rawU, wStart, wEnd, travelDir, g, speedFactor);

        if (rawU < 0.12f)
            DrawExactClonePose(
                headPos,
                srcDir,
                g,
                srcPose,
                WeepOctoboltTuning.CloneBodyInk,
                Color.White,
                0.90f,
                1f,
                1.80f
            );
        else if (rawU > WeepOctoboltTuning.CollectorChromaticMergeStartU)
            DrawChromaticMergeCollector(headPos, wEnd, rawU, dstPose, dstDir, g);
        else
            DrawCollectorSilhouette(
                headPos,
                travelDir,
                g,
                2,
                travelDir * 0.36f,
                travelDir * 0.18f,
                1.12f,
                0.92f,
                0.88f,
                1f,
                1.65f,
                WeepOctoboltTuning.HotLavender
            );
    }

    private void DrawChromaticMergeCollector(
        Vector2 headPos,
        Vector2 wEnd,
        float rawU,
        byte dstPose,
        int dstDir,
        float g
    )
    {
        float mergeT =
            (rawU - WeepOctoboltTuning.CollectorChromaticMergeStartU)
            / (1f - WeepOctoboltTuning.CollectorChromaticMergeStartU);
        float sep = (1f - mergeT) * WeepOctoboltTuning.CollectorChromaticMergeOffsetPx;
        var mergePos = Vector2.Lerp(headPos, wEnd, mergeT);
        if (sep > 0.5f)
        {
            var shift = new Vector2(sep, 0f);
            DrawExactClonePose(
                mergePos - shift,
                dstDir,
                g,
                dstPose,
                WeepOctoboltTuning.ChromaticMagenta,
                WeepOctoboltTuning.ChromaticMagenta,
                bodyAlpha: 0.22f,
                rimAlpha: 0.58f,
                rimOffsetPx: 1.45f
            );
            DrawExactClonePose(
                mergePos + shift,
                dstDir,
                g,
                dstPose,
                WeepOctoboltTuning.ChromaticCyan,
                WeepOctoboltTuning.ChromaticCyan,
                bodyAlpha: 0.22f,
                rimAlpha: 0.58f,
                rimOffsetPx: 1.45f
            );
        }

        var settledRim = Color.Lerp(
            WeepOctoboltTuning.HotLavender,
            Color.White,
            mergeT > 0.65f ? 0.75f : 0.20f
        );
        DrawExactClonePose(
            headPos,
            dstDir,
            g,
            dstPose,
            WeepOctoboltTuning.CloneBodyInk,
            settledRim,
            bodyAlpha: 0.90f,
            rimAlpha: 1f,
            rimOffsetPx: 1.55f + 0.45f * mergeT
        );
    }

    private void DrawFinalCloneFollowThrough(Vector2 wStart, float g, byte srcPose, int srcDir)
    {
        if (Owner == null)
            return;

        float total = Math.Max(1f, lingerDuration);
        float driftT = MathHelper.Clamp(timer / total, 0f, 1f);
        float fadeStart = Math.Max(1f, WeepOctoboltTuning.FinaleTensionTicks);
        float fade =
            timer <= fadeStart
                ? 1f
                : MathHelper.Clamp(
                    1f - (timer - fadeStart) / Math.Max(1f, total - fadeStart),
                    0f,
                    1f
                );
        if (fade <= 0.02f)
            return;

        var driftOffset = new Vector2(
            srcDir * WeepOctoboltTuning.CollectorFollowThroughDriftPx * driftT,
            -6f * driftT
        );
        var rim = Color.Lerp(
            Color.White,
            WeepOctoboltTuning.HotLavender,
            MathHelper.Clamp(driftT * 2.5f, 0f, 1f)
        );
        NihilityAfterimageRenderer.SyncAppearance(Owner);
        DrawExactClonePose(
            wStart + driftOffset,
            srcDir,
            g,
            srcPose,
            WeepOctoboltTuning.CloneBodyInk,
            rim,
            bodyAlpha: 0.88f * fade,
            rimAlpha: 0.96f * fade,
            rimOffsetPx: 1.65f
        );
    }

    private void DrawExactClonePose(
        Vector2 worldCenter,
        int dirSign,
        float gravDir,
        byte poseVariant,
        Color bodyColor,
        Color rimColor,
        float bodyAlpha,
        float rimAlpha,
        float rimOffsetPx
    )
    {
        OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(
            poseVariant,
            dirSign,
            gravDir
        );
        RenderCollectorPose(
            worldCenter,
            dirSign,
            gravDir,
            in pose,
            pose.LeanShear,
            pose.BodyTilt,
            pose.ScaleX,
            pose.ScaleY,
            bodyColor,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffsetPx
        );
    }

    private void DrawCollectorSilhouette(
        Vector2 worldCenter,
        int dirSign,
        float gravDir,
        byte poseVariant,
        float leanShear,
        float bodyTilt,
        float scaleX,
        float scaleY,
        float bodyAlpha,
        float rimAlpha,
        float rimOffsetPx,
        Color rimColor
    )
    {
        OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(
            poseVariant,
            dirSign,
            gravDir
        );
        RenderCollectorPose(
            worldCenter,
            dirSign,
            gravDir,
            in pose,
            leanShear,
            bodyTilt,
            scaleX,
            scaleY,
            WeepOctoboltTuning.CloneBodyInk,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffsetPx
        );
    }

    private void RenderCollectorPose(
        Vector2 worldCenter,
        int dirSign,
        float gravDir,
        in OctoboltClonePosePreset pose,
        float leanShear,
        float bodyTilt,
        float scaleX,
        float scaleY,
        Color bodyColor,
        Color rimColor,
        float bodyAlpha,
        float rimAlpha,
        float rimOffsetPx
    )
    {
        if (Owner == null)
            return;

        Rectangle bodyFrame = new(0, pose.BodyFrameIndex * 56, 40, 56);
        Rectangle legFrame = new(0, pose.LegFrameIndex * 56, 40, 56);
        var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
        var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

        NihilityAfterimageRenderer.RenderOctoboltClone(
            Owner,
            worldCenter,
            dirSign,
            gravDir,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            leanShear,
            bodyTilt,
            scaleX,
            scaleY,
            bodyColor,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffsetPx
        );
    }

    private void DrawCollectorAfterimages(
        float rawU,
        Vector2 wStart,
        Vector2 wEnd,
        int travelDir,
        float g,
        float speedFactor
    )
    {
        ReadOnlySpan<float> ghostOffsets = stackalloc float[3] { -0.14f, -0.08f, -0.035f };
        ReadOnlySpan<float> ghostAlphas = stackalloc float[3] { 0.22f, 0.38f, 0.54f };
        int count = Math.Min(WeepOctoboltTuning.CollectorAfterimageCount, ghostOffsets.Length);
        float ghostScale = 0.25f + 0.75f * speedFactor;

        for (int i = 0; i < count; i++)
        {
            float ghostRawU = rawU + ghostOffsets[i];
            if (ghostRawU <= 0f)
                continue;

            var ghostPos = Vector2.Lerp(wStart, wEnd, FlowEase(ghostRawU));
            float a = ghostAlphas[i] * ghostScale;
            DrawCollectorSilhouette(
                ghostPos,
                travelDir,
                g,
                poseVariant: 2,
                leanShear: travelDir * 0.42f,
                bodyTilt: travelDir * 0.20f,
                scaleX: 1.18f,
                scaleY: 0.88f,
                bodyAlpha: a * 0.48f,
                rimAlpha: a,
                rimOffsetPx: 1.45f,
                WeepOctoboltTuning.HotLavender
            );
        }
    }
}
