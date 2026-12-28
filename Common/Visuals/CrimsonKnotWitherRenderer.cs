using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class CrimsonKnotWitherRenderer
{
    private static bool witherShaderActive;
    private static int witherShaderNpcIndex = -1;
    private static ChrysosSpriteBatchSnapshot? savedWitherBatch;
    private static EffectTechnique? savedWitherTechnique;

    internal static void ClearActiveFlag()
    {
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
    }

    internal static void Reset()
    {
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        savedWitherBatch = null;
        savedWitherTechnique = null;
    }

    internal static bool ShouldHandlePostDraw(NPC? npc) =>
        witherShaderActive && (npc == null || witherShaderNpcIndex == npc.whoAmI);

    internal static void RestoreLeakedBatch(SpriteBatch spriteBatch)
    {
        if (witherShaderActive)
            EndShaderBatch(spriteBatch);
    }

    internal static void TryApplyBodyShader(
        NPC npc,
        SpriteBatch spriteBatch,
        float witherFade,
        float witherFlash,
        float witherSeed
    )
    {
        Effect? shader = ShaderLoader.WitheredRiverShader;
        if (shader == null || npc.type <= NPCID.None || npc.type >= TextureAssets.Npc.Length)
            return;

        Texture2D tex = TextureAssets.Npc[npc.type].Value;
        if (tex == null || tex.Width <= 0 || tex.Height <= 0)
            return;

        ApplyBodyShader(npc, spriteBatch, shader, tex, witherFade, witherFlash, witherSeed);
    }

    private static void ApplyBodyShader(
        NPC npc,
        SpriteBatch spriteBatch,
        Effect shader,
        Texture2D tex,
        float witherFade,
        float witherFlash,
        float witherSeed
    )
    {
        if (shader.IsDisposed || spriteBatch.IsDisposed)
            return;

        Rectangle frame = npc.frame;
        if (frame.Width <= 0 || frame.Height <= 0)
            frame = tex.Bounds;

        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uTexelSize"]?.SetValue(new Vector2(1f / tex.Width, 1f / tex.Height));
        shader
            .Parameters["uUvRect"]
            ?.SetValue(
                new Vector4(
                    (frame.X + 0.5f) / tex.Width,
                    (frame.Y + 0.5f) / tex.Height,
                    (frame.X + frame.Width - 0.5f) / tex.Width,
                    (frame.Y + frame.Height - 0.5f) / tex.Height
                )
            );
        shader.Parameters["uFade"]?.SetValue(witherFade);
        shader.Parameters["uFlash"]?.SetValue(witherFlash);
        shader.Parameters["uSeed"]?.SetValue(witherSeed);

        var snapshot = ChrysosSpriteBatchSnapshot.Capture(spriteBatch);
        EffectTechnique? previousTechnique = shader.CurrentTechnique;
        bool batchRestarted = false;
        try
        {
            savedWitherBatch = snapshot;
            savedWitherTechnique = previousTechnique;
            if (snapshot.BeginCalled)
                spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                snapshot.BeginCalled
                    ? snapshot.TransformMatrix
                    : Main.GameViewMatrix.TransformationMatrix
            );
            batchRestarted = true;

            EffectTechnique? bodyTech = shader.Techniques["TechWitherBody"];
            if (bodyTech != null)
                shader.CurrentTechnique = bodyTech;
            shader.CurrentTechnique.Passes[0].Apply();

            witherShaderActive = true;
            witherShaderNpcIndex = npc.whoAmI;
        }
        catch
        {
            witherShaderActive = false;
            witherShaderNpcIndex = -1;
            savedWitherBatch = null;
            savedWitherTechnique = null;
            if (previousTechnique != null && !shader.IsDisposed)
                shader.CurrentTechnique = previousTechnique;
            if (batchRestarted && !spriteBatch.IsDisposed)
            {
                try
                {
                    spriteBatch.End();
                }
                catch (InvalidOperationException ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[CrimsonKnotWitherRenderer] Wither batch rollback End skipped: {ex.Message}"
                    );
                }
            }
            WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
            throw;
        }
    }

    internal static void EndShaderBatch(SpriteBatch spriteBatch)
    {
        if (!witherShaderActive)
            return;

        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        ChrysosSpriteBatchSnapshot? previous = savedWitherBatch;
        EffectTechnique? prevTech = savedWitherTechnique;
        savedWitherBatch = null;
        savedWitherTechnique = null;

        if (prevTech != null && ShaderLoader.WitheredRiverShader is { IsDisposed: false } shader)
            shader.CurrentTechnique = prevTech;

        if (!spriteBatch.IsDisposed)
        {
            try
            {
                spriteBatch.End();
            }
            catch (InvalidOperationException ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[CrimsonKnotWitherRenderer] Wither batch End skipped: {ex.Message}"
                );
            }
            if (previous is { BeginCalled: true } snapshot)
                WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
        }
    }

    internal static void DrawBodyEmissive(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        Effect? shader = ShaderLoader.WitheredRiverShader;
        if (
            shader is not { IsDisposed: false }
            || shader.Techniques["TechWitherBodyEmissive"] is not { } emissiveTech
            || npc.type <= NPCID.None
            || npc.type >= TextureAssets.Npc.Length
        )
            return;

        Texture2D tex = TextureAssets.Npc[npc.type].Value;
        if (tex is not { IsDisposed: false, Width: > 0, Height: > 0 })
            return;

        Rectangle frame = npc.frame;
        if (frame.Width <= 0 || frame.Height <= 0)
            frame = tex.Bounds;

        using var techniqueScope = new ChrysosEffectTechniqueScope(shader);
        shader.CurrentTechnique = emissiveTech;
        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Immediate,
            ChrysosRenderState.PremultipliedAdditive,
            Main.DefaultSamplerState,
            shader
        );
        if (!scope.IsValid)
            return;

        SpriteEffects effects =
            npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 drawPos = npc.Center - screenPos + new Vector2(0f, npc.gfxOffY);
        spriteBatch.Draw(
            tex,
            drawPos,
            frame,
            npc.GetAlpha(drawColor),
            npc.rotation,
            frame.Size() * 0.5f,
            npc.scale,
            effects,
            0f
        );
    }
}
