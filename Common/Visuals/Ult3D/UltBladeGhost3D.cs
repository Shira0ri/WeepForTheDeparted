using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltBladeGhost3D
{
    public UltCoord3D Hilt3D;
    public UltCoord3D Tip3D;
    public UltCoord3D BroadsideNormal3D;
    public int DrawDirection;
    public int Age;
    public int MaxAge;
    public float Opacity;
}
