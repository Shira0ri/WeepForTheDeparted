using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal static class PassingShorePresentation
{
    internal readonly record struct VisualSnapshot(
        bool IsVisible,
        bool ShowMapMarker,
        Vector2 WorldAnchor,
        float ProximityBlend,
        float OpenEnvelope,
        float DissolveProgress,
        float SwellScale,
        float PullIntensity,
        float FlareIntensity,
        float ItemEmergeProgress,
        bool ShowPrompt,
        bool IsReclaimMode,
        bool IsCursorHovered,
        bool ShowNaughtSilhouette,
        bool ShowSignatureGlint,
        float LensingRadiusPx,
        float LensingStrength,
        int DispersionSeed,
        float DispersionProgress
    );

    private static VisualSnapshot current;

    internal static ref readonly VisualSnapshot Current => ref current;

    internal static void Publish(in VisualSnapshot snapshot) => current = snapshot;

    internal static void Clear() => current = default;
}
