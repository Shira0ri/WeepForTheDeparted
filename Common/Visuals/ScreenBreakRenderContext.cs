using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal readonly record struct ScreenBreakRenderContext(
    ScreenBreakEnvelope Envelope,
    int FacingDir,
    int AftermathAge,
    Vector4 SplitLine,
    Vector4 BreakWeights,
    Vector2 AudienceOrigin,
    float AudienceRadius,
    bool AudienceAllowsScreen
);
