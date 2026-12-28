using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace WeepForTheDeparted.Common.UI.NihilityLedger;

public static class NihilityLedgerTheme
{
    public static readonly Color VoidBg = new Color(13, 11, 14, 240);
    public static readonly Color LacquerBlack = new Color(22, 14, 18);
    public static readonly Color LacquerBorder = new Color(55, 18, 28);
    public static readonly Color LacquerGold = new Color(218, 172, 82);

    public static readonly Color PaperWhite = new Color(242, 236, 228);
    public static readonly Color TextDim = new Color(158, 134, 124);
    public static readonly Color TextDisabled = new Color(96, 78, 74);

    public static readonly Color AcheronScarlet = WeepPalette.AcheronScarlet;
    public static readonly Color DeepBurgundy = new Color(108, 10, 26);
    public static readonly Color DarkShadow = new Color(38, 4, 10);

    public static readonly Color NihilityViolet = WeepPalette.NihilityViolet;
    public static readonly Color VioletGlow = new Color(205, 75, 255);
    public static readonly Color HotWhite = WeepPalette.HotWhite;

    public static readonly Color CosmicSurface = new Color(12, 15, 29);
    public static readonly Color CosmicSurfaceAlt = new Color(18, 22, 41);
    public static readonly Color CosmicSurfaceHover = new Color(26, 31, 56);
    public static readonly Color CosmicGold = new Color(235, 209, 150);
    public static readonly Color CosmicCrimson = new Color(255, 92, 114);
    public static readonly Color CosmicTextDim = new Color(172, 180, 206);
    public static readonly Color CosmicTextMuted = new Color(112, 120, 148);

    public static void DrawBeveledBox(
        SpriteBatch sb,
        Rectangle rect,
        Color bg,
        Color border,
        float borderWidth = 2f
    )
    {
        ArgumentNullException.ThrowIfNull(sb);
        Texture2D? pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;

        sb.Draw(pixel, rect, bg);

        int bw = (int)Math.Max(1, borderWidth);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, bw), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - bw, rect.Width, bw), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, bw, rect.Height), border);
        sb.Draw(pixel, new Rectangle(rect.Right - bw, rect.Y, bw, rect.Height), border);
    }
}
