using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal sealed class SeverShard
{
    public Vector2[] Polygon = [];
    public Vector2 CenterOfMass;
    public readonly List<sbyte> PlaneSigns = new();
    public readonly List<float> AngularRates = new();
}
