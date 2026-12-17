using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct SectorWedge(float CenterAngle, float HalfAngleRad);
