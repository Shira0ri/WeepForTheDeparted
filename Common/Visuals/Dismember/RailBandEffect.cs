using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct RailBandEffect(
    bool Active,
    Vector2 OriginOffsetFromPivot,
    Vector2 AimDir,
    float HalfWidthPx,
    float PointBlankPx,
    int Age,
    int Duration,
    bool InDomain
);
