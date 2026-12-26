using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class Ult3DRenderHandle
{
    private static readonly ChrysosVertex2D[] seamQuadScratch = new ChrysosVertex2D[4];

    private static void DrawCleavedSeams(
        GraphicsDevice gd,
        Matrix transformMatrix,
        SlashedDreamUltimate ult
    )
    {
        Effect? fx = ChrysosShaderLoader.SlashShader?.Value;
        if (
            fx is not { IsDisposed: false }
            || cachedBrushTex is not { IsDisposed: false }
            || cachedNoiseTex is not { IsDisposed: false }
            || ult.ActiveSeams.Count == 0
        )
            return;

        gd.BlendState = BlendState.AlphaBlend;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        gd.Textures[0] = cachedBrushTex;
        gd.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        gd.Textures[1] = cachedNoiseTex;
        gd.SamplerStates[1] = SamplerState.LinearWrap;

        fx.Parameters["uWorldViewProjection"]?.SetValue(transformMatrix);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uFarSel"]?.SetValue(0f);
        fx.Parameters["uFarDim"]?.SetValue(0f);
        fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
        fx.Parameters["uFlip"]?.SetValue(1f);
        fx.Parameters["uGlint"]?.SetValue(0f);
        fx.Parameters["uColBurn"]?.SetValue(new Vector3(1.15f, 0.24f, 0.36f));

        for (int i = 0; i < ult.ActiveSeams.Count; i++)
        {
            UltCleaveSeam3D seam = ult.ActiveSeams[i];
            float progress = MathHelper.Clamp(seam.Age / (float)Math.Max(1, seam.MaxAge), 0f, 1f);
            if (!seam.PersistUntilSnap && progress >= 1f)
                continue;

            DrawCleavedSeam(gd, fx, seam, progress);
        }

        gd.Textures[1] = null;
        gd.SamplerStates[1] = SamplerState.LinearClamp;
    }

    private static void DrawCleavedSeam(
        GraphicsDevice gd,
        Effect fx,
        UltCleaveSeam3D seam,
        float progress
    )
    {
        float sweep = Ult3DProjection.EaseOutCubic(
            MathHelper.Clamp(seam.Age / UltRenderTuning.SeamSweepFrames, 0f, 1f)
        );
        float flash = MathHelper.Clamp(1f - seam.Age / UltRenderTuning.SeamFlashFrames, 0f, 1f);
        float erode = seam.PersistUntilSnap
            ? MathHelper.Clamp(
                (progress - UltRenderTuning.PersistentErodeStart)
                    * UltRenderTuning.PersistentErodeRate,
                0f,
                UltRenderTuning.PersistentErodeMax
            )
            : Math.Max(
                0f,
                (progress - UltRenderTuning.SeamErodeStart) * UltRenderTuning.SeamErodeRate
            );
        float opacity = seam.PersistUntilSnap
            ? MathHelper.Lerp(
                1.0f,
                UltRenderTuning.PersistentOpacity,
                MathHelper.Clamp(seam.Age / UltRenderTuning.PersistentOpacityFrames, 0f, 1f)
            )
            : (1f - progress * progress);

        Vector2 dir = seam.Angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float widthScale = seam.PersistUntilSnap
            ? MathHelper.Lerp(
                UltRenderTuning.PersistentWidthStart,
                UltRenderTuning.PersistentWidthEnd,
                Ult3DProjection.EaseOutCubic(
                    MathHelper.Clamp(seam.Age / UltRenderTuning.PersistentWidthFrames, 0f, 1f)
                )
            )
            : MathHelper.Lerp(1.0f, UltRenderTuning.SeamWidthEnd, progress);

        Vector2 start = seam.WorldCenter - dir * seam.HalfLength;
        Vector2 end = seam.WorldCenter + dir * seam.HalfLength;
        Vector2 halfPerp = perp * (seam.HalfWidth * widthScale);

        ApplySeamShaderParams(fx, seam, progress, sweep, flash, erode, opacity);

        PopulateSeamQuad(start, end, halfPerp);

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, seamQuadScratch, 0, 2);
        }
    }

    private static void PopulateSeamQuad(Vector2 start, Vector2 end, Vector2 halfPerp)
    {
        seamQuadScratch[0] = new ChrysosVertex2D(
            start - halfPerp,
            Color.White,
            new Vector3(0f, 0f, 1f)
        );
        seamQuadScratch[1] = new ChrysosVertex2D(
            end - halfPerp,
            Color.White,
            new Vector3(1f, 0f, 1f)
        );
        seamQuadScratch[2] = new ChrysosVertex2D(
            start + halfPerp,
            Color.White,
            new Vector3(0f, 1f, 1f)
        );
        seamQuadScratch[3] = new ChrysosVertex2D(
            end + halfPerp,
            Color.White,
            new Vector3(1f, 1f, 1f)
        );
    }

    private static void ApplySeamShaderParams(
        Effect fx,
        UltCleaveSeam3D seam,
        float progress,
        float sweep,
        float flash,
        float erode,
        float opacity
    )
    {
        fx.Parameters["uMode"]?.SetValue(1f);
        fx.Parameters["uSweep"]?.SetValue(sweep);
        fx.Parameters["uErode"]?.SetValue(erode);
        fx.Parameters["uTailErode"]?.SetValue(0f);
        fx.Parameters["uFlash"]?.SetValue(flash);
        fx.Parameters["uFlowPhase"]?.SetValue(0f);
        fx.Parameters["uColorShift"]
            ?.SetValue(
                seam.PersistUntilSnap
                    ? UltRenderTuning.PersistentColorShift
                    : UltRenderTuning.SeamColorShift * progress
            );
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uSeed"]?.SetValue(seam.Seed);
        fx.Parameters["uThick"]
            ?.SetValue(
                seam.PersistUntilSnap
                    ? UltRenderTuning.PersistentThickness
                    : UltRenderTuning.SeamThickness
            );
        fx.Parameters["uFrontGlow"]?.SetValue(UltRenderTuning.SeamFrontGlow);
        fx.Parameters["uRazorTailWiden"]?.SetValue(UltRenderTuning.SeamTailWiden);
        Vector3 seamHot = UltRenderTuning.SeamHot;
        fx.Parameters["uColHot"]?.SetValue(seamHot);
        fx.Parameters["uColBright"]
            ?.SetValue(UltRenderTuning.SeamBright * NihilityDomainSystem.FallbackRed);
        fx.Parameters["uColDeep"]
            ?.SetValue(UltRenderTuning.SeamDeep * NihilityDomainSystem.FallbackRed);
        fx.Parameters["uColDark"]
            ?.SetValue(UltRenderTuning.SeamDark * NihilityDomainSystem.FallbackRed);
        fx.Parameters["uColGlint"]?.SetValue(seamHot);
    }

    private static void DrawGleamFlashes(SpriteBatch sb, SlashedDreamUltimate ult)
    {
        if (ult.ActiveGleams.Count == 0)
            return;

        Texture2D? flareTex = TextureAssets.Extra[ExtrasID.SharpTears]?.Value;
        Texture2D? glowTex = TextureAssets.Extra[ExtrasID.ThePerfectGlow]?.Value;
        if (flareTex == null && glowTex == null)
            return;

        bool began = false;
        try
        {
            sb.Begin(
                SpriteSortMode.Deferred,
                ChrysosRenderState.PremultipliedAdditive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                WeepRenderScope.WorldTransform
            );
            began = true;
            for (int i = 0; i < ult.ActiveGleams.Count; i++)
            {
                UltGleamFlash3D g = ult.ActiveGleams[i];
                if (g.Alpha <= 0.002f)
                    continue;

                Vector2 screenPos = g.WorldPos - Main.screenPosition;
                float a = g.Alpha;
                float sc = g.Scale;

                if (glowTex != null)
                    DrawGleamGlow(sb, glowTex, screenPos, a, sc);
                if (flareTex != null)
                    DrawGleamFlare(sb, flareTex, screenPos, a, sc, g.AxisAngle);
            }
        }
        finally
        {
            if (began && !sb.IsDisposed)
                sb.End();
        }
    }

    private static void DrawGleamGlow(
        SpriteBatch sb,
        Texture2D glowTex,
        Vector2 screenPos,
        float a,
        float sc
    )
    {
        Vector2 glowOrigin = glowTex.Size() * 0.5f;
        sb.Draw(
            glowTex,
            screenPos,
            null,
            new Color(255, 30, 60, 0) * (0.85f * a),
            0f,
            glowOrigin,
            0.55f * a * sc,
            SpriteEffects.None,
            0f
        );
        sb.Draw(
            glowTex,
            screenPos,
            null,
            new Color(255, 240, 245, 0) * a,
            0f,
            glowOrigin,
            0.25f * a * sc,
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawGleamFlare(
        SpriteBatch sb,
        Texture2D flareTex,
        Vector2 screenPos,
        float a,
        float sc,
        float axisAngle
    )
    {
        Vector2 flareOrigin = flareTex.Size() * 0.5f;
        sb.Draw(
            flareTex,
            screenPos,
            null,
            Color.White * a,
            axisAngle,
            flareOrigin,
            new Vector2(1.85f, 0.35f) * a * sc,
            SpriteEffects.None,
            0f
        );
        sb.Draw(
            flareTex,
            screenPos,
            null,
            new Color(255, 60, 95, 0) * (0.85f * a),
            axisAngle + MathHelper.PiOver2,
            flareOrigin,
            new Vector2(0.95f, 0.25f) * a * sc,
            SpriteEffects.None,
            0f
        );
        sb.Draw(
            flareTex,
            screenPos,
            null,
            Color.White * (0.65f * a),
            axisAngle + MathHelper.PiOver4,
            flareOrigin,
            new Vector2(0.65f, 0.20f) * a * sc,
            SpriteEffects.None,
            0f
        );
    }
}
