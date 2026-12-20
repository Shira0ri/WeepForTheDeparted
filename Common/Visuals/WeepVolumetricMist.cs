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
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        float horizon =
            NihilityDomainSystem.ProjectWaterlineUV(Main.screenPosition, size, transform) * size.Y;
        float band = size.Y * WeepMistTuning.DomainBandHeight;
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

    private static void DrawDomainMask(
        SpriteBatch batch,
        float horizon,
        float band,
        bool limited,
        Vector2 center,
        float radius
    )
    {
        for (int i = 0; i < WeepMistTuning.MaskStrips; i++)
        {
            float y = horizon - band + 2f * band * i / WeepMistTuning.MaskStrips;
            float stripHeight = 2f * band / WeepMistTuning.MaskStrips;
            float left = 0f;
            float right = Main.screenWidth;
            if (limited)
            {
                float dy = y + stripHeight * 0.5f - center.Y;
                if (Math.Abs(dy) >= radius)
                    continue;
                float half = MathF.Sqrt(radius * radius - dy * dy);
                left = Math.Max(left, center.X - half);
                right = Math.Min(right, center.X + half);
            }
            if (right <= left)
                continue;
            float alpha = 1f - Math.Abs((y + stripHeight * 0.5f - horizon) / band);
            batch.Draw(
                TextureAssets.MagicPixel.Value,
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
        for (int i = 0; i < WeepMistTuning.MaskStrips; i++)
        {
            float normalizedY = 2f * (i + 0.5f) / WeepMistTuning.MaskStrips - 1f;
            float half = radius * MathF.Sqrt(1f - normalizedY * normalizedY);
            float y = center.Y + normalizedY * radius;
            float height = 2f * radius / WeepMistTuning.MaskStrips;
            batch.Draw(
                TextureAssets.MagicPixel.Value,
                new Rectangle(
                    (int)(center.X - half),
                    (int)(y - height * 0.5f),
                    (int)(2f * half) + 1,
                    (int)height + 1
                ),
                Color.White * (1f - Math.Abs(normalizedY))
            );
        }
    }
}
