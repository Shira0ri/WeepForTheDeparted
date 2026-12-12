using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal struct UltWaterRipple3D
{
    public UltCoord3D Center3D;
    public float MaxRadius;
    public int Age;
    public int MaxAge;
    public float Opacity;
    public bool DoubleRing;
}
