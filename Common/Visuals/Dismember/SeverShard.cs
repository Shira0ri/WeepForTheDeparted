using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal sealed class SeverShard
{
    public Vector2[] Polygon = [];
    public Vector2 CenterOfMass;
    public readonly List<sbyte> PlaneSigns = new();
    public readonly List<float> AngularRates = new();
}
