using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainStarSystem
{
    private static Texture2D? starGlow;

    internal static void DisposeGlow()
    {
        Texture2D? texture = starGlow;
        starGlow = null;
        if (Main.dedServ || texture is null)
            return;
        Main.QueueMainThreadAction(() =>
        {
            if (!texture.IsDisposed)
                texture.Dispose();
        });
    }

    public static void Draw(
        SpriteBatch sb,
        Vector2 screenSize,
        float domainOpacity,
        Vector2? rippleCenter = null,
        float rippleRadius = 0f,
        bool rippleActive = false,
        (Vector2 Center, float Radius)? audience = null,
        float horizonY = HorizonY,
        bool drawSky = true,
        bool drawReflections = true
    )
    {
        if (
            Main.dedServ
            || domainOpacity <= 0.01f
            || (!drawSky && !drawReflections)
            || screenSize.X <= 0f
            || screenSize.Y <= 0f
        )
            return;

        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            return;

        if (!initialized)
            EnsureInitialized();

        Texture2D pixel = GetStarGlow(gd);

        DrawStars(
            sb,
            pixel,
            screenSize,
            domainOpacity,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience,
            horizonY,
            drawSky,
            drawReflections
        );
    }

    private static void DrawStars(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 screenSize,
        float domainOpacity,
        Vector2? rippleCenter,
        float rippleRadius,
        bool rippleActive,
        (Vector2 Center, float Radius)? audience,
        float horizonY,
        bool drawSky,
        bool drawReflections
    )
    {
        float horizonOffset = horizonY - HorizonY;
        float horizonScreenY = horizonY * screenSize.Y;
        float aspect = screenSize.X / screenSize.Y;
        Vector2 rCenter = rippleCenter ?? new Vector2(0.5f, 0.5f);

        foreach (DomainStar star in stars)
        {
            var lensing = GetStarLensing(star.Position, aspect);
            Vector2 shiftedSource = new(star.Position.X, star.Position.Y + horizonOffset);
            Vector2 shiftedRendered = new(lensing.Position.X, lensing.Position.Y + horizonOffset);
            if (
                !TryGetVisibleStarAlpha(
                    star,
                    shiftedSource,
                    shiftedRendered,
                    aspect,
                    audience,
                    rippleActive,
                    rCenter,
                    rippleRadius,
                    domainOpacity,
                    out float alpha
                )
            )
                continue;

            Color col = star.StarColor * alpha;
            float size = star.BaseSize;

            if (drawSky)
                DrawVisibleSkyStar(
                    sb,
                    pixel,
                    screenSize,
                    size,
                    col,
                    shiftedRendered,
                    lensing,
                    horizonY
                );

            // 2. Draw Reflection on the Water Surface below horizon line
            if (drawReflections)
                DrawReflection(
                    sb,
                    pixel,
                    screenSize,
                    horizonScreenY,
                    aspect,
                    audience,
                    shiftedRendered.X * screenSize.X,
                    shiftedRendered.Y * screenSize.Y,
                    size,
                    col,
                    lensing.Strength,
                    -lensing.Rotation
                );
        }
    }

    private static void DrawVisibleSkyStar(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 screenSize,
        float size,
        Color col,
        Vector2 position,
        (Vector2 Position, float Strength, float Rotation) lensing,
        float horizonY
    )
    {
        if (
            position.Y < horizonY
            && !ScreenBreakFinisherSystem.IsPointInDomainTear(position * screenSize, screenSize)
        )
            DrawLensedStar(
                sb,
                pixel,
                screenSize,
                size,
                col,
                (position, lensing.Strength, lensing.Rotation)
            );
    }

    private static bool TryGetVisibleStarAlpha(
        DomainStar star,
        Vector2 sourcePosition,
        Vector2 renderedPosition,
        float aspect,
        (Vector2 Center, float Radius)? audience,
        bool rippleActive,
        Vector2 rCenter,
        float rippleRadius,
        float domainOpacity,
        out float alpha
    )
    {
        alpha = 0f;
        if (
            !WithinAudience(sourcePosition, aspect, audience)
            || !WithinAudience(renderedPosition, aspect, audience)
        )
            return false;

        // Skip stars inside the black hole event horizon
        Vector2 delta = star.Position - BlackHoleCenter;
        delta.X *= aspect;
        if (delta.Length() < NihilityDomainVisualTuning.HorizonShape.X - 0.005f)
            return false;

        float starRippleMul = 1f;
        if (rippleActive)
        {
            Vector2 rDelta = sourcePosition - rCenter;
            rDelta.X *= aspect;
            Vector2 renderedDelta = renderedPosition - rCenter;
            renderedDelta.X *= aspect;
            // Lensing cannot reveal a star before either source or displayed position.
            float starDist = Math.Max(rDelta.Length(), renderedDelta.Length());

            // If wave hasn't reached this star yet, skip drawing it
            if (starDist > rippleRadius + 0.03f)
                return false;

            // Smooth fade-in near wave crest
            float edge = rippleRadius - starDist;
            if (edge < 0.06f)
            {
                starRippleMul = MathHelper.Clamp((edge + 0.03f) / 0.09f, 0f, 1f);
            }
        }

        float twinkle = (float)Math.Sin(star.TwinklePhase) * 0.32f + 0.68f;
        alpha = star.Brightness * twinkle * domainOpacity * starRippleMul;
        return !(alpha <= 0.01f);
    }

    private static void DrawReflection(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 screenSize,
        float horizonScreenY,
        float aspect,
        (Vector2 Center, float Radius)? audience,
        float screenX,
        float screenY,
        float size,
        Color col,
        float lensingStrength,
        float lensingRotation
    )
    {
        if (screenY < horizonScreenY)
        {
            float depth = horizonScreenY - screenY;
            float refY = horizonScreenY + depth * 0.90f;
            if (refY > screenSize.Y + size * DomainStarTuning.BloomScale)
                return;
            float ripple =
                (float)Math.Sin(depth * 0.08f - Main.timeForVisualEffects * 0.06f) * 0.015f * depth;
            float refX = screenX + ripple;

            Color refCol = col * 0.42f;
            if (
                WithinAudience(new Vector2(refX, refY) / screenSize, aspect, audience)
                && !ScreenBreakFinisherSystem.IsPointInDomainTear(
                    new Vector2(refX, refY),
                    screenSize
                )
            )
            {
                DrawStarLensingGlow(
                    sb,
                    pixel,
                    new Vector2(refX, refY),
                    size * 0.85f,
                    refCol,
                    lensingStrength,
                    lensingRotation
                );
                DrawSingleStar(sb, pixel, new Vector2(refX, refY), size * 0.85f, refCol);
            }
        }
    }

    private static bool WithinAudience(
        Vector2 uv,
        float aspect,
        (Vector2 Center, float Radius)? mask
    )
    {
        if (!mask.HasValue)
            return true;

        Vector2 offset = uv - mask.Value.Center;
        offset.X *= aspect;
        return offset.LengthSquared() <= mask.Value.Radius * mask.Value.Radius;
    }

    private static void DrawSingleStar(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 pos,
        float size,
        Color col
    )
    {
        DrawStarLayer(
            sb,
            pixel,
            pos,
            size * DomainStarTuning.BloomScale,
            col * DomainStarTuning.BloomOpacity
        );
        DrawStarLayer(
            sb,
            pixel,
            pos,
            size * DomainStarTuning.HaloScale,
            col * DomainStarTuning.HaloOpacity
        );
        DrawStarLayer(sb, pixel, pos, size, ComputeStarCoreColor(col));
    }

    internal static Color ComputeStarCoreColor(Color col) => Color.White * (col.A / 255f);

    private static void DrawStarLayer(
        SpriteBatch sb,
        Texture2D texture,
        Vector2 position,
        float size,
        Color color
    )
    {
        sb.Draw(
            texture,
            position,
            null,
            color,
            0f,
            new Vector2(texture.Width, texture.Height) * 0.5f,
            size / texture.Width,
            SpriteEffects.None,
            0f
        );
    }

    private static Texture2D GetStarGlow(GraphicsDevice gd)
    {
        if (starGlow is { IsDisposed: false })
            return starGlow;
        int size = DomainStarTuning.GlowTextureSize;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float dy = (y + 0.5f) / size - 0.5f;
                float m = Math.Max(
                    0f,
                    1f - MathF.Sqrt(dx * dx + dy * dy) * DomainStarTuning.GlowRadiusScale
                );
                pixels[y * size + x] = Color.White * (m * m * m);
            }
        }
        starGlow = new Texture2D(gd, size, size);
        starGlow.SetData(pixels);
        return starGlow;
    }
}
