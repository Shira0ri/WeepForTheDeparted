using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class PassingShoreAnomalyOverlays
{
    private const string NaughtTexturePath = "WeepForTheDeparted/Content/Items/Weapons/Naught";
    private const string SignatureCardTexturePath =
        "WeepForTheDeparted/Assets/Textures/AlongThePassingShoreCard";
    private const string ClaimPromptKey = "Mods.WeepForTheDeparted.PassingShoreAnomaly.PromptClaim";
    private const string ReclaimPromptKey =
        "Mods.WeepForTheDeparted.PassingShoreAnomaly.PromptReclaim";

    private static Asset<Texture2D>? cachedNaughtAsset;
    private static Asset<Texture2D>? cachedCardAsset;
    private static float rainPhase;
    private static float lastRainClock = float.NaN;

    internal static void Reset()
    {
        rainPhase = 0f;
        lastRainClock = float.NaN;
    }

    internal static void Unload()
    {
        cachedNaughtAsset = null;
        cachedCardAsset = null;
        Reset();
    }

    internal static float AdvanceRainPhase(float currentPhase, float dtSeconds, float pullIntensity)
    {
        if (!float.IsFinite(dtSeconds) || dtSeconds <= 0f)
            return float.IsFinite(currentPhase) ? currentPhase : 0f;

        float clampedDt = Math.Clamp(dtSeconds, 0f, 0.05f);
        float speedScale = MathHelper.Lerp(1f, 0.28f, Math.Clamp(pullIntensity, 0f, 1f));
        float basePhase = float.IsFinite(currentPhase) ? currentPhase : 0f;
        return (basePhase + clampedDt * speedScale) % 1000f;
    }

    internal static void DrawMapMarker(SpriteBatch spriteBatch, Vector2 screenPos, bool hovered)
    {
        if (
            Main.dedServ
            || spriteBatch is not { IsDisposed: false }
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
        )
            return;

        float pulse = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.2f);
        float radius = PassingShoreAnomalyTuning.MapMarkerOuterRadiusPx * (hovered ? 1.24f : 1f);
        Color auraColor = new Color(156, 86, 224, 110) * pulse;
        Color ringColor = hovered ? new Color(255, 134, 174, 245) : new Color(236, 224, 250, 235);
        Color diskColor = hovered ? new Color(255, 96, 136, 220) : new Color(192, 136, 246, 200);

        Weep2DPrimitives.DrawCircle(spriteBatch, screenPos, radius * 1.22f, auraColor, 2.2f, 20);
        Vector2 tiltDir = new Vector2(0.99f, -0.14f) * (radius * 1.85f);
        Weep2DPrimitives.DrawGlowLine(
            spriteBatch,
            screenPos - tiltDir,
            screenPos + tiltDir,
            Color.White * 0.92f,
            diskColor,
            1.4f,
            4.2f
        );
        spriteBatch.Draw(
            pixel,
            screenPos,
            new Rectangle(0, 0, 1, 1),
            new Color(10, 6, 18, 250),
            0f,
            new Vector2(0.5f),
            new Vector2(radius * 1.15f),
            SpriteEffects.None,
            0f
        );
        Weep2DPrimitives.DrawCircle(spriteBatch, screenPos, radius * 0.78f, ringColor, 1.6f, 20);
    }

    internal static void DrawLocalRainNeedles(
        SpriteBatch spriteBatch,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot,
        int rainCount
    )
    {
        float intensity = Math.Clamp(
            Math.Max(snapshot.ProximityBlend, snapshot.OpenEnvelope * 0.45f)
                * (1f - snapshot.DissolveProgress),
            0f,
            1f
        );
        if (intensity <= 0.02f || rainCount <= 0)
            return;

        int count = rainCount;
        float clock = Main.GlobalTimeWrappedHourly;
        if (!Main.gamePaused)
        {
            float dt = float.IsNaN(lastRainClock) ? 1f / 60f : clock - lastRainClock;
            if (dt < 0f)
                dt = 1f / 60f;
            rainPhase = AdvanceRainPhase(rainPhase, dt, snapshot.PullIntensity);
        }

        lastRainClock = clock;
        float time = rainPhase;
        float halfW = PassingShoreAnomalyTuning.RainAreaHalfWidthPx;
        float halfH = PassingShoreAnomalyTuning.RainAreaHalfHeightPx;

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        for (int i = 0; i < count; i++)
        {
            float h1 = Hash01(i * 17.31f + 3.1f);
            float h2 = Hash01(i * 29.17f + 11.7f);
            float phase = (time * MathHelper.Lerp(0.55f, 1.05f, h2) + h1) % 1f;
            float x = screenCenter.X + (h1 * 2f - 1f) * halfW - phase * 18f;
            float y = screenCenter.Y - halfH + phase * (halfH * 2f);
            float needleAlpha =
                intensity * MathF.Sin(phase * MathF.PI) * MathHelper.Lerp(0.24f, 0.56f, h2);
            var needleColor = Color.Lerp(
                new Color(196, 188, 224),
                new Color(236, 198, 220),
                h1 * 0.45f
            );
            float len = MathHelper.Lerp(12f, 24f, h2);
            Weep2DPrimitives.DrawLine(
                spriteBatch,
                new Vector2(x, y),
                new Vector2(x - 3f, y + len),
                needleColor * needleAlpha,
                1.25f
            );
        }
    }

    internal static void DrawEmergingRewards(
        SpriteBatch spriteBatch,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot,
        bool reducedFlash
    )
    {
        float p = Math.Clamp(snapshot.ItemEmergeProgress, 0f, 1f);
        float glowAlpha = p * (reducedFlash ? 0.55f : 0.90f);
        float riseY = MathHelper.Lerp(10f, -54f, p);

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        if (
            snapshot.ShowNaughtSilhouette
            && ResolveTexture(ref cachedNaughtAsset, NaughtTexturePath) is { } blade
        )
        {
            Vector2 bladePos = screenCenter + new Vector2(-12f, riseY);
            Vector2 origin = new(blade.Width * 0.5f, blade.Height * 0.5f);
            float rot = -MathHelper.PiOver4 + MathF.Sin(Main.GlobalTimeWrappedHourly * 2f) * 0.04f;
            spriteBatch.Draw(
                blade,
                bladePos,
                null,
                new Color(220, 170, 255) * (glowAlpha * 0.65f),
                rot,
                origin,
                1.14f,
                SpriteEffects.None,
                0f
            );
            spriteBatch.Draw(
                blade,
                bladePos,
                null,
                new Color(255, 236, 246) * glowAlpha,
                rot,
                origin,
                0.96f,
                SpriteEffects.None,
                0f
            );
        }

        if (snapshot.ShowSignatureGlint)
            DrawSignatureCardGlint(
                spriteBatch,
                screenCenter + new Vector2(22f, riseY + 8f),
                p,
                glowAlpha
            );
    }

    internal static void DrawDispersionShards(
        SpriteBatch spriteBatch,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot,
        bool reducedFlash
    )
    {
        float p = Math.Clamp(snapshot.DispersionProgress, 0f, 1f);
        float fade = (1f - p) * (1f - p) * (reducedFlash ? 0.65f : 1f);
        if (fade <= 0.01f)
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        const int shardCount = 18;
        for (int i = 0; i < shardCount; i++)
        {
            float seed = snapshot.DispersionSeed * 13.7f + i * 7.31f;
            float angle = MathHelper.TwoPi * i / shardCount + (Hash01(seed) - 0.5f) * 0.25f;
            float dist =
                MathHelper.Lerp(64f, 172f, Hash01(seed + 4.1f)) * (1f - MathF.Pow(1f - p, 2.2f));
            Vector2 dir = angle.ToRotationVector2();
            Vector2 head = screenCenter + dir * dist;
            Vector2 tail = head - dir * MathHelper.Lerp(18f, 4f, p);
            bool crimson = (i & 1) == 0;
            Color core = crimson ? new Color(255, 118, 152) : new Color(238, 232, 250);
            Color glow = crimson ? new Color(210, 44, 92) : new Color(162, 108, 232);
            Weep2DPrimitives.DrawGlowLine(
                spriteBatch,
                tail,
                head,
                core * fade,
                glow * (fade * 0.55f),
                1.6f,
                4.8f
            );
        }
    }

    internal static void DrawInteractPrompt(
        SpriteBatch spriteBatch,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot
    )
    {
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (font is null)
            return;

        string label = Language.GetTextValue(
            snapshot.IsReclaimMode ? ReclaimPromptKey : ClaimPromptKey
        );
        if (string.IsNullOrEmpty(label))
            return;

        float hoverBob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 3f;
        Vector2 size = font.MeasureString(label);
        Vector2 pos = new(
            screenCenter.X - size.X * 0.5f,
            screenCenter.Y
                - PassingShoreAnomalyTuning.AnomalyQuadHalfSizePx * 0.62f
                - size.Y
                + hoverBob
        );
        Color textColor = snapshot.IsCursorHovered
            ? PassingShoreAnomalyTuning.PromptHoverColor
            : PassingShoreAnomalyTuning.PromptColor;

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        Utils.DrawBorderStringFourWay(
            spriteBatch,
            font,
            label,
            pos.X,
            pos.Y,
            textColor,
            new Color(14, 8, 24, 220),
            Vector2.Zero,
            snapshot.IsCursorHovered ? 1.03f : 0.96f
        );
    }

    private static void DrawSignatureCardGlint(
        SpriteBatch spriteBatch,
        Vector2 cardPos,
        float emergeProgress,
        float glowAlpha
    )
    {
        if (ResolveTexture(ref cachedCardAsset, SignatureCardTexturePath) is { } card)
        {
            Vector2 origin = new(card.Width * 0.5f, card.Height * 0.5f);
            float scale = Math.Min(30f / Math.Max(1, card.Width), 40f / Math.Max(1, card.Height));
            spriteBatch.Draw(
                card,
                cardPos,
                null,
                new Color(255, 132, 184) * (glowAlpha * 0.85f),
                0.12f,
                origin,
                scale * 1.12f,
                SpriteEffects.None,
                0f
            );
        }

        float ray = MathHelper.Lerp(10f, 26f, emergeProgress);
        Color glintCore = new Color(255, 238, 248) * glowAlpha;
        Color glintAura = new Color(230, 84, 152) * (glowAlpha * 0.65f);
        Weep2DPrimitives.DrawGlowLine(
            spriteBatch,
            cardPos - new Vector2(ray, 0f),
            cardPos + new Vector2(ray, 0f),
            glintCore,
            glintAura,
            1.5f,
            5f
        );
        Weep2DPrimitives.DrawGlowLine(
            spriteBatch,
            cardPos - new Vector2(0f, ray * 1.3f),
            cardPos + new Vector2(0f, ray * 1.3f),
            glintCore,
            glintAura,
            1.5f,
            5f
        );
    }

    private static Texture2D? ResolveTexture(ref Asset<Texture2D>? slot, string path)
    {
        slot ??= ModContent.Request<Texture2D>(path);
        return slot is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    private static float Hash01(float value)
    {
        float s = MathF.Sin(value * 12.9898f) * 43758.5453f;
        return s - MathF.Floor(s);
    }
}
