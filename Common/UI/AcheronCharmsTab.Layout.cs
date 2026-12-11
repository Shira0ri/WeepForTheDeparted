using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    [StructLayout(LayoutKind.Auto)]
    private readonly struct TabLayout
    {
        public readonly Rectangle SocketBar;
        public readonly Rectangle GridPanel;
        public readonly Rectangle GridViewport;
        public readonly Rectangle InspectorPanel;
        public readonly Rectangle InspectorBody;
        public readonly int Columns;
        public readonly int CardWidth;

        public TabLayout(Rectangle bodyRect)
        {
            SocketBar = new Rectangle(bodyRect.X, bodyRect.Y, bodyRect.Width, SocketBarHeight);

            int contentTop = SocketBar.Bottom + SectionGap;
            int contentH = Math.Max(140, bodyRect.Bottom - contentTop);
            int inspectorW = Math.Clamp((int)(bodyRect.Width * 0.36f), 230, 390);
            if (bodyRect.Width - inspectorW - SectionGap < 260)
                inspectorW = Math.Max(180, bodyRect.Width / 3);

            int gridW = Math.Max(220, bodyRect.Width - inspectorW - SectionGap);
            GridPanel = new Rectangle(bodyRect.X, contentTop, gridW, contentH);
            InspectorPanel = new Rectangle(
                GridPanel.Right + SectionGap,
                contentTop,
                bodyRect.Right - (GridPanel.Right + SectionGap),
                contentH
            );

            GridViewport = new Rectangle(
                GridPanel.X + 10,
                GridPanel.Y + 34,
                Math.Max(60, GridPanel.Width - 20),
                Math.Max(60, GridPanel.Height - 44)
            );
            InspectorBody = new Rectangle(
                InspectorPanel.X + 14,
                InspectorPanel.Y + 104,
                Math.Max(60, InspectorPanel.Width - 28),
                Math.Max(40, InspectorPanel.Height - 144)
            );

            Columns = GridViewport.Width >= 420 ? 2 : 1;
            int totalColGap = (Columns - 1) * CardGap;
            CardWidth = Math.Max(120, (GridViewport.Width - totalColGap - 8) / Columns);
        }

        public Rectangle GetSocketRect(int slot)
        {
            int gap = 10;
            int w = (SocketBar.Width - gap * 2) / 3;
            int x = SocketBar.X + slot * (w + gap);
            int width = slot == 2 ? SocketBar.Right - x : w;
            return new Rectangle(x, SocketBar.Y, width, SocketBar.Height);
        }

        public Rectangle GetSocketClearRect(int slot)
        {
            Rectangle r = GetSocketRect(slot);
            return new Rectangle(r.Right - 26, r.Y + 6, 20, 20);
        }

        public Rectangle GetCardRect(int index, float scrollY)
        {
            int col = index % Columns;
            int row = index / Columns;
            int x = GridViewport.X + col * (CardWidth + CardGap);
            int y = GridViewport.Y + row * (CardHeight + CardGap) - (int)MathF.Round(scrollY);
            return new Rectangle(x, y, CardWidth, CardHeight);
        }

        public int ComputeGridContentHeight(int itemCount)
        {
            if (itemCount <= 0)
                return 0;
            int rows = (itemCount + Columns - 1) / Columns;
            return rows * CardHeight + Math.Max(0, rows - 1) * CardGap;
        }
    }
}
