using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainStarSystem
{
    public static void Draw(
        SpriteBatch sb,
        Vector2 screenSize,
        float domainOpacity,
        Vector2? rippleCenter = null,
        float rippleRadius = 0f,
        bool rippleActive = false,
        (Vector2 Center, float Radius)? audience = null,
        float purpleResonance = 0f,
        Vector2? resWaveCenter = null,
        float resWaveRadius = 0f,
        bool resWaveActive = false
    )
    {
        if (Main.dedServ || domainOpacity <= 0.01f)
            return;

        if (!initialized)
            EnsureInitialized();

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;

        DrawStars(
            sb,
            pixel,
            screenSize,
            domainOpacity,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience,
            purpleResonance,
            resWaveCenter,
            resWaveRadius,
            resWaveActive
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
        float purpleResonance,
        Vector2? resWaveCenter,
        float resWaveRadius,
        bool resWaveActive
    )
    {
        float horizonScreenY = HorizonY * screenSize.Y;
        float aspect = screenSize.X / screenSize.Y;
        Vector2 rCenter = rippleCenter ?? new Vector2(0.5f, 0.5f);
        Vector2 resCenter = resWaveCenter ?? new Vector2(0.5f, 0.5f);
        float resZeroFade = resWaveActive ? MathHelper.Clamp(resWaveRadius / 0.08f, 0f, 1f) : 1f;
        var purpleStarTint = new Color(212, 162, 255);

        foreach (DomainStar star in stars)
        {
            var lensing = GetStarLensing(star.Position, aspect);
            float screenX = lensing.Position.X * screenSize.X;
            float screenY = lensing.Position.Y * screenSize.Y;
            if (
                !TryGetVisibleStarAlpha(
                    star,
                    lensing.Position,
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

            // 1. Draw Star Core & Glow in the Sky
            DrawLensedStar(sb, pixel, screenSize, size, col, lensing);

            // 2. Draw Reflection on the Water Surface below horizon line
            DrawReflection(
                sb,
                pixel,
                screenSize,
                horizonScreenY,
                aspect,
                audience,
                screenX,
                screenY,
                size,
                col,
                purpleResonance,
                resWaveActive,
                resCenter,
                resWaveRadius,
                resZeroFade,
                purpleStarTint * alpha,
                lensing.Strength,
                -lensing.Rotation
            );
        }
    }

    private static bool TryGetVisibleStarAlpha(
        DomainStar star,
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
            !WithinAudience(star.Position, aspect, audience)
            || !WithinAudience(renderedPosition, aspect, audience)
        )
            return false;

        // Skip stars inside the black hole event horizon (0.32 normalized radius)
        Vector2 delta = star.Position - BlackHoleCenter;
        delta.X *= aspect;
        if (delta.Length() < 0.325f)
            return false;

        float starRippleMul = 1f;
        if (rippleActive)
        {
            Vector2 rDelta = star.Position - rCenter;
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

    private static Color GetStarTint(
        Color baseCol,
        Vector2 reflectionUv,
        float aspect,
        float purpleResonance,
        bool resWaveActive,
        Vector2 resCenter,
        float resWaveRadius,
        float resZeroFade,
        Color purpleStarTint
    )
    {
        if (purpleResonance > 0.01f)
        {
            float resFactor = purpleResonance;
            if (resWaveActive)
            {
                Vector2 resD = reflectionUv - resCenter;
                resD.X *= aspect;
                resFactor *=
                    MathHelper.Clamp((resWaveRadius - resD.Length() + 0.03f) / 0.07f, 0f, 1f)
                    * resZeroFade;
            }
            if (resFactor > 0.01f)
                baseCol = Color.Lerp(baseCol, purpleStarTint, resFactor * 0.72f);
        }
        return baseCol;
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
        float purpleResonance,
        bool resWaveActive,
        Vector2 resCenter,
        float resWaveRadius,
        float resZeroFade,
        Color purpleStarTint,
        float lensingStrength,
        float lensingRotation
    )
    {
        if (screenY < horizonScreenY)
        {
            float depth = horizonScreenY - screenY;
            float refY = horizonScreenY + depth * 0.90f;
            float ripple =
                (float)Math.Sin(depth * 0.08f - Main.timeForVisualEffects * 0.06f) * 0.015f * depth;
            float refX = screenX + ripple;

            Color refCol =
                GetStarTint(
                    col,
                    new Vector2(refX, refY) / screenSize,
                    aspect,
                    purpleResonance,
                    resWaveActive,
                    resCenter,
                    resWaveRadius,
                    resZeroFade,
                    purpleStarTint
                ) * 0.42f;
            if (WithinAudience(new Vector2(refX, refY) / screenSize, aspect, audience))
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
        // Soft outer bloom
        int bloomSize = (int)(size * 3.5f + 1f);
        sb.Draw(
            pixel,
            pos - new Vector2(bloomSize * 0.5f, bloomSize * 0.5f),
            new Rectangle(0, 0, bloomSize, bloomSize),
            col * 0.22f
        );

        // Medium halo
        int haloSize = (int)(size * 2f + 1f);
        sb.Draw(
            pixel,
            pos - new Vector2(haloSize * 0.5f, haloSize * 0.5f),
            new Rectangle(0, 0, haloSize, haloSize),
            col * 0.45f
        );

        // Crisp white-hot pinprick center
        int coreSize = Math.Max(1, (int)size);
        sb.Draw(
            pixel,
            pos - new Vector2(coreSize * 0.5f, coreSize * 0.5f),
            new Rectangle(0, 0, coreSize, coreSize),
            Color.White * (col.A / 255f)
        );
    }
}
