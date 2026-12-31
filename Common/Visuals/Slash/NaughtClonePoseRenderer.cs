using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtClonePoseRenderer
{
    private const string SheathTexturePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath";
    private static Asset<Texture2D>? sheathAsset;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ClonePoseState(
        Vector2 DrawPos,
        int SnapshotDirection,
        float SnapshotGravDir,
        Rectangle SnapshotBodyFrame,
        Rectangle SnapshotLegFrame,
        byte PoseVariant,
        int Age,
        bool IsBeingCollected,
        int CollectionPulseTimer,
        bool DomainRed,
        int ProjectileIdentity
    );

    internal static void LoadTextures()
    {
        if (!Main.dedServ)
            sheathAsset = ModContent.Request<Texture2D>(SheathTexturePath);
    }

    internal static void UnloadTextures() => sheathAsset = null;

    internal static void ComputeFade(
        int age,
        int timeLeft,
        int collectPopTimer,
        bool isBeingCollected,
        bool syncDissipating,
        int syncDissipateTimer,
        int syncDissipateDuration,
        bool ownerInUltimate,
        out float fadeIn,
        out float fadeOut,
        out float visibility
    )
    {
        fadeIn = ChrysosEasing.QuadOut(MathHelper.Clamp(age / 12f, 0f, 1f));
        float collectElapsed = WeepOctoboltTuning.CloneCollectionPopTicks - collectPopTimer;
        float collectFade = isBeingCollected
            ? 1f
                - ChrysosEasing.QuadIn(
                    MathHelper.Clamp(
                        collectElapsed / Math.Max(1f, WeepOctoboltTuning.CloneCollectionSplitTicks),
                        0f,
                        1f
                    )
                )
            : 1f;

        if (syncDissipating)
            fadeOut =
                1f
                - ChrysosEasing.QuadIn(
                    MathHelper.Clamp(syncDissipateTimer / (float)syncDissipateDuration, 0f, 1f)
                );
        else if (ownerInUltimate)
            fadeOut = 1f;
        else
            fadeOut = ChrysosEasing.QuadOut(MathHelper.Clamp(timeLeft / 35f, 0f, 1f));

        visibility = fadeIn * fadeOut * collectFade;
    }

    internal static void DrawCloneSilhouette(
        Player owner,
        in ClonePoseState state,
        float visibility
    )
    {
        Vector2 cloneWorldCenter = state.DrawPos + owner.Size * 0.5f;
        float pulseT =
            state.CollectionPulseTimer > 0
                ? MathHelper.Clamp(
                    state.CollectionPulseTimer
                        / (float)WeepOctoboltTuning.CloneCollectionPulseTicks,
                    0f,
                    1f
                )
                : 0f;

        NihilityAfterimageRenderer.SyncAppearance(owner);

        OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(
            state.PoseVariant,
            state.SnapshotDirection,
            state.SnapshotGravDir
        );
        RenderClonePose(owner, in state, cloneWorldCenter, in pose, visibility, pulseT);

        if (state.CollectionPulseTimer > 0)
            DrawOctoboltCollectionGlint(in state, cloneWorldCenter, in pose);
    }

    internal static void DrawSheathAtHip(
        Player? owner,
        Vector2 drawPos,
        int snapshotDirection,
        float snapshotGravDir,
        bool domainRed,
        float opacity
    )
    {
        if (
            Main.dedServ
            || sheathAsset is not { IsLoaded: true, Value: { IsDisposed: false } sheathTex }
        )
            return;

        var origin = new Vector2(45f, 138f);
        int facing = snapshotDirection < 0 ? -1 : 1;
        int grav = snapshotGravDir < 0f ? -1 : 1;
        int bodyH = owner is { active: true } ? owner.height : 42;
        float hipY = grav > 0 ? 26f : bodyH - 26f;

        Vector2 hipPos = drawPos + new Vector2(facing > 0 ? 12f : 20f, hipY) - Main.screenPosition;
        float rotation = MathHelper.ToRadians(191.5f) * facing * grav;
        SpriteEffects effects = SpriteEffects.None;

        if (facing < 0)
        {
            effects |= SpriteEffects.FlipHorizontally;
            origin.X = sheathTex.Width - origin.X;
        }
        if (grav < 0)
        {
            effects |= SpriteEffects.FlipVertically;
            origin.Y = sheathTex.Height - origin.Y;
        }

        Color sheathBase = domainRed ? NaughtDomainAttackTuning.Crimson : new Color(150, 105, 240);
        Color sheathGhostColor = sheathBase * (opacity * 0.85f);
        Main.EntitySpriteDraw(
            sheathTex,
            hipPos,
            null,
            sheathGhostColor,
            rotation,
            origin,
            0.38f,
            effects,
            0
        );
    }

    private static void RenderClonePose(
        Player owner,
        in ClonePoseState state,
        Vector2 cloneWorldCenter,
        in OctoboltClonePosePreset pose,
        float visibility,
        float pulseT
    )
    {
        Rectangle bodyFrame = new(
            0,
            pose.BodyFrameIndex * Math.Max(1, state.SnapshotBodyFrame.Height),
            Math.Max(40, state.SnapshotBodyFrame.Width),
            Math.Max(56, state.SnapshotBodyFrame.Height)
        );
        Rectangle legFrame = new(
            0,
            pose.LegFrameIndex * Math.Max(1, state.SnapshotLegFrame.Height),
            Math.Max(40, state.SnapshotLegFrame.Width),
            Math.Max(56, state.SnapshotLegFrame.Height)
        );
        var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
        var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

        if (state.Age < WeepOctoboltTuning.CloneSpawnChromaticTicks && !state.IsBeingCollected)
            RenderChromaticSpawnSplit(
                owner,
                in state,
                cloneWorldCenter,
                in pose,
                bodyFrame,
                legFrame,
                frontArm,
                backArm,
                visibility
            );

        int pulseAge =
            state.CollectionPulseTimer > 0
                ? WeepOctoboltTuning.CloneCollectionPulseTicks - state.CollectionPulseTimer
                : -1;
        if (pulseAge >= 0 && pulseAge < WeepOctoboltTuning.CloneCollectionSplitTicks)
            RenderChromaticCollectionSplit(
                owner,
                in state,
                cloneWorldCenter,
                in pose,
                bodyFrame,
                legFrame,
                frontArm,
                backArm,
                pulseAge
            );

        bool whiteHotFlash =
            pulseAge >= 0 && pulseAge < WeepOctoboltTuning.CloneCollectionFlashTicks;
        if (visibility <= 0.01f && !whiteHotFlash)
            return;

        Color hotRim = WeepOctoboltTuning.GetHotRim(state.DomainRed);
        Color bodyColor = whiteHotFlash
            ? hotRim
            : WeepOctoboltTuning.GetCloneBodyInk(state.DomainRed);
        Color rimColor = whiteHotFlash
            ? Color.White
            : Color.Lerp(hotRim, Color.White, pulseT * 0.65f);
        float bodyAlpha = whiteHotFlash
            ? 0.98f
            : Math.Min(0.95f, visibility * (WeepOctoboltTuning.CloneBodyAlpha + 0.28f * pulseT));
        float rimAlpha = whiteHotFlash
            ? 1f
            : Math.Min(1f, visibility * (WeepOctoboltTuning.CloneRimAlpha + 0.35f * pulseT));
        float rimOffset =
            WeepOctoboltTuning.CloneRimOffsetPx + (whiteHotFlash ? 2.1f : 1.4f * pulseT);

        RenderOctoboltPosePass(
            owner,
            in state,
            cloneWorldCenter,
            in pose,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            bodyColor,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffset
        );
    }

    private static void RenderChromaticCollectionSplit(
        Player owner,
        in ClonePoseState state,
        Vector2 cloneWorldCenter,
        in OctoboltClonePosePreset pose,
        Rectangle bodyFrame,
        Rectangle legFrame,
        Player.CompositeArmData frontArm,
        Player.CompositeArmData backArm,
        int pulseAge
    )
    {
        float p = MathHelper.Clamp(
            pulseAge / (float)Math.Max(1, WeepOctoboltTuning.CloneCollectionSplitTicks),
            0f,
            1f
        );
        float sep =
            5f + (1f - MathF.Pow(1f - p, 2.2f)) * WeepOctoboltTuning.CloneCollectionSplitOffsetPx;
        float alpha = (1f - p) * 0.85f;
        if (alpha <= 0.02f)
            return;

        RenderChromaticSplitPair(
            owner,
            in state,
            cloneWorldCenter,
            new Vector2(sep, sep * 0.20f),
            in pose,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            useWhiteRim: true,
            bodyAlpha: alpha * 0.42f,
            rimAlpha: alpha,
            rimOffset: WeepOctoboltTuning.CloneRimOffsetPx + 0.4f
        );
    }

    private static void RenderChromaticSpawnSplit(
        Player owner,
        in ClonePoseState state,
        Vector2 cloneWorldCenter,
        in OctoboltClonePosePreset pose,
        Rectangle bodyFrame,
        Rectangle legFrame,
        Player.CompositeArmData frontArm,
        Player.CompositeArmData backArm,
        float visibility
    )
    {
        float spawnProg = MathHelper.Clamp(
            state.Age / (float)WeepOctoboltTuning.CloneSpawnChromaticTicks,
            0f,
            1f
        );
        float splitRem = 1f - spawnProg;
        float offsetPx = splitRem * WeepOctoboltTuning.CloneSpawnChromaticOffsetPx;
        if (offsetPx <= 0.5f)
            return;

        float splitAlpha = 0.52f * splitRem * visibility;
        RenderChromaticSplitPair(
            owner,
            in state,
            cloneWorldCenter,
            new Vector2(offsetPx, 0f),
            in pose,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            useWhiteRim: false,
            bodyAlpha: splitAlpha * 0.35f,
            rimAlpha: splitAlpha,
            rimOffset: WeepOctoboltTuning.CloneRimOffsetPx
        );
    }

    private static void RenderChromaticSplitPair(
        Player owner,
        in ClonePoseState state,
        Vector2 cloneWorldCenter,
        Vector2 shift,
        in OctoboltClonePosePreset pose,
        Rectangle bodyFrame,
        Rectangle legFrame,
        Player.CompositeArmData frontArm,
        Player.CompositeArmData backArm,
        bool useWhiteRim,
        float bodyAlpha,
        float rimAlpha,
        float rimOffset
    )
    {
        WeepOctoboltTuning.GetChromaticSplitColors(
            state.DomainRed,
            out Color splitLeft,
            out Color splitRight
        );
        RenderOctoboltPosePass(
            owner,
            in state,
            cloneWorldCenter - shift,
            in pose,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            splitLeft,
            useWhiteRim ? Color.White : splitLeft,
            bodyAlpha,
            rimAlpha,
            rimOffset
        );
        RenderOctoboltPosePass(
            owner,
            in state,
            cloneWorldCenter + shift,
            in pose,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            splitRight,
            useWhiteRim ? Color.White : splitRight,
            bodyAlpha,
            rimAlpha,
            rimOffset
        );
    }

    private static void RenderOctoboltPosePass(
        Player owner,
        in ClonePoseState state,
        Vector2 worldCenter,
        in OctoboltClonePosePreset pose,
        Rectangle bodyFrame,
        Rectangle legFrame,
        Player.CompositeArmData frontArm,
        Player.CompositeArmData backArm,
        Color bodyColor,
        Color rimColor,
        float bodyAlpha,
        float rimAlpha,
        float rimOffset
    ) =>
        NihilityAfterimageRenderer.RenderOctoboltClone(
            owner,
            worldCenter,
            state.SnapshotDirection,
            state.SnapshotGravDir,
            bodyFrame,
            legFrame,
            frontArm,
            backArm,
            pose.LeanShear,
            pose.BodyTilt,
            pose.ScaleX,
            pose.ScaleY,
            bodyColor,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffset
        );

    private static void DrawOctoboltCollectionGlint(
        in ClonePoseState state,
        Vector2 cloneCenter,
        in OctoboltClonePosePreset pose
    )
    {
        var scope = OctoboltVfxRenderer.PassScope.Begin();
        if (!scope.IsValid)
            return;

        try
        {
            scope.DomainRed = state.DomainRed;
            float seed = (state.ProjectileIdentity % 19) * 0.17f;
            float starProg =
                1f
                - MathHelper.Clamp(
                    state.CollectionPulseTimer
                        / (float)WeepOctoboltTuning.CloneCollectionPulseTicks,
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
                state.SnapshotDirection >= 0 ? 1f : -1f,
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
