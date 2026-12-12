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

    public static readonly Color AcheronScarlet = new Color(238, 26, 56);
    public static readonly Color DeepBurgundy = new Color(108, 10, 26);
    public static readonly Color DarkShadow = new Color(38, 4, 10);

    public static readonly Color NihilityViolet = new Color(165, 35, 235);
    public static readonly Color VioletGlow = new Color(205, 75, 255);
    public static readonly Color HotWhite = new Color(255, 246, 242);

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
