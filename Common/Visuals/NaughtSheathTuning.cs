using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtSheathTuning
{
    internal const string TexturePath = "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath";

    // In NaughtSheath.png (180x180): tsuba / guard center at (45, 138).
    internal static readonly Vector2 Origin = new(45f, 138f);
    internal const float HipOffsetY = 25f;
    internal const float HipOffsetXRight = 8f;
    internal const float HipOffsetXLeft = 12f;
    internal const float RotationDegrees = 191.5f;
    internal const float DrawScale = 0.42f;
    internal const float AuraScaleMultiplier = 1.05f;
    internal static readonly Color AuraColor = new(175, 45, 240, 0);
    internal const float AuraAlpha = 0.30f;
}
