using System;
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
    public static bool TryGetWitheredRiverVisualState(
        NPC npc,
        out float fade,
        out float flash,
        out float seed
    )
    {
        fade = 0f;
        flash = 0f;
        seed = 0f;
        if (npc == null || !npc.active)
            return false;

        if (
            npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var selfData)
            && selfData.WitheredRiverVisualFade > 0.02f
        )
        {
            fade = selfData.WitheredRiverVisualFade;
            flash = selfData.WitheredRiverApplyFlash;
            seed = (npc.whoAmI * 0.618f) % 1f;
            return true;
        }

        NPC? anchor = ResolveKnotAnchor(npc);
        if (
            anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            && anchorData.WitheredRiverVisualFade > 0.02f
        )
        {
            fade = anchorData.WitheredRiverVisualFade;
            flash = anchorData.WitheredRiverApplyFlash;
            seed = (anchor.whoAmI * 0.618f) % 1f;
            return true;
        }

        return false;
    }

    public override bool PreDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        RestoreLeakedWitherBatch(spriteBatch);
        if (
            npc == null
            || !npc.active
            || npc.IsABestiaryIconDummy
            || !TryGetWitheredRiverVisualState(
                npc,
                out float witherFade,
                out float witherFlash,
                out float witherSeed
            )
        )
            return true;

        Effect? shader = ShaderLoader.WitheredRiverShader;
        if (shader == null || npc.type <= NPCID.None || npc.type >= TextureAssets.Npc.Length)
            return true;

        Texture2D tex = TextureAssets.Npc[npc.type].Value;
        if (tex == null || tex.Width <= 0 || tex.Height <= 0)
            return true;

        ApplyWitherBodyShader(npc, spriteBatch, shader, tex, witherFade, witherFlash, witherSeed);
        return true;
    }

    private static ChrysosSpriteBatchSnapshot? savedWitherBatch;
    private static EffectTechnique? savedWitherTechnique;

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
                    // Preserve the original exception when rollback End fails on a lost/disposed batch.
                    System.Diagnostics.Debug.WriteLine(
                        $"[CrimsonKnotGlobalNpc] Wither batch rollback End skipped: {ex.Message}"
                    );
                }
            }
            WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
            throw;
        }
    }

    public override void PostDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (!witherShaderActive || (npc != null && witherShaderNpcIndex != npc.whoAmI))
            return;

        EndWitherShaderBatch(spriteBatch);
        if (npc != null && npc.active && !npc.IsABestiaryIconDummy)
            DrawWitherBodyEmissive(npc, spriteBatch, screenPos, drawColor);
    }

    private static void DrawWitherBodyEmissive(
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

    private static void RestoreLeakedWitherBatch(SpriteBatch spriteBatch)
    {
        if (witherShaderActive)
        {
            EndWitherShaderBatch(spriteBatch);
        }
    }

    private static void EndWitherShaderBatch(SpriteBatch spriteBatch)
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
                    $"[CrimsonKnotGlobalNpc] Wither batch End skipped: {ex.Message}"
                );
            }
            if (previous is { BeginCalled: true } snapshot)
                WeepSpriteBatchScope.TryRestoreSnapshot(spriteBatch, in snapshot);
        }
    }

    private static NPC? FindClosestDamageableSegment(NPC? anchor, Vector2 origin)
    {
        if (anchor == null)
            return null;

        NPC? best = null;
        float bestDistSq = float.MaxValue;
        if (anchor.active && (!anchor.dontTakeDamage || anchor.type == NPCID.TargetDummy))
        {
            best = anchor;
            bestDistSq = Vector2.DistanceSquared(anchor.Center, origin);
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (
                !seg.active
                || seg.realLife != anchor.whoAmI
                || (seg.dontTakeDamage && seg.type != NPCID.TargetDummy)
            )
                continue;

            float dSq = Vector2.DistanceSquared(seg.Center, origin);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = seg;
            }
        }

        return best;
    }

    private static NPC FindBestVisibleSegment(NPC anchor, Vector2 screenPos)
    {
        var screenRect = new Rectangle(
            (int)screenPos.X,
            (int)screenPos.Y,
            Main.screenWidth,
            Main.screenHeight
        );
        Vector2 screenCenter =
            screenPos + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        NPC? best = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (
                n.active
                && (n.whoAmI == anchor.whoAmI || n.realLife == anchor.whoAmI)
                && n.Hitbox.Intersects(screenRect)
            )
            {
                float dSq = Vector2.DistanceSquared(n.Center, screenCenter);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = n;
                }
            }
        }

        return best ?? anchor;
    }

    private static NPC? FindBestDamageableSegment(NPC? anchor, Vector2 screenPos)
    {
        if (anchor == null)
            return null;

        NPC? visible = FindBestVisibleSegment(anchor, screenPos);
        if (
            visible != null
            && visible.active
            && (!visible.dontTakeDamage || visible.type == NPCID.TargetDummy)
        )
            return visible;

        if (anchor.active && (!anchor.dontTakeDamage || anchor.type == NPCID.TargetDummy))
            return anchor;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (
                seg.active
                && seg.realLife == anchor.whoAmI
                && (!seg.dontTakeDamage || seg.type == NPCID.TargetDummy)
            )
                return seg;
        }

        return null;
    }
}
