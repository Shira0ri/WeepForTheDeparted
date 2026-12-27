using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltGleamFlash3D
{
    public Vector2 WorldPos;
    public float AxisAngle;
    public float Alpha;
    public float Scale;
}
