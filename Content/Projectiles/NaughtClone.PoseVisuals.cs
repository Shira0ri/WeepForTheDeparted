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

    private void DrawSheathAtHip(float opacity)
    {
        Texture2D sheathTex = ModContent
            .Request<Texture2D>(
                "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath",
                AssetRequestMode.ImmediateLoad
            )
            .Value;
        if (sheathTex == null)
            return;

        // In NaughtSheath.png (180x180):
        // Tsuba / guard center is at (45f, 138f)
        // Scabbard tip is at (172f, 18f)
        // Pommel is at (7f, 164f)
        var origin = new Vector2(45f, 138f);

        // Position anchored at the clone's hip/beltline
        Vector2 drawPos = Projectile.position + snapshotDrawOffset;
        Vector2 hipPos =
            drawPos + new Vector2(snapshotDirection > 0 ? 12f : 20f, 26f) - Main.screenPosition;

        // When facing right: 191.5 degrees rotates the scabbard to point down-backwards (+150 deg)
        // and the hilt forward towards the hand (-30 deg).
        // When facing left: flip horizontally and negate rotation for exact symmetry.
        float rotation = MathHelper.ToRadians(191.5f);
        SpriteEffects effects = SpriteEffects.None;

        if (snapshotDirection < 0)
        {
            effects = SpriteEffects.FlipHorizontally;
            origin.X = sheathTex.Width - origin.X;
            rotation = -rotation;
        }

        Color sheathGhostColor = new Color(150, 105, 240, (byte)(255 * opacity)) * 0.85f;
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
