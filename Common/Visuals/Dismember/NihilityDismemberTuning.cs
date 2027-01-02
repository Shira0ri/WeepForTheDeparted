using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

internal static class NihilityDismemberTuning
{
    internal const float ColdDesatMax = 0.35f;
    internal const float BodyShadeDrop = 0.15f;
    internal static readonly Vector3 CoreColor = new(1.85f, 1.62f, 1.30f);
    internal static readonly Vector3 RimColor = new(1.55f, 0.28f, 0.14f);

    internal const int RailBandDurationTicks = 21;
    internal const int RailBandSnapTicks = 4;
    internal const int RailBandFlashEndTicks = 6;
    internal const float RailBandSoftenCap = 0.50f;
}
