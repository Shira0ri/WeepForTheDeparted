using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
    private const string SheathTexturePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath";
    private static Asset<Texture2D>? sheathAsset;

    public override void Load()
    {
        if (!Main.dedServ)
            sheathAsset = ModContent.Request<Texture2D>(SheathTexturePath);
    }

    public override void Unload() => sheathAsset = null;

    private void DrawCloneSilhouette(float visibility)
    {
        if (Owner == null)
            return;

        Vector2 drawPos = Projectile.position + snapshotDrawOffset;
        Vector2 cloneWorldCenter = drawPos + Owner.Size * 0.5f;
        float pulseT =
            collectionPulseTimer > 0
                ? MathHelper.Clamp(
                    collectionPulseTimer / (float)WeepOctoboltTuning.CloneCollectionPulseTicks,
                    0f,
                    1f
                )
                : 0f;

        NihilityAfterimageRenderer.SyncAppearance(Owner);

        OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(
            PoseVariant,
            snapshotDirection,
            snapshotGravDir
        );
        RenderClonePose(cloneWorldCenter, in pose, visibility, pulseT);

        if (collectionPulseTimer > 0)
            DrawOctoboltCollectionGlint(cloneWorldCenter, in pose);
    }

    private void RenderClonePose(
        Vector2 cloneWorldCenter,
        in OctoboltClonePosePreset pose,
        float visibility,
        float pulseT
    )
    {
        if (Owner == null)
            return;

        Rectangle bodyFrame = new(
            0,
            pose.BodyFrameIndex * Math.Max(1, snapshotBodyFrame.Height),
            Math.Max(40, snapshotBodyFrame.Width),
            Math.Max(56, snapshotBodyFrame.Height)
        );
        Rectangle legFrame = new(
            0,
            pose.LegFrameIndex * Math.Max(1, snapshotLegFrame.Height),
            Math.Max(40, snapshotLegFrame.Width),
            Math.Max(56, snapshotLegFrame.Height)
        );
        var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
        var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

        if (Age < WeepOctoboltTuning.CloneSpawnChromaticTicks && !IsBeingCollected)
            RenderChromaticSpawnSplit(
                cloneWorldCenter,
                in pose,
                bodyFrame,
                legFrame,
                frontArm,
                backArm,
                visibility
            );

        int pulseAge =
            collectionPulseTimer > 0
                ? WeepOctoboltTuning.CloneCollectionPulseTicks - collectionPulseTimer
                : -1;
        if (pulseAge >= 0 && pulseAge < WeepOctoboltTuning.CloneCollectionSplitTicks)
            RenderChromaticCollectionSplit(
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

        Color hotRim = WeepOctoboltTuning.GetHotRim(DomainRed);
        Color bodyColor = whiteHotFlash ? hotRim : WeepOctoboltTuning.GetCloneBodyInk(DomainRed);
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

    private void RenderChromaticCollectionSplit(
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

    private void RenderChromaticSpawnSplit(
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
            Age / (float)WeepOctoboltTuning.CloneSpawnChromaticTicks,
            0f,
            1f
        );
        float splitRem = 1f - spawnProg;
        float offsetPx = splitRem * WeepOctoboltTuning.CloneSpawnChromaticOffsetPx;
        if (offsetPx <= 0.5f)
            return;

        float splitAlpha = 0.52f * splitRem * visibility;
        RenderChromaticSplitPair(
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

    private void RenderChromaticSplitPair(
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
            DomainRed,
            out Color splitLeft,
            out Color splitRight
        );
        RenderOctoboltPosePass(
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

    private void RenderOctoboltPosePass(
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
    )
    {
        if (Owner == null)
            return;

        NihilityAfterimageRenderer.RenderOctoboltClone(
            Owner,
            worldCenter,
            snapshotDirection,
            snapshotGravDir,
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
    }

    private void DrawSheathAtHip(float opacity)
    {
        if (
            Main.dedServ
            || sheathAsset is not { IsLoaded: true, Value: { IsDisposed: false } sheathTex }
        )
            return;

        // In NaughtSheath.png (180x180):
        // Tsuba / guard center is at (45f, 138f)
        // Scabbard tip is at (172f, 18f)
        // Pommel is at (7f, 164f)
        var origin = new Vector2(45f, 138f);

        int facing = snapshotDirection < 0 ? -1 : 1;
        int grav = snapshotGravDir < 0f ? -1 : 1;
        int bodyH = Owner is { active: true } ? Owner.height : 42;
        float hipY = grav > 0 ? 26f : bodyH - 26f;

        // Position anchored at the clone's hip/beltline (mirrored vertically when gravity-flipped)
        Vector2 drawPos = Projectile.position + snapshotDrawOffset;
        Vector2 hipPos = drawPos + new Vector2(facing > 0 ? 12f : 20f, hipY) - Main.screenPosition;

        // When facing right: 191.5 degrees rotates the scabbard to point down-backwards (+150 deg)
        // and the hilt forward towards the hand (-30 deg).
        // Mirror horizontally/vertically for facing and gravity.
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

        Color sheathBase = DomainRed ? NaughtDomainAttackTuning.Crimson : new Color(150, 105, 240);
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
}
