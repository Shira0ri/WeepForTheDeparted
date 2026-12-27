using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IDistortionEmitter
{
    bool TryGetDistortionRing(out Vector2 worldCenter, out float radius);
}
