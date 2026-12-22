using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only split-depth render coordinator for the Octobolt Cross-Rift finale.
/// Registered and bucket-fed by WeepWorldRenderHub.
/// </summary>
public static class OctoboltPortalRenderSystem
{
    private static bool IsWithinViewport(Vector2 worldCenter, float pad)
    {
        float zoomX = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.X), 0.25f, 4f);
        float zoomY = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.Y), 0.25f, 4f);
        float halfW = Main.screenWidth * 0.5f / zoomX + pad;
        float halfH = Main.screenHeight * 0.5f / zoomY + pad;
        float camCenterX = Main.screenPosition.X + Main.screenWidth * 0.5f;
        float camCenterY = Main.screenPosition.Y + Main.screenHeight * 0.5f;
        return MathF.Abs(worldCenter.X - camCenterX) <= halfW
            && MathF.Abs(worldCenter.Y - camCenterY) <= halfH;
    }

    internal static bool HasAnyPortalBackground()
    {
        IReadOnlyList<OctoboltCrossRift> rifts = WeepWorldRenderHub.ActiveRifts;
        for (int i = 0; i < rifts.Count; i++)
        {
            OctoboltCrossRift rift = rifts[i];
            if (
                rift.Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(rift.Projectile))
                && rift.IsPortalVisible
                && rift.PortalBackgroundFactor > 0.01f
                && IsWithinViewport(rift.Projectile.Center, rift.VisualHalfSize * 1.65f)
            )
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasAnyForegroundRift()
    {
        IReadOnlyList<OctoboltCrossRift> rifts = WeepWorldRenderHub.ActiveRifts;
        for (int i = 0; i < rifts.Count; i++)
        {
            OctoboltCrossRift rift = rifts[i];
            if (
                rift.Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(rift.Projectile))
                && rift.IsAnyVisualVisible
                && IsWithinViewport(rift.Projectile.Center, rift.VisualHalfSize * 1.65f)
            )
            {
                return true;
            }
        }

        IReadOnlyList<NaughtCycleSlash> slashes = WeepWorldRenderHub.ActiveCycleSlashes;
        for (int i = 0; i < slashes.Count; i++)
        {
            NaughtCycleSlash slash = slashes[i];
            if (
                slash.Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(slash.Projectile))
                && slash.IsSlashVfxVisible
            )
            {
                return true;
            }
        }

        return false;
    }

    internal static float GetLocalVignetteAlpha()
    {
        Player? local = Main.LocalPlayer;
        if (local == null || !local.active || !local.TryGetModPlayer<NaughtPlayer>(out var np))
            return 0f;

        return np.OctoboltVignetteAlpha;
    }

    internal static void DrawMiniDomainPortals(
        SpriteBatch spriteBatch,
        GraphicsDevice graphicsDevice
    )
    {
        var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
        if (!scope.IsValid)
            return;

        try
        {
            IReadOnlyList<OctoboltCrossRift> rifts = WeepWorldRenderHub.ActiveRifts;
            for (int i = 0; i < rifts.Count; i++)
            {
                OctoboltCrossRift rift = rifts[i];
                if (
                    rift.Projectile.active
                    && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(rift.Projectile))
                    && rift.IsPortalVisible
                    && rift.PortalBackgroundFactor > 0.01f
                    && IsWithinViewport(rift.Projectile.Center, rift.VisualHalfSize * 1.65f)
                )
                {
                    rift.DrawPortalBackground(ref scope);
                }
            }
        }
        finally
        {
            scope.End();
        }
    }

    internal static void DrawRiftForegrounds(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
        if (!scope.IsValid)
            return;

        try
        {
            IReadOnlyList<NaughtCycleSlash> slashes = WeepWorldRenderHub.ActiveCycleSlashes;
            for (int i = 0; i < slashes.Count; i++)
            {
                NaughtCycleSlash slash = slashes[i];
                if (
                    slash.Projectile.active
                    && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(slash.Projectile))
                    && slash.IsSlashVfxVisible
                )
                {
                    slash.DrawSlashVfxDirect(ref scope);
                }
            }

            IReadOnlyList<OctoboltCrossRift> rifts = WeepWorldRenderHub.ActiveRifts;
            for (int i = 0; i < rifts.Count; i++)
            {
                OctoboltCrossRift rift = rifts[i];
                if (
                    rift.Projectile.active
                    && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(rift.Projectile))
                    && rift.IsAnyVisualVisible
                    && IsWithinViewport(rift.Projectile.Center, rift.VisualHalfSize * 1.65f)
                )
                {
                    rift.DrawForegroundOverlay(ref scope);
                }
            }
        }
        finally
        {
            scope.End();
        }
    }

    internal static void DrawCasterImpactVignette(
        SpriteBatch spriteBatch,
        GraphicsDevice graphicsDevice
    )
    {
        if (WeepRenderScope.IsReflectionCapture)
            return;
        float alpha = GetLocalVignetteAlpha();
        if (alpha <= 0.01f)
            return;

        var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
        if (!scope.IsValid)
            return;

        try
        {
            scope.DrawImpactVignette(alpha);
        }
        finally
        {
            scope.End();
        }
    }
}
