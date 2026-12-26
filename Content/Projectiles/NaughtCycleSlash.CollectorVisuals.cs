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

        bool launchFlash = timer <= WeepOctoboltTuning.CollectorLaunchFlashTicks;
        Color rimHot = WeepOctoboltTuning.GetHotRim(domainRed);
        Color bodyInk = launchFlash ? rimHot : WeepOctoboltTuning.GetCloneBodyInk(domainRed);

        if (rawU < 0.14f)
            DrawExactClonePose(
                headPos,
                srcDir,
                g,
                srcPose,
                bodyInk,
                Color.White,
                launchFlash ? 1f : 0.94f,
                1f,
                launchFlash ? 2.40f : 1.95f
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
                1.14f,
                0.92f,
                0.92f,
                1f,
                1.85f,
                rimHot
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
        WeepOctoboltTuning.GetChromaticSplitColors(
            domainRed,
            out Color splitLeft,
            out Color splitRight
        );

        if (sep > 0.5f)
        {
            var shift = new Vector2(sep, 0f);
            DrawExactClonePose(
                mergePos - shift,
                dstDir,
                g,
                dstPose,
                splitLeft,
                splitLeft,
                bodyAlpha: 0.30f,
                rimAlpha: 0.72f,
                rimOffsetPx: 1.65f
            );
            DrawExactClonePose(
                mergePos + shift,
                dstDir,
                g,
                dstPose,
                splitRight,
                splitRight,
                bodyAlpha: 0.30f,
                rimAlpha: 0.72f,
                rimOffsetPx: 1.65f
            );
        }

        Color hotRim = WeepOctoboltTuning.GetHotRim(domainRed);
        var settledRim = Color.Lerp(hotRim, Color.White, mergeT > 0.60f ? 0.85f : 0.25f);
        DrawExactClonePose(
            headPos,
            dstDir,
            g,
            dstPose,
            WeepOctoboltTuning.GetCloneBodyInk(domainRed),
            settledRim,
            bodyAlpha: 0.94f,
            rimAlpha: 1f,
            rimOffsetPx: 1.70f + 0.55f * mergeT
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
        Color hotRim = WeepOctoboltTuning.GetHotRim(domainRed);
        var rim = Color.Lerp(Color.White, hotRim, MathHelper.Clamp(driftT * 2.5f, 0f, 1f));
        NihilityAfterimageRenderer.SyncAppearance(Owner);
        DrawExactClonePose(
            wStart + driftOffset,
            srcDir,
            g,
            srcPose,
            WeepOctoboltTuning.GetCloneBodyInk(domainRed),
            rim,
            bodyAlpha: 0.90f * fade,
            rimAlpha: 0.98f * fade,
            rimOffsetPx: 1.85f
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
            WeepOctoboltTuning.GetCloneBodyInk(domainRed),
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
        ReadOnlySpan<float> ghostOffsets = stackalloc float[4] { -0.22f, -0.15f, -0.09f, -0.04f };
        ReadOnlySpan<float> ghostAlphas = stackalloc float[4] { 0.24f, 0.40f, 0.58f, 0.76f };
        int count = Math.Min(WeepOctoboltTuning.CollectorAfterimageCount, ghostOffsets.Length);
        float ghostScale = 0.30f + 0.70f * speedFactor;
        Color outerRim = domainRed
            ? NaughtDomainAttackTuning.Crimson
            : WeepOctoboltTuning.ElectricViolet;
        Color innerRim = WeepOctoboltTuning.GetHotRim(domainRed);

        for (int i = 0; i < count; i++)
        {
            float ghostRawU = rawU + ghostOffsets[i];
            if (ghostRawU <= 0f)
                continue;

            var ghostPos = Vector2.Lerp(wStart, wEnd, FlowEase(ghostRawU));
            float a = ghostAlphas[i] * ghostScale;
            Color rimCol = i >= count - 2 ? innerRim : outerRim;
            DrawCollectorSilhouette(
                ghostPos,
                travelDir,
                g,
                poseVariant: 2,
                leanShear: travelDir * 0.44f,
                bodyTilt: travelDir * 0.22f,
                scaleX: 1.20f,
                scaleY: 0.88f,
                bodyAlpha: a * 0.56f,
                rimAlpha: MathF.Min(1f, a * 1.15f),
                rimOffsetPx: 1.65f,
                rimCol
            );
        }
    }
}
