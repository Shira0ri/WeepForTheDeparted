using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal readonly record struct SectorRayHit(
    Vector2 WorldPoint,
    float NormalizedDistance,
    float SignedAngleFrac,
    bool ReachedMaxRange
);
