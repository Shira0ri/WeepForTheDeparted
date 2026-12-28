using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal readonly record struct DomainFieldPresentationState(
    bool IsActive,
    int SelectedCaster,
    bool IsPartial,
    byte Phase,
    byte Wave,
    float ActiveMaxRadius,
    Vector2 AudienceOrigin,
    float RevealRadius,
    float Progress,
    Vector2 WaveOrigin,
    float WaveRadius,
    float WaveProgress,
    float WaterlineWorldY,
    bool IsUltimateSilencingMusic = false
);
