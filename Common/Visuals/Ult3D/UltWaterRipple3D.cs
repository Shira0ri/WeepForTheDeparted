using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

[StructLayout(LayoutKind.Auto)]
internal struct UltWaterRipple3D
{
    public UltCoord3D Center3D;
    public float MaxRadius;
    public int Age;
    public int MaxAge;
    public float Opacity;
}
