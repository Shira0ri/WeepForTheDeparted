using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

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
            if (projectile.ModProjectile is VoidFissure)
                QueueFissure(projectile.Center, VoidFissure.PullRadius);
            else if (projectile.ModProjectile is OctoboltCrossRift rift && rift.IsAnyVisualVisible)
                QueueFissure(projectile.Center, rift.VisualHalfSize);
        }
    }

    private static void QueueDomain()
    {
        if (!NihilityDomainSystem.IsDomainActive || NihilityDomainSystem.DomainIntensity <= 0f)
            return;
        var size = new Vector2(Main.screenWidth, Main.screenHeight);
        if (size.X <= 0f || size.Y <= 0f)
            return;
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        float horizon =
            NihilityDomainSystem.ProjectWaterlineUV(Main.screenPosition, size, transform) * size.Y;
        float band = size.Y * WeepMistTuning.DomainBandHeight;
        if (band <= 0f)
            return;
        bool limited =
            NihilityDomainSystem.IsPartialDomain
            || NihilityDomainSystem.DomainRevealActive
            || NihilityDomainSystem.DomainClosingActive
            || Main.netMode == NetmodeID.MultiplayerClient;
        float worldRadius =
            NihilityDomainSystem.IsPartialDomain
            || NihilityDomainSystem.DomainRevealActive
            || NihilityDomainSystem.DomainClosingActive
                ? NihilityDomainSystem.DomainRevealRadius
                : NihilityDomainSystem.ActiveAudienceMaxRadius;
        var center = Vector2.Transform(
            NihilityDomainSystem.DomainRevealOrigin - Main.screenPosition,
            transform
        );
        float radius = worldRadius * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        if (!float.IsFinite(horizon) || !float.IsFinite(band) || !IsValidCircle(center, radius))
            return;
        float lighting = NihilityDomainSystem.IsFullDomainActive
            ? 0f
            : WeepMistTuning.WorldLighting;
        ChrysosVolumetricMistSystem.QueueMistRegion(
            new ChrysosVolumetricMistParams(
                batch => DrawDomainMask(batch, horizon, band, limited, center, radius),
                WeepMistTuning.DomainColor,
                WeepMistTuning.LightDirection,
                WeepMistTuning.DomainDensity * NihilityDomainSystem.DomainIntensity,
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
        float horizon,
        float band,
        bool limited,
        Vector2 center,
        float radius
    )
    {
        if (
            !float.IsFinite(horizon)
            || !float.IsFinite(band)
            || band <= 0f
            || (limited && !IsValidCircle(center, radius))
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
        )
            return;
        for (int i = 0; i < WeepMistTuning.MaskStrips; i++)
        {
            float y = horizon - band + 2f * band * i / WeepMistTuning.MaskStrips;
            float stripHeight = 2f * band / WeepMistTuning.MaskStrips;
            if (
                !TryComputeDomainStripBounds(
                    y + stripHeight * 0.5f,
                    Main.screenWidth,
                    limited,
                    center,
                    radius,
                    out float left,
                    out float right
                )
            )
                continue;
            float alpha = 1f - Math.Abs((y + stripHeight * 0.5f - horizon) / band);
            batch.Draw(
                pixel,
                new Rectangle((int)left, (int)y, (int)(right - left) + 1, (int)stripHeight + 1),
                Color.White * alpha
            );
        }
    }

    private static void QueueFissure(Vector2 worldCenter, float worldRadius)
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
        bool overridden =
            NihilityDomainSystem.IsFullDomainActive
            && NihilityDomainSystem.IsPositionInActiveDomain(worldCenter);
        ChrysosVolumetricMistSystem.QueueMistRegion(
            new ChrysosVolumetricMistParams(
                batch => DrawFissureMask(batch, center, radius),
                WeepMistTuning.FissureColor,
                WeepMistTuning.LightDirection,
                WeepMistTuning.FissureDensity,
                overridden ? 0f : WeepMistTuning.WorldLighting
            )
        );
    }

    private static void DrawFissureMask(SpriteBatch batch, Vector2 center, float radius)
    {
        if (radius <= 0f || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel)
            return;
        Weep2DPrimitives.DrawStripDisc(
            batch,
            pixel,
            center,
            radius,
            WeepMistTuning.MaskStrips,
            alphaFade: true
        );
    }
}
