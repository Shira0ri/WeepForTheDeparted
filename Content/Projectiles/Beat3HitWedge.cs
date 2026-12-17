using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Content.Projectiles;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct Beat3HitWedge(float CenterAngle, float HalfAngleRad);
