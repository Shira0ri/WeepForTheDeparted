using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltCleaveSeam3D
{
    public Vector2 WorldCenter;
    public float Angle;
    public float HalfLength;
    public float HalfWidth;
    public float Seed;
    public int Age;
    public int MaxAge;
    public bool PersistUntilSnap;
}
