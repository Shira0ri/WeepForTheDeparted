using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltAfterimage3D
{
    public UltCoord3D Pos3D;
    public float LeanShear;
    public float BodyTilt;
    public float WidthScale;
    public float SquashY;
    public Vector2 StretchDir2D;
    public float StretchAmount;
    public int DrawDirection;
    internal UltPlayerPose? Pose;
    public int Age;
    public int MaxAge;
    public float InitialAlpha;
    public bool StarkWhiteLead;
}
