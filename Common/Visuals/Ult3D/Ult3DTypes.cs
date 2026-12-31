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

[StructLayout(LayoutKind.Auto)]
internal struct UltGleamFlash3D
{
    public Vector2 WorldPos;
    public float AxisAngle;
    public float Alpha;
    public float Scale;
}

internal readonly record struct UltPlayerPose(
    int Direction,
    float GravDir,
    Rectangle BodyFrame,
    Rectangle LegFrame,
    Player.CompositeArmData FrontArm,
    Player.CompositeArmData BackArm
);

[StructLayout(LayoutKind.Auto)]
internal struct UltWaterRipple3D
{
    public UltCoord3D Center3D;
    public float MaxRadius;
    public int Age;
    public int MaxAge;
    public float Opacity;
}
