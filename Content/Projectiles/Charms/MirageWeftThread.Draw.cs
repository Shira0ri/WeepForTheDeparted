using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class MirageWeftThread
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Owner == null || !Owner.active || segments.Count == 0)
            return false;

        if (
            !GameShaders.Misc.TryGetValue("MagicMissile", out MiscShaderData? stripShader)
            && !GameShaders.Misc.TryGetValue("RainbowRod", out stripShader)
        )
            return false;

        if (stripShader == null)
            return false;

        using (var scope = WeepPrimitiveScope.Begin(Main.spriteBatch, BlendState.Additive))
        {
            if (!scope.IsValid)
                return false;

            stripShader.UseSaturation(-2.4f);
            stripShader.UseOpacity(2.2f);
            stripShader.Apply();

            DrawThreadSegments();
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }

        DrawAnchorFlares();
        return false;
    }

    private void DrawThreadSegments()
    {
        float time = Main.GlobalTimeWrappedHourly * 7.5f;
        for (int i = 0; i < segments.Count; i++)
        {
            ThreadSegment seg = segments[i];
            if (seg.Alpha <= 0.01f)
                continue;

            Vector2 diff = seg.End - seg.Start;
            float len = diff.Length();
            if (len < 2f)
                continue;

            activeDrawAlpha = seg.Alpha;
            BuildSegmentSamples(seg.Start, seg.End, diff, len, time + i * 1.15f);

            outerStrip.PrepareStrip(
                samplePositions,
                sampleRotations,
                OuterStripColor,
                OuterStripWidth,
                -Main.screenPosition,
                includeBacksides: true
            );
            outerStrip.DrawTrail();

            coreStrip.PrepareStrip(
                samplePositions,
                sampleRotations,
                CoreStripColor,
                CoreStripWidth,
                -Main.screenPosition,
                includeBacksides: true
            );
            coreStrip.DrawTrail();
        }
    }

    private void BuildSegmentSamples(
        Vector2 start,
        Vector2 end,
        Vector2 diff,
        float length,
        float phase
    )
    {
        Vector2 tangent = diff / length;
        var normal = new Vector2(-tangent.Y, tangent.X);
        float amp = MathHelper.Clamp(length * 0.012f, 1.2f, 3.2f);

        for (int i = 0; i < StripSamples; i++)
        {
            float u = i / (float)(StripSamples - 1);
            float envelope = MathF.Sin(u * MathHelper.Pi);
            float ripple = MathF.Sin(u * MathHelper.TwoPi * 2.5f - phase) * amp * envelope;
            samplePositions[i] = Vector2.Lerp(start, end, u) + normal * ripple;
        }

        for (int i = 0; i < StripSamples; i++)
        {
            Vector2 dir =
                i < StripSamples - 1
                    ? samplePositions[i + 1] - samplePositions[i]
                    : samplePositions[i] - samplePositions[i - 1];
            sampleRotations[i] =
                dir.LengthSquared() > 0.0001f ? dir.ToRotation() : tangent.ToRotation();
        }
    }

    private Color OuterStripColor(float progressOnStrip)
    {
        float wave =
            0.5f
            + 0.5f
                * MathF.Sin(
                    progressOnStrip * MathHelper.TwoPi * 2f - Main.GlobalTimeWrappedHourly * 8f
                );
        var violet = new Color(175, 45, 245);
        var crimson = new Color(240, 26, 62);
        return Color.Lerp(violet, crimson, wave) * (0.75f * activeDrawAlpha);
    }

    private static float OuterStripWidth(float progressOnStrip)
    {
        float endTaper = 0.35f + 0.65f * MathF.Sin(progressOnStrip * MathHelper.Pi);
        return 10f * endTaper;
    }

    private Color CoreStripColor(float progressOnStrip)
    {
        return new Color(255, 225, 242) * (0.95f * activeDrawAlpha);
    }

    private static float CoreStripWidth(float progressOnStrip)
    {
        float endTaper = 0.45f + 0.55f * MathF.Sin(progressOnStrip * MathHelper.Pi);
        return 3.2f * endTaper;
    }

    private void DrawAnchorFlares()
    {
        if (Owner == null)
            return;

        _ = WeepRenderScope.TryGetLoaded(
            TextureAssets.Extra[ExtrasID.ThePerfectGlow],
            out Texture2D? glowTex
        );
        _ = WeepRenderScope.TryGetLoaded(
            TextureAssets.Extra[ExtrasID.SharpTears],
            out Texture2D? flareTex
        );
        if (glowTex == null && flareTex == null)
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            Main.spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.Additive
        );
        if (!scope.IsValid)
            return;

        for (int i = 0; i < activeClones.Count; i++)
        {
            NaughtClone clone = activeClones[i];
            float alpha = GetCloneAlpha(clone);
            if (alpha <= 0.01f)
                continue;

            DrawSingleAnchor(
                glowTex,
                flareTex,
                clone.Projectile.Center - Main.screenPosition,
                alpha * 0.85f
            );
        }

        DrawSingleAnchor(glowTex, flareTex, Owner.MountedCenter - Main.screenPosition, 0.7f);
    }

    private static void DrawSingleAnchor(
        Texture2D? glowTex,
        Texture2D? flareTex,
        Vector2 screenPos,
        float alpha
    )
    {
        if (glowTex != null)
        {
            Vector2 glowOrigin = glowTex.Size() * 0.5f;
            Main.spriteBatch.Draw(
                glowTex,
                screenPos,
                null,
                new Color(185, 45, 255, 0) * (0.55f * alpha),
                0f,
                glowOrigin,
                0.24f,
                SpriteEffects.None,
                0f
            );
        }

        if (flareTex != null)
        {
            Vector2 flareOrigin = flareTex.Size() * 0.5f;
            Color flareCol = new Color(255, 190, 215, 0) * (0.65f * alpha);
            Main.spriteBatch.Draw(
                flareTex,
                screenPos,
                null,
                flareCol,
                0f,
                flareOrigin,
                new Vector2(0.45f, 0.14f),
                SpriteEffects.None,
                0f
            );
            Main.spriteBatch.Draw(
                flareTex,
                screenPos,
                null,
                flareCol,
                MathHelper.PiOver2,
                flareOrigin,
                new Vector2(0.45f, 0.14f),
                SpriteEffects.None,
                0f
            );
        }
    }
}
