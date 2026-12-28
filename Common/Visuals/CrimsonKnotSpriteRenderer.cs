using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class CrimsonKnotSpriteRenderer
{
    internal static void ResetWitherRenderer() => CrimsonKnotWitherRenderer.Reset();

    internal static void RestoreLeakedWitherBatch(SpriteBatch spriteBatch) =>
        CrimsonKnotWitherRenderer.RestoreLeakedBatch(spriteBatch);

    internal static void TryApplyWitherBodyShader(
        NPC npc,
        SpriteBatch spriteBatch,
        float witherFade,
        float witherFlash,
        float witherSeed
    ) =>
        CrimsonKnotWitherRenderer.TryApplyBodyShader(
            npc,
            spriteBatch,
            witherFade,
            witherFlash,
            witherSeed
        );

    internal static bool ShouldHandleWitherPostDraw(NPC? npc) =>
        CrimsonKnotWitherRenderer.ShouldHandlePostDraw(npc);

    internal static void EndWitherShaderBatch(SpriteBatch spriteBatch) =>
        CrimsonKnotWitherRenderer.EndShaderBatch(spriteBatch);

    internal static void DrawWitherBodyEmissive(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    ) => CrimsonKnotWitherRenderer.DrawBodyEmissive(npc, spriteBatch, screenPos, drawColor);

    internal static KnotVisualMode ResolveMode(bool presentedUltimate, bool isPrimary) =>
        KnotVisualPolicy.ResolveMode(presentedUltimate, isPrimary);

    internal static Vector2 ComputeUnclampedWorldPosition(Vector2 npcCenter, int npcHeight) =>
        KnotVisualPolicy.ComputeUnclampedWorldPosition(npcCenter, npcHeight);

    internal static void BeginDefaultKnotBatch(SpriteBatch spriteBatch)
    {
        CrimsonKnotWitherRenderer.ClearActiveFlag();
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
