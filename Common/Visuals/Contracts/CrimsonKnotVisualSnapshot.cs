using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct CrimsonKnotVisualSnapshot(
    int WhoAmI,
    Vector2 Center,
    int Width,
    int Height,
    bool IsBoss,
    int KnotStacks,
    KnotVisualMode KnotMode,
    int StackPulseTimer,
    int PrimaryFlashTimer,
    bool HasWitheredRiver,
    float WitheredRiverFade,
    float WitheredRiverFlash,
    int MarionetteTetherCount,
    bool HasCrucible,
    int CrucibleOverlapCount,
    float CrucibleDisplayedChargeRatio
);
