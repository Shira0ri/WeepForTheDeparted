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

        if (IsMarionetteIndefinite)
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

        float bodyAlpha = Math.Min(
            0.95f,
            visibility * (WeepOctoboltTuning.CloneBodyAlpha + 0.28f * pulseT)
        );
        float rimAlpha = Math.Min(
            1f,
            visibility * (WeepOctoboltTuning.CloneRimAlpha + 0.35f * pulseT)
        );
        float rimOffset = WeepOctoboltTuning.CloneRimOffsetPx + 1.4f * pulseT;
        var rimColor = Color.Lerp(WeepOctoboltTuning.CloneRimColor, Color.White, pulseT * 0.65f);

        NihilityAfterimageRenderer.RenderOctoboltClone(
            Owner,
            cloneWorldCenter,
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
            WeepOctoboltTuning.CloneBodyInk,
            rimColor,
            bodyAlpha,
            rimAlpha,
            rimOffset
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
        if (Owner == null)
            return;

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
        var shift = new Vector2(offsetPx, 0f);
        NihilityAfterimageRenderer.RenderOctoboltClone(
            Owner,
            cloneWorldCenter - shift,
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
            WeepOctoboltTuning.ChromaticMagenta,
            WeepOctoboltTuning.ChromaticMagenta,
            splitAlpha * 0.35f,
            splitAlpha,
            WeepOctoboltTuning.CloneRimOffsetPx
        );
        NihilityAfterimageRenderer.RenderOctoboltClone(
            Owner,
            cloneWorldCenter + shift,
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
            WeepOctoboltTuning.ChromaticCyan,
            WeepOctoboltTuning.ChromaticCyan,
            splitAlpha * 0.35f,
            splitAlpha,
            WeepOctoboltTuning.CloneRimOffsetPx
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

        Color sheathGhostColor = new Color(150, 105, 240) * (opacity * 0.85f);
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
