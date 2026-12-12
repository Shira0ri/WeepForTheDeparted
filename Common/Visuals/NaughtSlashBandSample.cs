using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly struct NaughtSlashBandSample
{
    public readonly Vector2 Center;
    public readonly float Width;

    public NaughtSlashBandSample(Vector2 center, float width)
    {
        Center = center;
        Width = width;
    }
}
