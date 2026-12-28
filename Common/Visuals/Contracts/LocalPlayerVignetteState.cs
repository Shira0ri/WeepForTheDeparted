using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct LocalPlayerVignetteState(
    float OctoboltAlpha,
    float UltCameraIntensity
);
