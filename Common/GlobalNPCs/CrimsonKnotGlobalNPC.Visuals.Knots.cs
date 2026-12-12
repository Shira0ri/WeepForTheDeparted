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
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public static void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.gameMenu || Main.dedServ)
            return;

        var outerBatch = ChrysosSpriteBatchSnapshot.Capture(spriteBatch);
        bool startedBatch = !outerBatch.BeginCalled;
        if (startedBatch)
            BeginDefaultKnotBatch(spriteBatch);
        else
            RestoreLeakedWitherBatch(spriteBatch);

        try
        {
            var screenRect = new Rectangle(
                (int)screenPos.X - 100,
                (int)screenPos.Y - 100,
                Main.screenWidth + 200,
                Main.screenHeight + 200
            );
            int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
            for (int i = 0; i < Main.maxNPCs; i++)
                DrawIndicatorsForAnchor(
                    Main.npc[i],
                    spriteBatch,
                    screenPos,
                    screenRect,
                    crucibleDebuffType
                );
        }
        finally
        {
            if (startedBatch)
                spriteBatch.End();
        }
    }

    private static void BeginDefaultKnotBatch(SpriteBatch spriteBatch)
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

    private static void DrawIndicatorsForAnchor(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Rectangle screenRect,
        int crucibleDebuffType
    )
    {
        if (!npc.active)
            return;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (
            anchor == null
            || anchor.whoAmI != npc.whoAmI
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
        )
            return;

        bool hasMarionette = knotData.MarionetteTetherCount > 0;
        bool hasCrucible = knotData.CrucibleOverlapCount > 0 || anchor.HasBuff(crucibleDebuffType);
        bool hasWithered =
            knotData.WitheredRiverVisualFade > 0.02f || HasWitheredRiverDebuff(anchor);
        bool hasKnot = knotData.CrimsonKnotStacks > 0;
        if (!hasMarionette && !hasCrucible && !hasWithered && !hasKnot)
            return;

        NPC drawTarget = ResolveIndicatorDrawTarget(anchor, screenPos, screenRect);
        bool isBoss =
            drawTarget.boss
            || NPCID.Sets.ShouldBeCountedAsBoss[drawTarget.type]
            || drawTarget.realLife >= 0;
        if (!isBoss && !drawTarget.Hitbox.Intersects(screenRect))
            return;

        if (hasWithered)
            DrawWitheredRiverIndicator(drawTarget, spriteBatch, screenPos, knotData);
        if (hasMarionette)
            DrawMarionetteBindIndicator(
                drawTarget,
                spriteBatch,
                screenPos,
                knotData.MarionetteTetherCount
            );
        if (hasCrucible)
            DrawCrucibleBrandIndicator(drawTarget, spriteBatch, screenPos, knotData);
        if (hasKnot)
            DrawKnotDirect(drawTarget, spriteBatch, screenPos);
    }

    private static NPC ResolveIndicatorDrawTarget(
        NPC anchor,
        Vector2 screenPos,
        Rectangle screenRect
    )
    {
        if (
            (anchor.realLife >= 0 || anchor.aiStyle == NPCAIStyleID.Worm)
            && !anchor.Hitbox.Intersects(screenRect)
        )
            return FindBestVisibleSegment(anchor, screenPos) ?? anchor;
        return anchor;
    }

    public static void DrawKnotDirect(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (npc == null || !npc.active)
            return;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor == null || !anchor.active)
            return;

        var knotData = anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>();
        if (knotData == null || knotData.CrimsonKnotStacks <= 0)
            return;

        int stacks = knotData.CrimsonKnotStacks;
        string texturePath =
            stacks >= 6
                ? "WeepForTheDeparted/Content/Projectiles/CrimsonKnotRed"
                : "WeepForTheDeparted/Content/Projectiles/CrimsonKnotPurple";
        Texture2D knotTex = ModContent
            .Request<Texture2D>(texturePath, AssetRequestMode.ImmediateLoad)
            .Value;
        if (knotTex == null)
            return;

        Vector2 drawPos = ComputeKnotDrawPosition(npc, screenPos, out bool isBoss);
        float scale = ComputeKnotDrawScale(knotTex, knotData.PopTimer, isBoss);
        DrawKnotSprite(spriteBatch, knotTex, drawPos, scale);
        DrawKnotStackCount(spriteBatch, drawPos, stacks);
    }

    private static Vector2 ComputeKnotDrawPosition(NPC npc, Vector2 screenPos, out bool isBoss)
    {
        float floatOffset = (float)Math.Sin((Main.GameUpdateCount + npc.whoAmI * 17) * 0.06f) * 4f;
        float halfHeight = Math.Min(npc.height * 0.5f, 90f);
        Vector2 drawPos = npc.Center - new Vector2(0f, halfHeight + 36f + floatOffset) - screenPos;
        isBoss = npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0;
        if (isBoss)
        {
            drawPos.X = MathHelper.Clamp(drawPos.X, 40f, Main.screenWidth - 40f);
            drawPos.Y = MathHelper.Clamp(drawPos.Y, 48f, Main.screenHeight - 48f);
        }
        return drawPos;
    }

    private static float ComputeKnotDrawScale(Texture2D knotTex, int popTimer, bool isBoss)
    {
        float popScale = 1f;
        if (popTimer > 0)
            popScale += (float)Math.Sin((popTimer / (float)MaxPopTimer) * MathHelper.Pi) * 0.35f;
        float scale = (62f / knotTex.Width) * popScale;
        return isBoss ? scale * 1.2f : scale;
    }

    private static void DrawKnotSprite(
        SpriteBatch spriteBatch,
        Texture2D knotTex,
        Vector2 drawPos,
        float scale
    )
    {
        Effect? knotShader = ShaderLoader.CrimsonKnotShader;
        if (knotShader != null)
        {
            knotShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            knotShader.Parameters["uTexSize"]?.SetValue(new Vector2(knotTex.Width, knotTex.Height));
            knotShader.Parameters["uEdgeSharpness"]?.SetValue(0.40f);
            knotShader.Parameters["uSheenIntensity"]?.SetValue(0.20f);
        }

        using (
            WeepSpriteBatchScope.Begin(
                spriteBatch,
                knotShader != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                knotShader
            )
        )
        {
            spriteBatch.Draw(
                knotTex,
                drawPos,
                null,
                Color.White,
                0f,
                knotTex.Size() * 0.5f,
                scale,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawKnotStackCount(SpriteBatch spriteBatch, Vector2 drawPos, int stacks)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null)
            return;

        string stackStr = stacks.ToString(CultureInfo.InvariantCulture);
        Vector2 textDrawPos = drawPos + new Vector2(25f, 22f) - font.MeasureString(stackStr) * 0.5f;
        float progress = MathHelper.Clamp((stacks - 1f) / 8f, 0f, 1f);
        var numberColor = Color.Lerp(new Color(200, 115, 255), new Color(255, 30, 45), progress);
        Utils.DrawBorderStringFourWay(
            spriteBatch,
            font,
            stackStr,
            textDrawPos.X,
            textDrawPos.Y,
            numberColor,
            Color.Black,
            Vector2.Zero,
            1.0f
        );
    }
}
