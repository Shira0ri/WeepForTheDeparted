using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepVolumetricMist
{
    internal static void Queue()
    {
        if (Main.dedServ || Main.gameMenu)
            return;
        QueueDomain();
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (
                projectile.ModProjectile is IVolumetricMistEmitter emitter
                && emitter.TryGetVolumetricMistRegion(out Vector2 center, out float radius)
            )
                QueueFissure(center, radius);
        }
    }

    private static void QueueDomain()
    {
        DomainPresentation.LiveSnapshot live = DomainPresentation.CurrentLive;
        if (!live.IsDomainActive || live.DomainIntensity <= 0f)
            return;
        if (Main.screenWidth <= 0 || Main.screenHeight <= 0)
            return;
        bool limited =
            live.IsPartialDomain
            || live.DomainRevealActive
            || live.DomainClosingActive
            || Main.netMode == NetmodeID.MultiplayerClient;
        float worldRadius =
            live.IsPartialDomain || live.DomainRevealActive || live.DomainClosingActive
                ? live.DomainRevealRadius
                : live.ActiveAudienceMaxRadius;
        Vector2 worldOrigin = live.DomainRevealOrigin;
        if (!IsValidCircle(worldOrigin, worldRadius))
            return;
        float lighting =
            live.IsDomainActive && !live.IsPartialDomain ? 0f : WeepMistTuning.WorldLighting;
        ChrysosVolumetricMist.QueueMistRegion(
            new ChrysosVolumetricMistParams(
                batch => DrawDomainMask(batch, limited, worldOrigin, worldRadius),
                WeepMistTuning.DomainColor,
                WeepMistTuning.LightDirection,
                WeepMistTuning.DomainDensity * live.DomainIntensity,
                lighting
            )
        );
    }

    internal static bool IsValidCircle(Vector2 center, float radius) =>
        float.IsFinite(center.X)
        && float.IsFinite(center.Y)
        && float.IsFinite(radius)
        && radius > 0f;

    internal static bool TryComputeDomainStripBounds(
        float stripCenterY,
        float screenWidth,
        bool limited,
        Vector2 center,
        float radius,
        out float left,
        out float right
    )
    {
        left = 0f;
        right = screenWidth;
        if (limited)
        {
            float dy = stripCenterY - center.Y;
            if (!(Math.Abs(dy) < radius))
                return false;
            float half = MathF.Sqrt(Math.Max(0f, radius * radius - dy * dy));
            left = Math.Max(left, center.X - half);
            right = Math.Min(right, center.X + half);
        }
        return float.IsFinite(left) && float.IsFinite(right) && right > left;
    }

    private static void DrawDomainMask(
        SpriteBatch batch,
        bool limited,
        Vector2 worldOrigin,
        float worldRadius
    )
    {
        var size = new Vector2(Main.screenWidth, Main.screenHeight);
        if (
            size.X <= 0f
            || size.Y <= 0f
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
        )
            return;
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        float horizon =
            DomainPresentation.ProjectWaterlineUV(Main.screenPosition, size, transform) * size.Y;
        float band = size.Y * WeepMistTuning.DomainBandHeight;
        var center = Vector2.Transform(worldOrigin - Main.screenPosition, transform);
        float radius = worldRadius * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        if (
            !float.IsFinite(horizon)
            || !float.IsFinite(band)
            || band <= 0f
            || (limited && !IsValidCircle(center, radius))
        )
            return;
        for (int i = 0; i < WeepMistTuning.MaskStrips; i++)
        {
            float top = horizon - band + 2f * band * i / WeepMistTuning.MaskStrips;
            float bottom = horizon - band + 2f * band * (i + 1) / WeepMistTuning.MaskStrips;
            int y0 = (int)MathF.Floor(top);
            int y1 = (int)MathF.Floor(bottom);
            if (y1 <= y0)
                continue;
            float stripCenterY = (top + bottom) * 0.5f;
            if (
                !TryComputeDomainStripBounds(
                    stripCenterY,
                    size.X,
                    limited,
                    center,
                    radius,
                    out float left,
                    out float right
                )
            )
                continue;
            int x0 = (int)MathF.Floor(left);
            int x1 = (int)MathF.Ceiling(right);
            if (x1 <= x0)
                continue;
            float alpha = 1f - Math.Abs((stripCenterY - horizon) / band);
            batch.Draw(pixel, new Rectangle(x0, y0, x1 - x0, y1 - y0), Color.White * alpha);
        }
    }

    private static void QueueFissure(Vector2 worldCenter, float worldRadius)
    {
        if (!IsValidCircle(worldCenter, worldRadius))
            return;
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var approxCenter = Vector2.Transform(worldCenter - Main.screenPosition, transform);
        float approxRadius =
            worldRadius
            * WeepMistTuning.FissureRadiusScale
            * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        const float preCullMargin = 256f;
        if (
            !IsValidCircle(approxCenter, approxRadius)
            || approxCenter.X + approxRadius + preCullMargin < 0f
            || approxCenter.X - approxRadius - preCullMargin > Main.screenWidth
            || approxCenter.Y + approxRadius + preCullMargin < 0f
            || approxCenter.Y - approxRadius - preCullMargin > Main.screenHeight
        )
            return;
        ref readonly DomainPresentation.LiveSnapshot live = ref DomainPresentation.CurrentLive;
        bool overridden =
            live.IsDomainActive
            && !live.IsPartialDomain
            && DomainPresentation.IsPositionInActiveDomain(worldCenter);
        ChrysosVolumetricMist.QueueMistRegion(
            new ChrysosVolumetricMistParams(
                batch => DrawWorldFissureMask(batch, worldCenter, worldRadius),
                WeepMistTuning.FissureColor,
                WeepMistTuning.LightDirection,
                WeepMistTuning.FissureDensity,
                overridden ? 0f : WeepMistTuning.WorldLighting
            )
        );
    }

    private static void DrawWorldFissureMask(
        SpriteBatch batch,
        Vector2 worldCenter,
        float worldRadius
    )
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(worldCenter - Main.screenPosition, transform);
        float radius =
            worldRadius
            * WeepMistTuning.FissureRadiusScale
            * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        if (!IsValidCircle(center, radius))
            return;
        if (
            center.X + radius < 0f
            || center.X - radius > Main.screenWidth
            || center.Y + radius < 0f
            || center.Y - radius > Main.screenHeight
        )
            return;
        DrawFissureMask(batch, center, radius);
    }

    private static void DrawFissureMask(SpriteBatch batch, Vector2 center, float radius)
    {
        if (
            radius <= 0f
            || ChrysosShaders.SoftBloomOrb
                is not { IsLoaded: true, Value: { IsDisposed: false } orb }
            || orb.Width <= 0
            || orb.Height <= 0
        )
            return;
        float scaleX = radius * 2f / orb.Width;
        float scaleY = radius * 2f / orb.Height;
        batch.Draw(
            orb,
            center,
            null,
            Color.White,
            0f,
            new Vector2(orb.Width * 0.5f, orb.Height * 0.5f),
            new Vector2(scaleX, scaleY),
            SpriteEffects.None,
            0f
        );
    }
}
