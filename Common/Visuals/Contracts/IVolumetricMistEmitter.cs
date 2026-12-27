using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IVolumetricMistEmitter
{
    bool TryGetVolumetricMistRegion(out Vector2 worldCenter, out float worldRadius);
}
