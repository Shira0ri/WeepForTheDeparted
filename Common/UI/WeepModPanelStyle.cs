using System;
using System.Globalization;
using System.Text;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.UI;

internal static class WeepModPanelStyle
{
    private static Asset<Texture2D>? _iconBackdrop;
    private static Asset<Texture2D>? _iconWater;
    private static Asset<Texture2D>? _iconNaught;
    private static Asset<Texture2D>? _iconFrame;

    internal static void Load(Mod mod)
    {
        if (Main.dedServ)
            return;

        _iconBackdrop = mod.Assets.Request<Texture2D>(WeepModPanelTuning.IconBackdropPath);
        _iconWater = mod.Assets.Request<Texture2D>(WeepModPanelTuning.IconWaterPath);
        _iconNaught = mod.Assets.Request<Texture2D>(WeepModPanelTuning.IconNaughtPath);
        _iconFrame = mod.Assets.Request<Texture2D>(WeepModPanelTuning.IconFramePath);
    }

    internal static void Unload()
    {
        _iconBackdrop = null;
        _iconWater = null;
        _iconNaught = null;
        _iconFrame = null;
    }

    internal static ChrysosModPanelDescriptor BuildDescriptor() =>
        new()
        {
            ModName = WeepModPanelTuning.ModName,
            DrawIcon = DrawIcon,
            DrawBackground = DrawBackground,
            DrawOverlay = DrawOverlay,
            FormatTitle = FormatTitle,
            GetStatePillStyle = ComputeStatePillStyle,
        };

    internal static Rectangle ComputeIconCutoutRect(Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return Rectangle.Empty;

        float ratio =
            (float)WeepModPanelTuning.IconFrameBorderPx / WeepModPanelTuning.IconExportSize;
        int insetX = bounds.Width >= 6 ? Math.Max(1, (int)MathF.Round(bounds.Width * ratio)) : 0;
        int insetY = bounds.Height >= 6 ? Math.Max(1, (int)MathF.Round(bounds.Height * ratio)) : 0;
        int w = Math.Max(0, bounds.Width - (insetX * 2));
        int h = Math.Max(0, bounds.Height - (insetY * 2));
        return new Rectangle(bounds.X + insetX, bounds.Y + insetY, w, h);
    }

    internal static int ComputeNaughtFrameIndex(
        float timeSeconds,
        bool isEnabled,
        bool reducedFlash
    )
    {
        if (!float.IsFinite(timeSeconds))
            return 0;

        float fps;
        if (!isEnabled)
            fps = WeepModPanelTuning.NaughtDisabledFps;
        else if (reducedFlash)
            fps = WeepModPanelTuning.NaughtReducedFlashFps;
        else
            fps = WeepModPanelTuning.NaughtFrameFps;
        int frame = (int)MathF.Floor(MathF.Max(0f, timeSeconds) * fps);
        int count = WeepModPanelTuning.NaughtFrameCount;
        return ((frame % count) + count) % count;
    }

    internal static string FormatTitle(ChrysosModTitleContext ctx)
    {
        if (string.IsNullOrEmpty(ctx.OriginalText))
            return string.Empty;

        // Quantize to ~15 Hz so UIText.SetText skips redundant layout recalculations.
        float quantizedTime = MathF.Floor(ctx.TimeSeconds * 15f) / 15f;
        float speed = ctx.ReducedFlash
            ? WeepModPanelTuning.TitleWaveSpeedReduced
            : WeepModPanelTuning.TitleWaveSpeed;
        float amplitude = ctx.ReducedFlash ? WeepModPanelTuning.TitleReducedAmplitude : 1f;
        float hoverBoost = Math.Clamp(ctx.HoverProgress, 0f, 1f);

        var sb = new StringBuilder(ctx.OriginalText.Length * 14);
        int visibleIndex = 0;
        int i = 0;
        while (i < ctx.OriginalText.Length)
        {
            char ch = ctx.OriginalText[i];
            if (ch == '[')
            {
                int tagEnd = ctx.OriginalText.IndexOf(']', i + 1);
                if (tagEnd > i)
                {
                    sb.Append(ctx.OriginalText, i, tagEnd - i + 1);
                    i = tagEnd + 1;
                    continue;
                }

                sb.Append(ch);
                i++;
                continue;
            }

            if (char.IsWhiteSpace(ch) || ch == ']')
            {
                sb.Append(ch);
                i++;
                continue;
            }

            float wave =
                0.5f
                + (
                    0.5f
                    * MathF.Sin(
                        (quantizedTime * speed)
                            - (visibleIndex * WeepModPanelTuning.TitleWavePhasePerChar)
                    )
                );
            visibleIndex++;
            float t = Math.Clamp(0.5f + ((wave - 0.5f) * amplitude), 0f, 1f);
            Color col = EvaluateTitleColor(t, hoverBoost, ctx.IsEnabled);
            sb.Append("[c/");
            sb.Append(col.R.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append(col.G.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append(col.B.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append(':');
            sb.Append(ch);
            sb.Append(']');
            i++;
        }

        return sb.ToString();
    }

    internal static ChrysosModStatePillStyle ComputeStatePillStyle(bool isEnabled, bool isHovered)
    {
        if (isEnabled)
        {
            return new ChrysosModStatePillStyle(
                isHovered
                    ? WeepModPanelTuning.EnabledPillBgHover
                    : WeepModPanelTuning.EnabledPillBg,
                isHovered
                    ? NihilityLedgerTheme.AcheronScarlet
                    : WeepModPanelTuning.EnabledPillBorder,
                isHovered
                    ? WeepModPanelTuning.EnabledPillTextHover
                    : WeepModPanelTuning.EnabledPillText
            );
        }

        return new ChrysosModStatePillStyle(
            isHovered ? WeepModPanelTuning.DisabledPillBgHover : WeepModPanelTuning.DisabledPillBg,
            WeepModPanelTuning.DisabledPillBorder,
            isHovered
                ? WeepModPanelTuning.DisabledPillTextHover
                : WeepModPanelTuning.DisabledPillText
        );
    }

    private static Color EvaluateTitleColor(float waveT, float hoverBoost, bool isEnabled)
    {
        Color active =
            waveT < 0.5f
                ? Color.Lerp(
                    NihilityLedgerTheme.AcheronScarlet,
                    NihilityLedgerTheme.HotWhite,
                    waveT * 2f
                )
                : Color.Lerp(
                    NihilityLedgerTheme.HotWhite,
                    NihilityLedgerTheme.NihilityViolet,
                    (waveT - 0.5f) * 2f
                );

        if (hoverBoost > 0f)
            active = Color.Lerp(active, NihilityLedgerTheme.HotWhite, hoverBoost * 0.22f);

        return isEnabled
            ? active
            : Color.Lerp(WeepModPanelTuning.TitleDisabledColor, active, 0.25f);
    }

    private static void DrawIcon(SpriteBatch sb, ChrysosModIconContext ctx)
    {
        Rectangle bounds = ctx.Bounds;
        if (
            Main.dedServ
            || sb is not { IsDisposed: false }
            || bounds.Width <= 0
            || bounds.Height <= 0
        )
            return;

        Rectangle cutout = ComputeIconCutoutRect(bounds);
        Effect? shader = ShaderLoader.ModPanelShader;

        using (var scissor = ChrysosUiScissorScope.Begin(sb, cutout, SamplerState.PointClamp))
        {
            if (scissor.IsActive)
                DrawIconInterior(sb, bounds, cutout, ctx, shader);
        }

        Texture2D? frame = TryGetTex(_iconFrame);
        if (frame is not null)
        {
            Color frameTint = ctx.IsEnabled
                ? Color.Lerp(Color.White, new Color(255, 224, 212), ctx.HoverProgress * 0.35f)
                : new Color(175, 162, 168);
            DrawWithPointClamp(sb, null, batch => batch.Draw(frame, bounds, frameTint));
        }
    }

    private static void DrawIconInterior(
        SpriteBatch sb,
        Rectangle bounds,
        Rectangle cutout,
        ChrysosModIconContext ctx,
        Effect? shader
    )
    {
        Texture2D? backdrop = TryGetTex(_iconBackdrop);
        if (backdrop is not null)
            DrawSingularityLayer(sb, backdrop, bounds, ctx, shader, mode: 0f);

        Texture2D? water = TryGetTex(_iconWater);
        if (water is not null)
            DrawSingularityLayer(sb, water, bounds, ctx, shader, mode: 1f);

        DrawIconRainAndPetals(sb, cutout, ctx);

        Texture2D? naught = TryGetTex(_iconNaught);
        if (naught is not null)
        {
            int frameIdx = ComputeNaughtFrameIndex(
                ctx.TimeSeconds,
                ctx.IsEnabled,
                ctx.ReducedFlash
            );
            int frameH = Math.Max(1, naught.Height / WeepModPanelTuning.NaughtFrameCount);
            Rectangle src = new(0, frameIdx * frameH, naught.Width, frameH);
            Color naughtTint = ctx.IsEnabled ? Color.White : new Color(170, 158, 166);
            sb.Draw(naught, bounds, src, naughtTint);
        }

        if (
            !ctx.ReducedFlash
            && ctx.IsEnabled
            && ctx.HoverProgress > WeepModPanelTuning.KatanaGlintMinHover
        )
        {
            DrawKatanaGlint(sb, cutout, ctx);
        }
    }

    private static void DrawSingularityLayer(
        SpriteBatch sb,
        Texture2D texture,
        Rectangle bounds,
        ChrysosModIconContext ctx,
        Effect? shader,
        float mode
    )
    {
        Color fallbackTint = ctx.IsEnabled ? Color.White : new Color(168, 154, 162);
        if (shader is null || shader.IsDisposed || shader.Techniques["IconSingularity"] is null)
        {
            sb.Draw(texture, bounds, fallbackTint);
            return;
        }

        shader.CurrentTechnique = shader.Techniques["IconSingularity"];
        ShaderLoader.ConfigureModIconSingularity(
            shader,
            ctx.TimeSeconds,
            ctx.HoverProgress,
            ctx.IsEnabled,
            ctx.ReducedFlash,
            new Vector2(bounds.Width, bounds.Height),
            mode,
            NihilityLedgerTheme.AcheronScarlet.ToVector3(),
            NihilityLedgerTheme.NihilityViolet.ToVector3()
        );

        // Shader ApplyEnabledGrade already handles disabled dimming/desaturation.
        DrawWithPointClamp(sb, shader, batch => batch.Draw(texture, bounds, Color.White));
    }

    private static void DrawIconRainAndPetals(
        SpriteBatch sb,
        Rectangle cutout,
        ChrysosModIconContext ctx
    )
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null || cutout.Width <= 0 || cutout.Height <= 0)
            return;

        float speedScale = ctx.ReducedFlash ? 0.4f : 1f;
        float alphaScale = ctx.IsEnabled ? 1f : 0.45f;
        Color rainColor = WeepModPanelTuning.RainColor * alphaScale;
        int snap = WeepModPanelTuning.PixelSnapPx;

        for (int i = 0; i < WeepModPanelTuning.IconRainCount; i++)
        {
            float h = HashFloat(i, 1.37f);
            float h2 = HashFloat(i, 5.91f);
            float cycle =
                (ctx.TimeSeconds * WeepModPanelTuning.IconRainSpeed * speedScale) + (h * 120f);
            float yOff = PositiveMod(cycle, cutout.Height + 16f) - 8f;
            float xOff = PositiveMod((h2 * cutout.Width) - (yOff * 0.30f), cutout.Width);
            int px = cutout.X + SnapInt(xOff, snap);
            int py = cutout.Y + SnapInt(yOff, snap);
            sb.Draw(pixel, new Rectangle(px, py, snap, snap * 3), rainColor);
        }

        Color petalColor = WeepModPanelTuning.PetalColor * alphaScale;
        for (int i = 0; i < WeepModPanelTuning.IconPetalCount; i++)
        {
            float h = HashFloat(i + 17, 2.71f);
            float h2 = HashFloat(i + 23, 8.13f);
            float t = ctx.TimeSeconds * speedScale;
            float yOff = PositiveMod(
                (t * WeepModPanelTuning.IconPetalSpeed) + (h * 90f),
                cutout.Height
            );
            float sway = MathF.Sin((t * 1.6f) + (h2 * MathF.Tau)) * 4f;
            float xOff = PositiveMod((h2 * cutout.Width) - (t * 4.5f) + sway, cutout.Width);
            int px = cutout.X + SnapInt(xOff, snap);
            int py = cutout.Y + SnapInt(yOff, snap);
            sb.Draw(pixel, new Rectangle(px, py, snap, snap), petalColor);
        }
    }

    private static void DrawKatanaGlint(SpriteBatch sb, Rectangle cutout, ChrysosModIconContext ctx)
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

    private static void DrawBackground(SpriteBatch sb, ChrysosModPanelContext ctx)
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        Rectangle outer = ctx.OuterBounds;
        if (pixel is null || outer.Width <= 0 || outer.Height <= 0)
            return;

        Effect? shader = ShaderLoader.ModPanelShader;
        if (shader is null || shader.IsDisposed || shader.Techniques["PanelVoid"] is null)
        {
            Color fallbackBg = ctx.IsEnabled
                ? Color.Lerp(
                    NihilityLedgerTheme.VoidBg,
                    NihilityLedgerTheme.DeepBurgundy,
                    0.18f + (0.22f * ctx.HoverProgress)
                )
                : new Color(22, 18, 22, 232);
            sb.Draw(pixel, outer, null, fallbackBg);
            return;
        }

        shader.CurrentTechnique = shader.Techniques["PanelVoid"];
        ShaderLoader.ConfigureModPanelVoid(
            shader,
            ctx.TimeSeconds,
            ctx.HoverProgress,
            ctx.IsEnabled,
            ctx.ReducedFlash,
            new Vector2(outer.Width, outer.Height),
            NihilityLedgerTheme.VoidBg.ToVector3(),
            NihilityLedgerTheme.AcheronScarlet.ToVector3(),
            NihilityLedgerTheme.NihilityViolet.ToVector3(),
            NihilityLedgerTheme.LacquerGold.ToVector3()
        );

        // MagicPixel is 1x1024: always pass null source rect so TEXCOORD0 spans [0..1]x[0..1].
        DrawWithPointClamp(sb, shader, batch => batch.Draw(pixel, outer, null, Color.White));
    }

    private static void DrawWithPointClamp(
        SpriteBatch sb,
        Effect? shader,
        Action<SpriteBatch> drawAction
    )
    {
        var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
        if (snap.BeginCalled)
            sb.End();

        bool begun = false;
        try
        {
            sb.Begin(
                shader is not null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                snap.RasterizerState ?? RasterizerState.CullNone,
                shader,
                snap.TransformMatrix
            );
            begun = true;
            drawAction(sb);
        }
        finally
        {
            if (begun)
                sb.End();
            snap.Restore(sb);
        }
    }

    private static void DrawOverlay(SpriteBatch sb, ChrysosModPanelContext ctx)
    {
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        Rectangle outer = ctx.OuterBounds;
        if (pixel is null || outer.Width <= 0 || outer.Height <= 0)
            return;

        Color border = ctx.IsEnabled
            ? Color.Lerp(
                WeepModPanelTuning.IdleBorder,
                WeepModPanelTuning.HoverBorder,
                ctx.HoverProgress
            )
            : WeepModPanelTuning.DisabledBorder;

        const int bw = 2;
        sb.Draw(pixel, new Rectangle(outer.X, outer.Y, outer.Width, bw), border);
        sb.Draw(pixel, new Rectangle(outer.X, outer.Bottom - bw, outer.Width, bw), border);
        sb.Draw(pixel, new Rectangle(outer.X, outer.Y, bw, outer.Height), border);
        sb.Draw(pixel, new Rectangle(outer.Right - bw, outer.Y, bw, outer.Height), border);

        Color corner = ctx.IsEnabled
            ? Color.Lerp(
                WeepModPanelTuning.CornerAccentIdle,
                WeepModPanelTuning.CornerAccentHover,
                ctx.HoverProgress * 0.55f
            )
            : WeepModPanelTuning.DisabledBorder;
        const int cLen = 6;
        sb.Draw(pixel, new Rectangle(outer.X, outer.Y, cLen, bw), corner);
        sb.Draw(pixel, new Rectangle(outer.X, outer.Y, bw, cLen), corner);
        sb.Draw(pixel, new Rectangle(outer.Right - cLen, outer.Y, cLen, bw), corner);
        sb.Draw(pixel, new Rectangle(outer.Right - bw, outer.Y, bw, cLen), corner);
        sb.Draw(pixel, new Rectangle(outer.X, outer.Bottom - bw, cLen, bw), corner);
        sb.Draw(pixel, new Rectangle(outer.X, outer.Bottom - cLen, bw, cLen), corner);
        sb.Draw(pixel, new Rectangle(outer.Right - cLen, outer.Bottom - bw, cLen, bw), corner);
        sb.Draw(pixel, new Rectangle(outer.Right - bw, outer.Bottom - cLen, bw, cLen), corner);

        int divX = ctx.InnerBounds.X + 5 + ctx.ModIconAdjust;
        int divY = ctx.InnerBounds.Y + 30;
        int divW = Math.Max(0, ctx.InnerBounds.Right - divX - 6);
        if (!ctx.IsCompact && divW > 0 && divY < outer.Bottom - bw)
        {
            Color divColor = ctx.IsEnabled
                ? WeepModPanelTuning.DividerColor
                : WeepModPanelTuning.DisabledDividerColor;
            sb.Draw(pixel, new Rectangle(divX, divY, divW, 2), divColor);
        }
    }

    private static Texture2D? TryGetTex(Asset<Texture2D>? asset) =>
        asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;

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
