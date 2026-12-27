using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltSlashRibbon3D
{
    public UltCoord3D Center3D;
    public UltCoord3D AxisU3D;
    public UltCoord3D AxisV3D;
    public float StartAngle;
    public float EndAngle;
    public float RadiusStart;
    public float RadiusEnd;
    public float WidthStart;
    public float WidthEnd;
    public float ZBiasEnd;
    public float Thick;
    public float Seed;
    public int Age;
    public int MaxAge;
    public int SweepFrames;
    public float Opacity;
    public float RazorWiden;
    public bool IsPreemptive;
    public bool IsResurge;
    public float DepthDimBias;
}
