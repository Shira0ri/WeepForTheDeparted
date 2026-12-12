using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct OctoboltClonePosePreset(
    int BodyFrameIndex,
    int LegFrameIndex,
    float FrontArmRot,
    Player.CompositeArmStretchAmount FrontArmStretch,
    float BackArmRot,
    Player.CompositeArmStretchAmount BackArmStretch,
    float LeanShear,
    float BodyTilt,
    float ScaleX,
    float ScaleY,
    float CrescentAngleOffset,
    float CrescentRadius
);
