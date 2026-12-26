using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainStarSystem
{
    private static (Vector2 Position, float Strength, float Rotation) GetStarLensing(
        Vector2 position,
        float aspect
    )
    {
        Vector2 delta = position - BlackHoleCenter;
        delta.X *= aspect;
        float distance = delta.Length();
        Vector3 band = NihilityDomainVisualTuning.StarLensingBand;
        float radius = NihilityDomainVisualTuning.HorizonShape.X;
        float inner = radius + band.X;
        float peak = radius + band.Y;
        float outer = radius + band.Z;
        if (
            !float.IsFinite(aspect)
            || aspect <= 0f
            || position.Y >= HorizonY
            || distance <= inner
            || distance >= outer
            || distance <= 1e-6f
        )
            return (position, 0f, 0f);

        float riseSpan = peak - inner;
        float fallSpan = outer - peak;
        if (riseSpan <= 1e-6f || fallSpan <= 1e-6f)
            return (position, 0f, 0f);

        float rise = MathHelper.SmoothStep(0f, 1f, (distance - inner) / riseSpan);
        float fall = 1f - MathHelper.SmoothStep(0f, 1f, (distance - peak) / fallSpan);
        float strength = rise * fall;
        Vector2 direction = delta / distance;
        delta += direction * (NihilityDomainVisualTuning.StarLensingOffset * strength);
        Vector2 lensedPosition = BlackHoleCenter + new Vector2(delta.X / aspect, delta.Y);
        float rotation = MathF.Atan2(direction.Y, direction.X) + MathHelper.PiOver2;
        return (lensedPosition, strength, rotation);
    }

    private static void DrawLensedStar(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 screenSize,
        float size,
        Color color,
        (Vector2 Position, float Strength, float Rotation) lensing
    )
    {
        Vector2 position = lensing.Position * screenSize;
        DrawStarLensingGlow(sb, pixel, position, size, color, lensing.Strength, lensing.Rotation);
        DrawSingleStar(sb, pixel, position, size, color);
    }

    private static void DrawStarLensingGlow(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 position,
        float size,
        Color color,
        float strength,
        float rotation
    )
    {
        if (strength <= 0f)
            return;

        Vector3 streak = NihilityDomainVisualTuning.StarLensingStreak;
        Vector2 scale = new(
            size * (1f + streak.X * strength) / pixel.Width,
            size * streak.Y / pixel.Height
        );
        sb.Draw(
            pixel,
            position,
            null,
            color * (streak.Z * strength),
            rotation,
            new Vector2(pixel.Width, pixel.Height) * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }
}
