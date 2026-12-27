using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepVisualHost
{
    internal const float FallbackDomainMaxRadius = 2800f;

    internal static IWeepKnotVisualHost? Knots { get; private set; }
    internal static IWeepDomainVisualHost? Domain { get; private set; }

    internal static float DefaultDomainMaxRadius =>
        Domain?.DefaultDomainMaxRadius ?? FallbackDomainMaxRadius;

    internal static bool TryGetNpcGeneration(NPC npc, out uint generation)
    {
        if (Knots is { } knots)
            return knots.TryGetNpcGeneration(npc, out generation);
        generation = 0u;
        return false;
    }

    internal static DomainFieldPresentationState SelectDomainFieldOrDefault() =>
        Domain?.SelectDomainField()
        ?? new DomainFieldPresentationState(
            IsActive: false,
            SelectedCaster: -1,
            IsPartial: false,
            Phase: 0,
            Wave: 0,
            ActiveMaxRadius: DefaultDomainMaxRadius,
            AudienceOrigin: Vector2.Zero,
            RevealRadius: 0f,
            Progress: 0f,
            WaveOrigin: Vector2.Zero,
            WaveRadius: 0f,
            WaveProgress: 0f,
            WaterlineWorldY: 0f
        );

    internal static void RegisterKnots(IWeepKnotVisualHost host) => Knots = host;

    internal static void ClearKnots() => Knots = null;

    internal static void RegisterDomain(IWeepDomainVisualHost host) => Domain = host;

    internal static void ClearDomain() => Domain = null;

    internal static void ClearAll()
    {
        ClearKnots();
        ClearDomain();
    }
}
