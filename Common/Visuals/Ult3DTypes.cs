using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Combat-local 3D coordinate relative to the Ultimate cast anchor:
/// +F: Forward toward target (+facingDir), -F: Backward away from target.
/// +U: Up (-World Y), -U: Down (+World Y).
/// +Z: Foreground toward viewer/right, -Z: Background deep into screen/left.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct UltCoord3D
{
    public float F;
    public float U;
    public float Z;

    public UltCoord3D(float f, float u, float z)
    {
        F = f;
        U = u;
        Z = z;
    }

    public static UltCoord3D Zero => default;

    public static UltCoord3D operator +(UltCoord3D a, UltCoord3D b) =>
        new(a.F + b.F, a.U + b.U, a.Z + b.Z);

    public static UltCoord3D operator -(UltCoord3D a, UltCoord3D b) =>
        new(a.F - b.F, a.U - b.U, a.Z - b.Z);

    public static UltCoord3D operator *(UltCoord3D a, float s) => new(a.F * s, a.U * s, a.Z * s);

    public float Length() => MathF.Sqrt(F * F + U * U + Z * Z);

    public UltCoord3D SafeNormalize(UltCoord3D fallback)
    {
        float lenSq = F * F + U * U + Z * Z;
        if (lenSq <= 1e-6f)
            return fallback;

        float inv = 1f / MathF.Sqrt(lenSq);
        return new UltCoord3D(F * inv, U * inv, Z * inv);
    }

    public static UltCoord3D Lerp(UltCoord3D a, UltCoord3D b, float t) =>
        new(
            MathHelper.Lerp(a.F, b.F, t),
            MathHelper.Lerp(a.U, b.U, t),
            MathHelper.Lerp(a.Z, b.Z, t)
        );

    public static UltCoord3D Cross(UltCoord3D a, UltCoord3D b) =>
        new(a.U * b.Z - a.Z * b.U, a.Z * b.F - a.F * b.Z, a.F * b.U - a.U * b.F);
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
internal struct UltWaterRipple3D
{
    public UltCoord3D Center3D;
    public float MaxRadius;
    public int Age;
    public int MaxAge;
    public float Opacity;
    public bool DoubleRing;
}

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
