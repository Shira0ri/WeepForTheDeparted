using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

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
        if (!(lenSq > 1e-6f) || !float.IsFinite(lenSq))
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
