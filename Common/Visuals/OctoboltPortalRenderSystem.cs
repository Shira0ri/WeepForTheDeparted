using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only split-depth render coordinator for the Octobolt Cross-Rift finale.
/// Registered and fed per-frame by WeepWorldRenderHub.
/// </summary>
public static class OctoboltPortalRenderSystem
{
    private static readonly List<IRiftRenderable> ActiveRiftsScratch = new(8);
    private static readonly List<ICycleSlashRenderable> ActiveCycleSlashesScratch = new(8);

    internal static IReadOnlyList<IRiftRenderable> ActiveRifts => ActiveRiftsScratch;
    internal static IReadOnlyList<ICycleSlashRenderable> ActiveCycleSlashes =>
        ActiveCycleSlashesScratch;

    internal static void AddRift(IRiftRenderable rift) => ActiveRiftsScratch.Add(rift);

    internal static void AddCycleSlash(ICycleSlashRenderable slash) =>
        ActiveCycleSlashesScratch.Add(slash);

    internal static void ClearFrameBuckets()
    {
        ActiveRiftsScratch.Clear();
        ActiveCycleSlashesScratch.Clear();
    }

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
        List<IRiftRenderable> rifts = ActiveRiftsScratch;
        for (int i = 0; i < rifts.Count; i++)
        {
            IRiftRenderable rift = rifts[i];
            if (
                rift.IsRenderActive
                && WeepRenderScope.AllowsOwner(rift.RenderOwnerSlot)
                && rift.IsPortalVisible
                && rift.PortalBackgroundFactor > 0.01f
                && IsWithinViewport(rift.RiftWorldCenter, rift.RiftVisualHalfSize * 1.65f)
            )
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasAnyForegroundRift()
    {
        List<IRiftRenderable> rifts = ActiveRiftsScratch;
        for (int i = 0; i < rifts.Count; i++)
        {
            IRiftRenderable rift = rifts[i];
            if (
                rift.IsRenderActive
                && WeepRenderScope.AllowsOwner(rift.RenderOwnerSlot)
                && rift.IsAnyVisualVisible
                && IsWithinViewport(rift.RiftWorldCenter, rift.RiftVisualHalfSize * 1.65f)
            )
            {
                return true;
            }
        }

        List<ICycleSlashRenderable> slashes = ActiveCycleSlashesScratch;
        for (int i = 0; i < slashes.Count; i++)
        {
            ICycleSlashRenderable slash = slashes[i];
            if (
                slash.IsRenderActive
                && WeepRenderScope.AllowsOwner(slash.RenderOwnerSlot)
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
        if (local == null || !local.active)
            return 0f;

        return WeepVisualHost.Domain?.GetOctoboltVignetteAlpha(local) ?? 0f;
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
            List<IRiftRenderable> rifts = ActiveRiftsScratch;
            for (int i = 0; i < rifts.Count; i++)
            {
                IRiftRenderable rift = rifts[i];
                if (
                    rift.IsRenderActive
                    && WeepRenderScope.AllowsOwner(rift.RenderOwnerSlot)
                    && rift.IsPortalVisible
                    && rift.PortalBackgroundFactor > 0.01f
                    && IsWithinViewport(rift.RiftWorldCenter, rift.RiftVisualHalfSize * 1.65f)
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
            List<ICycleSlashRenderable> slashes = ActiveCycleSlashesScratch;
            for (int i = 0; i < slashes.Count; i++)
            {
                ICycleSlashRenderable slash = slashes[i];
                if (
                    slash.IsRenderActive
                    && WeepRenderScope.AllowsOwner(slash.RenderOwnerSlot)
                    && slash.IsSlashVfxVisible
                )
                {
                    slash.DrawSlashVfxDirect(ref scope);
                }
            }

            List<IRiftRenderable> rifts = ActiveRiftsScratch;
            for (int i = 0; i < rifts.Count; i++)
            {
                IRiftRenderable rift = rifts[i];
                if (
                    rift.IsRenderActive
                    && WeepRenderScope.AllowsOwner(rift.RenderOwnerSlot)
                    && rift.IsAnyVisualVisible
                    && IsWithinViewport(rift.RiftWorldCenter, rift.RiftVisualHalfSize * 1.65f)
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
