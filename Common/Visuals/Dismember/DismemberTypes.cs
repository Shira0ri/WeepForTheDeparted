using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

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

internal sealed class SeverShard
{
    public Vector2[] Polygon = [];
    public Vector2 CenterOfMass;
    public readonly List<sbyte> PlaneSigns = new();
    public readonly List<float> AngularRates = new();
}
