using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash
{
    private void DrawMovingCollectorClone(Vector2 wStart, Vector2 wMid, Vector2 wEnd)
    {
        if (Owner == null)
            return;

        float g = Owner.gravDir >= 0f ? 1f : -1f;

        if (timer <= travelTicks)
        {
            DrawTravelingCollectorClone(wStart, wMid, wEnd, g);
            return;
        }

        int postTicks = timer - travelTicks;
        if (IsFinalLunge)
        {
            if (postTicks <= 6)
            {
                float fade = 1f - postTicks / 6f;
                int dirSign = (wEnd.X - wStart.X) >= 0f ? 1 : -1;
                NihilityAfterimageRenderer.SyncAppearance(Owner);
                DrawCollectorSilhouette(
                    wEnd,
                    dirSign,
                    g,
                    poseVariant,
                    leanShear: dirSign * 0.26f,
                    bodyTilt: dirSign * 0.12f,
                    scaleX: 1.12f,
                    scaleY: 0.95f,
                    bodyAlpha: 0.78f * fade,
                    rimAlpha: 0.92f * fade,
                    rimOffsetPx: 1.55f,
                    WeepOctoboltTuning.HotLavender
                );
            }
            return;
        }

        if (postTicks <= pauseTicks)
            DrawPausedCollectorClone(Owner, wStart, wMid, wEnd, g, postTicks);
    }

    private void DrawPausedCollectorClone(
        Player owner,
        Vector2 wStart,
        Vector2 wMid,
        Vector2 wEnd,
        float g,
        int postTicks
    )
    {
        float pauseT =
            pauseTicks > 0 ? MathHelper.Clamp(postTicks / (float)pauseTicks, 0f, 1f) : 1f;
        float flashRim = 1f - pauseT;
        float segOriginX = HasWaypoint ? wMid.X : wStart.X;
        int dirSign = (wEnd.X - segOriginX) >= 0f ? 1 : -1;
        byte stancePose = (byte)((poseVariant + 1) % 2);
        NihilityAfterimageRenderer.SyncAppearance(owner);
        DrawCollectorSilhouette(
            wEnd,
            dirSign,
            g,
            stancePose,
            leanShear: dirSign * 0.16f,
            bodyTilt: dirSign * 0.08f,
            scaleX: 1.04f,
            scaleY: 0.96f,
            bodyAlpha: 0.86f,
            rimAlpha: 0.90f + 0.10f * flashRim,
            rimOffsetPx: 1.45f + 0.65f * flashRim,
            Color.Lerp(WeepOctoboltTuning.CloneRimColor, Color.White, flashRim * 0.55f)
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
        if (Owner == null)
            return;

        OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(
            poseVariant,
            dirSign,
            gravDir
        );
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
            WeepOctoboltTuning.CloneBodyInk,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffsetPx
        );
    }

    private void DrawTravelingCollectorClone(Vector2 wStart, Vector2 wMid, Vector2 wEnd, float g)
    {
        if (Owner == null)
            return;

        float headU = MathHelper.Clamp(
            ChrysosEasing.QuadOut(timer / (float)Math.Max(1, (int)travelTicks)),
            0.02f,
            1f
        );
        Vector2 headPos = EvaluatePath(headU, wStart, wMid, wEnd, out Vector2 headDir, out _);
        NihilityAfterimageRenderer.SyncAppearance(Owner);

        DrawCollectorAfterimages(headU, wStart, wMid, wEnd, g);

        int dirSign = headDir.X >= 0f ? 1 : -1;
        float scaleX = IsFinalLunge ? 1.18f : 1.12f;
        float scaleY = IsFinalLunge ? 0.96f : 0.92f;
        Color leadRim = IsFinalLunge
            ? Color.Lerp(WeepOctoboltTuning.HotLavender, Color.White, 0.45f)
            : WeepOctoboltTuning.HotLavender;
        DrawCollectorSilhouette(
            headPos,
            dirSign,
            g,
            poseVariant,
            leanShear: dirSign * 0.36f,
            bodyTilt: dirSign * 0.18f,
            scaleX: scaleX,
            scaleY: scaleY,
            bodyAlpha: 0.88f,
            rimAlpha: 1.0f,
            rimOffsetPx: 1.75f,
            leadRim
        );
    }

    private void DrawCollectorAfterimages(
        float headU,
        Vector2 wStart,
        Vector2 wMid,
        Vector2 wEnd,
        float g
    )
    {
        ReadOnlySpan<float> ghostOffsets = stackalloc float[3] { -0.15f, -0.09f, -0.04f };
        ReadOnlySpan<float> ghostAlphas = stackalloc float[3] { 0.22f, 0.38f, 0.56f };
        int count = Math.Min(WeepOctoboltTuning.CollectorAfterimageCount, ghostOffsets.Length);

        for (int i = 0; i < count; i++)
        {
            float ghostU = headU + ghostOffsets[i];
            if (ghostU <= 0f)
                continue;

            Vector2 ghostPos = EvaluatePath(ghostU, wStart, wMid, wEnd, out Vector2 gDir, out _);
            int gSign = gDir.X >= 0f ? 1 : -1;
            DrawCollectorSilhouette(
                ghostPos,
                gSign,
                g,
                poseVariant: 2,
                leanShear: gSign * 0.42f,
                bodyTilt: gSign * 0.20f,
                scaleX: 1.24f,
                scaleY: 0.86f,
                bodyAlpha: ghostAlphas[i] * 0.48f,
                rimAlpha: ghostAlphas[i],
                rimOffsetPx: 1.45f,
                WeepOctoboltTuning.HotLavender
            );
        }
    }
}
