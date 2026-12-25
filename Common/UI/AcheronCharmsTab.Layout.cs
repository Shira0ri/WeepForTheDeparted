using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct TabLayout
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
            int safeW = Math.Max(0, bodyRect.Width);
            int safeH = Math.Max(0, bodyRect.Height);
            int socketH = Math.Clamp(SocketBarHeight, 0, safeH);
            SocketBar = new Rectangle(bodyRect.X, bodyRect.Y, safeW, socketH);

            int contentTop = Math.Min(bodyRect.Y + safeH, SocketBar.Bottom + SectionGap);
            int contentH = Math.Max(0, (bodyRect.Y + safeH) - contentTop);
            int availW = Math.Max(0, safeW - SectionGap);

            int inspectorW;
            if (availW >= 490)
            {
                inspectorW = Math.Clamp((int)(safeW * 0.36f), 230, 390);
                if (availW - inspectorW < 260)
                    inspectorW = Math.Max(180, safeW / 3);
            }
            else
            {
                inspectorW = (int)MathF.Round(availW * 0.38f);
            }

            inspectorW = Math.Clamp(inspectorW, 0, availW);
            int gridW = Math.Max(0, availW - inspectorW);
            GridPanel = new Rectangle(bodyRect.X, contentTop, gridW, contentH);
            int inspectorX = Math.Min(bodyRect.X + safeW, GridPanel.Right + SectionGap);
            InspectorPanel = new Rectangle(inspectorX, contentTop, inspectorW, contentH);

            GridViewport = new Rectangle(
                GridPanel.X + Math.Min(10, GridPanel.Width),
                GridPanel.Y + Math.Min(34, GridPanel.Height),
                Math.Max(0, GridPanel.Width - 20),
                Math.Max(0, GridPanel.Height - 44)
            );
            InspectorBody = new Rectangle(
                InspectorPanel.X + Math.Min(14, InspectorPanel.Width),
                InspectorPanel.Y + Math.Min(104, InspectorPanel.Height),
                Math.Max(0, InspectorPanel.Width - 28),
                Math.Max(0, InspectorPanel.Height - 144)
            );

            Columns = GridViewport.Width >= 420 ? 2 : 1;
            int totalColGap = (Columns - 1) * CardGap;
            CardWidth = Math.Max(0, (GridViewport.Width - totalColGap - 8) / Columns);
        }

        public Rectangle GetSocketRect(int slot)
        {
            int gap = 10;
            int availW = Math.Max(0, SocketBar.Width - gap * 2);
            int w = availW / 3;
            int x = SocketBar.X + slot * (w + gap);
            int width = slot == 2 ? Math.Max(0, SocketBar.Right - x) : w;
            return new Rectangle(x, SocketBar.Y, width, SocketBar.Height);
        }

        public Rectangle GetSocketClearRect(int slot)
        {
            Rectangle r = GetSocketRect(slot);
            if (r.Width < 26 || r.Height < 26)
                return Rectangle.Empty;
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
