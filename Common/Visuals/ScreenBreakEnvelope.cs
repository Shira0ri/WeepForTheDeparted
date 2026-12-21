using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>An immutable view of the finisher's presentation at one instant.</summary>
internal readonly record struct ScreenBreakEnvelope(
    float Progress,
    Vector2 FocalWorld,
    bool Aftermath,
    bool Fast,
    bool SoftenFlashes
)
{
    internal static float CraterStart => ScreenBreakFinisherTuning.CraterStart;
    internal static float CrimsonStart => ScreenBreakFinisherTuning.CrimsonStart;
    internal bool UseGrabPass => !Aftermath && Progress < CrimsonStart;
    internal bool ShowCrater => !Aftermath && Progress >= CraterStart && Progress < CrimsonStart;
}
