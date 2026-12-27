using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal readonly record struct UltPlayerPose(
    int Direction,
    float GravDir,
    Rectangle BodyFrame,
    Rectangle LegFrame,
    Player.CompositeArmData FrontArm,
    Player.CompositeArmData BackArm
);
