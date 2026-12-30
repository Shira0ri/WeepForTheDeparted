using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using WeepForTheDeparted.Common.UI.NihilityLedger;

namespace WeepForTheDeparted.Common.UI;

internal static class WeepModIconEffects
{
    internal static void DrawRainLayer(
        SpriteBatch sb,
        Rectangle bounds,
        ChrysosModIconContext ctx,
        bool foreground
    )
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        float speedScale = ctx.ReducedFlash ? 0.45f : 1f;
        float alphaScale = (ctx.IsEnabled ? 1f : 0.42f) * (foreground ? 0.92f : 0.60f);
        int count = foreground
            ? WeepModPanelTuning.IconFrontRainCount
            : WeepModPanelTuning.IconBackRainCount;
        int seedBase = foreground ? 41 : 0;
        int streakLen = foreground ? 4 : 3;
        float fallEnd = WeepModPanelTuning.IconRainFallFraction;
        float minX = foreground ? 5.5f : -1.0f;
        float spanX = (foreground ? 32.5f : 34.5f) - minX;
        float phaseOffset = foreground ? 0.37f : 0.09f;

        for (int i = 0; i < count; i++)
        {
            int seed = seedBase + i;
            float phase = PositiveMod((i * 0.618034f) + phaseOffset, 1f);
            float laneCenter = minX + (((i + 0.5f) / count) * spanX);
            float impactX = laneCenter + ((HashFloat(seed, 5.91f) - 0.5f) * 1.6f);
            float impactY =
                WeepModPanelTuning.IconWaterHorizonRow + 2f + (HashFloat(seed, 9.43f) * 8.5f);
            float speedMul = 0.88f + (HashFloat(seed, 13.17f) * 0.26f);
            bool crimsonTint = i % 3 == 1;

            float p = PositiveMod(
                (ctx.TimeSeconds * WeepModPanelTuning.IconRainCyclesPerSec * speedMul * speedScale)
                    + phase,
                1f
            );
            Color headBase = crimsonTint
                ? WeepModPanelTuning.RainCrimsonHeadColor
                : WeepModPanelTuning.RainHeadColor;

            if (p < fallEnd)
            {
                float u = p / fallEnd;
                float headY = MathHelper.Lerp(-2f, impactY, u);
                float headX = impactX + ((impactY - headY) * WeepModPanelTuning.IconRainSlant);
                int maxRow = (int)MathF.Floor(impactY);

                for (int k = 0; k < streakLen; k++)
                {
                    int sy = (int)MathF.Floor(headY) - k;
                    if (sy > maxRow)
                        continue;

                    int sx = (int)MathF.Floor(headX + (k * WeepModPanelTuning.IconRainSlant));
                    float fade = k switch
                    {
                        0 => 0.92f,
                        1 => 0.58f,
                        2 => 0.34f,
                        _ => 0.18f,
                    };
                    Color segColor =
                        (k == 0 ? headBase : WeepModPanelTuning.RainTailColor)
                        * (fade * alphaScale);
                    DrawArtCell(sb, pixel, bounds, sx, sy, segColor);
                }
            }
            else if (impactX is >= 2.5f and <= 36.5f)
            {
                float su = (p - fallEnd) / (1f - fallEnd);
                Point impactCell = new((int)MathF.Round(impactX), (int)MathF.Round(impactY));
                DrawWaterSplashRipple(sb, pixel, bounds, impactCell, su, alphaScale, crimsonTint);
            }
        }
    }

    internal static void DrawPetals(SpriteBatch sb, Rectangle bounds, ChrysosModIconContext ctx)
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        float speedScale = ctx.ReducedFlash ? 0.45f : 1f;
        float alphaScale = ctx.IsEnabled ? 0.88f : 0.40f;
        float t = ctx.TimeSeconds * speedScale;

        for (int i = 0; i < WeepModPanelTuning.IconPetalCount; i++)
        {
            float h = HashFloat(i + 17, 2.71f);
            float h2 = HashFloat(i + 23, 8.13f);
            float cy =
                2f + PositiveMod((t * WeepModPanelTuning.IconPetalSpeedCells) + (h * 24f), 23f);
            float sway = MathF.Sin((t * 1.8f) + (h2 * MathF.Tau)) * 2.2f;
            float cx = 2f + PositiveMod((h2 * 35f) - (t * 2.6f) + sway, 35f);
            Color petalCol =
                (
                    (i & 1) == 0
                        ? WeepModPanelTuning.PetalColor
                        : WeepModPanelTuning.PetalHighlightColor
                ) * alphaScale;
            DrawArtCell(sb, pixel, bounds, (int)MathF.Floor(cx), (int)MathF.Floor(cy), petalCol);
        }
    }

    internal static void DrawKatanaGlint(
        SpriteBatch sb,
        Rectangle cutout,
        ChrysosModIconContext ctx
    )
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null)
            return;

        float phase = PositiveMod(ctx.TimeSeconds, WeepModPanelTuning.KatanaGlintPeriodSec);
        if (phase > WeepModPanelTuning.KatanaGlintDurationSec)
            return;

        float u = phase / WeepModPanelTuning.KatanaGlintDurationSec;
        float env = MathF.Sin(u * MathF.PI) * ctx.HoverProgress;
        Color glintColor =
            NihilityLedgerTheme.HotWhite * (WeepModPanelTuning.KatanaGlintAlpha * env);
        int snap = WeepModPanelTuning.PixelSnapPx;
        int steps = Math.Max(1, cutout.Height / snap);
        float startX = MathHelper.Lerp(-cutout.Width * 0.35f, cutout.Width * 1.15f, u);

        for (int row = 0; row < steps; row++)
        {
            int py = cutout.Y + (row * snap);
            int px = cutout.X + SnapInt(startX - (row * snap * 0.55f), snap);
            if (px >= cutout.X && px + snap <= cutout.Right)
                sb.Draw(pixel, new Rectangle(px, py, snap * 2, snap), glintColor);
        }
    }

    private static void DrawWaterSplashRipple(
        SpriteBatch sb,
        Texture2D pixel,
        Rectangle bounds,
        Point impactCell,
        float splashProgress,
        float alphaScale,
        bool crimsonTint
    )
    {
        Color ringBase = crimsonTint
            ? WeepModPanelTuning.WaterRippleColor
            : WeepModPanelTuning.WaterRippleSoftColor;

        if (splashProgress < 0.28f)
        {
            DrawArtCell(
                sb,
                pixel,
                bounds,
                impactCell.X,
                impactCell.Y,
                ringBase * (0.85f * alphaScale)
            );
            DrawArtCell(
                sb,
                pixel,
                bounds,
                impactCell.X,
                impactCell.Y - 1,
                WeepModPanelTuning.RainHeadColor * (0.48f * alphaScale)
            );
            return;
        }

        int radius = splashProgress < 0.62f ? 1 : 2;
        float fade = (1f - splashProgress) * 1.15f * alphaScale;
        Color col = ringBase * Math.Clamp(fade, 0f, 0.85f);
        DrawArtCell(sb, pixel, bounds, impactCell.X - radius, impactCell.Y, col);
        DrawArtCell(sb, pixel, bounds, impactCell.X + radius, impactCell.Y, col);
    }

    private static void DrawArtCell(
        SpriteBatch sb,
        Texture2D pixel,
        Rectangle bounds,
        int cellX,
        int cellY,
        Color color
    )
    {
        const int grid = WeepModPanelTuning.IconArtGridSize;
        if (cellX < 2 || cellX >= grid - 2 || cellY < 2 || cellY >= grid - 2)
            return;

        int x0 = bounds.X + ((cellX * bounds.Width) / grid);
        int y0 = bounds.Y + ((cellY * bounds.Height) / grid);
        int x1 = bounds.X + (((cellX + 1) * bounds.Width) / grid);
        int y1 = bounds.Y + (((cellY + 1) * bounds.Height) / grid);
        sb.Draw(pixel, new Rectangle(x0, y0, Math.Max(1, x1 - x0), Math.Max(1, y1 - y0)), color);
    }

    private static int SnapInt(float value, int step) => (int)MathF.Floor(value / step) * step;

    private static float PositiveMod(float value, float modulus)
    {
        float r = value % modulus;
        return r < 0f ? r + modulus : r;
    }

    private static float HashFloat(int index, float seed)
    {
        float x = MathF.Sin((index * 12.9898f) + (seed * 78.233f)) * 43758.5453f;
        return x - MathF.Floor(x);
    }
}
