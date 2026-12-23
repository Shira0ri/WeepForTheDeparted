using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

[StructLayout(LayoutKind.Auto)]
internal struct SeverPlane
{
    public Vector2 AnchorLocal;
    public Vector2 UnitNormal;
    public int SpawnTick;
    public int HoldTicks;
    public int Duration;
    public float Scale;
    public float SeamIntensity;
    public bool IsMiniCut;

    public readonly float EffectiveScale => Scale > 0f ? Scale : 1f;
}
