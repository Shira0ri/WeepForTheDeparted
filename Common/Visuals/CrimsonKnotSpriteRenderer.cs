using System;
using System.Globalization;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class CrimsonKnotSpriteRenderer
{
    private static bool witherShaderActive;
    private static int witherShaderNpcIndex = -1;
    private static ChrysosSpriteBatchSnapshot? savedWitherBatch;
    private static EffectTechnique? savedWitherTechnique;

    internal static void ResetWitherRenderer()
    {
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        savedWitherBatch = null;
        savedWitherTechnique = null;
    }

    internal static void RestoreLeakedWitherBatch(SpriteBatch spriteBatch)
    {
        if (witherShaderActive)
            EndWitherShaderBatch(spriteBatch);
    }

    internal static void TryApplyWitherBodyShader(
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

        ApplyWitherBodyShader(npc, spriteBatch, shader, tex, witherFade, witherFlash, witherSeed);
    }

    internal static bool ShouldHandleWitherPostDraw(NPC? npc) =>
        witherShaderActive && (npc == null || witherShaderNpcIndex == npc.whoAmI);

    internal static void EndWitherShaderBatch(SpriteBatch spriteBatch)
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
                    $"[CrimsonKnotSpriteRenderer] Wither batch End skipped: {ex.Message}"
                );
            }
            if (previous is { BeginCalled: true } snapshot)
                WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
        }
    }

    internal static void DrawWitherBodyEmissive(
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

    internal static KnotVisualMode ResolveMode(bool presentedUltimate, bool isPrimary) =>
        KnotVisualPolicy.ResolveMode(presentedUltimate, isPrimary);

    internal static Vector2 ComputeUnclampedWorldPosition(Vector2 npcCenter, int npcHeight) =>
        KnotVisualPolicy.ComputeUnclampedWorldPosition(npcCenter, npcHeight);

    internal static void BeginDefaultKnotBatch(SpriteBatch spriteBatch)
    {
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }

    internal static Rectangle BuildKnotScreenRect(Vector2 screenPos) =>
        new(
            (int)screenPos.X - CrimsonKnotVisualTuning.ScreenRectPadding,
            (int)screenPos.Y - CrimsonKnotVisualTuning.ScreenRectPadding,
            Main.screenWidth + CrimsonKnotVisualTuning.ScreenRectPadding * 2,
            Main.screenHeight + CrimsonKnotVisualTuning.ScreenRectPadding * 2
        );

    internal static Vector2 ComputeKnotDrawPosition(
        Vector2 npcCenter,
        int npcHeight,
        bool isBoss,
        Vector2 screenPos
    )
    {
        Vector2 drawPos =
            KnotVisualPolicy.ComputeUnclampedWorldPosition(npcCenter, npcHeight) - screenPos;
        if (isBoss)
            drawPos = KnotVisualPolicy.ClampBossDrawPosition(
                drawPos,
                Main.screenWidth,
                Main.screenHeight
            );
        return drawPos;
    }

    internal static void AdvanceVisualFeedback(
        bool presentedUltimate,
        bool isPresentedPrimary,
        int stacks,
        ulong now,
        ref bool initialized,
        ref ulong lastTick,
        ref KnotVisualMode state,
        ref int visualStacks,
        ref int primaryFlashTimer,
        ref int stackPulseTimer
    )
    {
        if (initialized && lastTick == now)
            return;

        KnotVisualMode mode = KnotVisualPolicy.ResolveMode(presentedUltimate, isPresentedPrimary);
        int elapsed = (int)Math.Min(now - lastTick, int.MaxValue);
        lastTick = now;
        if (!initialized)
        {
            initialized = true;
            state = mode;
            visualStacks = stacks;
            return;
        }

        primaryFlashTimer = KnotVisualPolicy.AdvancePrimaryFlash(
            primaryFlashTimer,
            elapsed,
            presentedUltimate
        );
        stackPulseTimer = Math.Max(0, stackPulseTimer - elapsed);
        if (KnotVisualPolicy.ShouldFlashPrimaryTransition(state, mode, presentedUltimate))
            primaryFlashTimer = CrimsonKnotVisualTuning.PrimaryFlashTicks;
        if (visualStacks != stacks)
            stackPulseTimer = CrimsonKnotVisualTuning.StackPulseTicks;
        state = mode;
        visualStacks = stacks;
    }

    internal static void DrawAnchorIndicatorsAndKnot(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        CrimsonKnotIndicatorRenderer.DrawIndicators(spriteBatch, screenPos, in snapshot);
        if (snapshot.KnotStacks > 0)
            DrawKnot(spriteBatch, screenPos, in snapshot);
    }

    internal static void DrawKnot(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        if (snapshot.KnotStacks <= 0)
            return;

        string texturePath = KnotVisualPolicy.GetTexturePath(snapshot.KnotMode);
        Asset<Texture2D> knotAsset = ModContent.Request<Texture2D>(
            texturePath,
            AssetRequestMode.AsyncLoad
        );
        if (!knotAsset.IsLoaded)
            return;

        Texture2D knotTex = knotAsset.Value;
        Vector2 drawPos = ComputeKnotDrawPosition(
            snapshot.Center,
            snapshot.Height,
            snapshot.IsBoss,
            screenPos
        );
        float scale = ComputeKnotDrawScale(knotTex, snapshot.IsBoss);
        float pulse = KnotVisualPolicy.Pulse(
            snapshot.StackPulseTimer,
            CrimsonKnotVisualTuning.StackPulseTicks
        );
        float flash = KnotVisualPolicy.Pulse(
            snapshot.PrimaryFlashTimer,
            CrimsonKnotVisualTuning.PrimaryFlashTicks
        );
        DrawKnotSprite(spriteBatch, knotTex, drawPos, scale, pulse, flash, snapshot.KnotMode);
        DrawKnotStackCount(spriteBatch, drawPos, snapshot.KnotStacks, snapshot.KnotMode, pulse);
    }

    private static void ApplyWitherBodyShader(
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
                        $"[CrimsonKnotSpriteRenderer] Wither batch rollback End skipped: {ex.Message}"
                    );
                }
            }
            WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
            throw;
        }
    }

    private static float ComputeKnotDrawScale(Texture2D knotTex, bool isBoss)
    {
        float scale = CrimsonKnotVisualTuning.DisplaySize / knotTex.Width;
        return isBoss ? scale * CrimsonKnotVisualTuning.BossScale : scale;
    }

    private static void DrawKnotSprite(
        SpriteBatch spriteBatch,
        Texture2D knotTex,
        Vector2 drawPos,
        float scale,
        float pulse,
        float flash,
        KnotVisualMode mode
    )
    {
        Effect? knotShader = ShaderLoader.CrimsonKnotShader;
        if (knotShader != null)
            ShaderLoader.ConfigureCrimsonKnotShader(
                knotShader,
                pulse,
                flash,
                KnotVisualPolicy.GlowColor(mode)
            );

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            knotShader != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            knotShader
        );
        if (!scope.IsValid)
            return;

        spriteBatch.Draw(
            knotTex,
            drawPos,
            null,
            Color.White * CrimsonKnotVisualTuning.SpriteOpacity,
            0f,
            knotTex.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawKnotStackCount(
        SpriteBatch spriteBatch,
        Vector2 drawPos,
        int stacks,
        KnotVisualMode mode,
        float pulse
    )
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null)
            return;

        string stackStr = stacks.ToString(CultureInfo.InvariantCulture);
        Vector2 textDrawPos =
            drawPos
            + CrimsonKnotVisualTuning.StackCountOffset
            - font.MeasureString(stackStr) * 0.5f;
        Color glowColor =
            KnotVisualPolicy.GlowColor(mode)
            * MathHelper.Clamp(CrimsonKnotVisualTuning.StackGlowBaseAlpha + pulse, 0f, 1f);
        Utils.DrawBorderStringFourWay(
            spriteBatch,
            font,
            stackStr,
            textDrawPos.X,
            textDrawPos.Y,
            Color.White,
            glowColor,
            Vector2.Zero,
            1.0f
        );
    }
}
