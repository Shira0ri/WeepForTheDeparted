using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IDomainWaterReflectable
{
    int RenderOwnerSlot { get; }
    bool DrawWaterReflection(ref Color lightColor);
}
