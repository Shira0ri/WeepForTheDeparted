using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only renderer for Naught's Beat-3 Katana Reality-Tear portals.
/// Drawn behind projectiles via WeepWorldRenderHub (NPCsOverTiles pass).
/// </summary>
internal static class SpatialPortalRenderSystem
{
    private const float BaseQuadHalfWidth = 64f;
    private const float BaseQuadHalfHeight = 76f;

    private readonly struct TearUniforms(Effect fx)
    {
        public readonly EffectParameter? Open = fx.Parameters["uOpen"];
        public readonly EffectParameter? Crack = fx.Parameters["uCrack"];
        public readonly EffectParameter? Decay = fx.Parameters["uDecay"];
        public readonly EffectParameter? Collapse = fx.Parameters["uCollapse"];
        public readonly EffectParameter? ReachGlint = fx.Parameters["uReachGlint"];
        public readonly EffectParameter? Flare = fx.Parameters["uFlare"];
        public readonly EffectParameter? Fade = fx.Parameters["uFade"];
        public readonly EffectParameter? Seed = fx.Parameters["uSeed"];
    }

    internal static void DrawPortals(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.dedServ || Main.gameMenu || !SpatialPortalSystem.HasAnyActivePortal())
            return;

        Effect? fx = ShaderLoader.SpatialPortalTearShader;
        Texture2D? noise = ChrysosShaderLoader.RiftNoise?.Value;
        if (fx == null || noise == null)
            return;

        using var scope = WeepPrimitiveScope.Begin(spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
        TearUniforms uniforms = new(fx);

        float maxReachPx =
            WeepBalance.Active.ComboBaseReachPx[^1] + WeepBalance.SpatialPortalReachGlintPadPx;

        for (int ownerSlot = 0; ownerSlot < Main.maxPlayers; ownerSlot++)
        {
            SpatialPortalPool pool = SpatialPortalSystem.GetPool(ownerSlot);
            if (pool.Count == 0)
                continue;

            Player owner = Main.player[ownerSlot];
            if (!owner.active || !WeepRenderScope.AllowsOwner(ownerSlot))
                continue;

            DrawOwnerPortals(scope.Device, fx, in uniforms, owner, pool, maxReachPx);
        }
    }

    private static void DrawOwnerPortals(
        GraphicsDevice device,
        Effect fx,
        in TearUniforms uniforms,
        Player owner,
        SpatialPortalPool pool,
        float maxReachPx
    )
    {
        bool isLocalOwner = owner.whoAmI == Main.myPlayer;
        float mpAlpha = isLocalOwner ? 1f : WeepBalance.SpatialPortalMpOtherAlpha;
        float maxReachSq = maxReachPx * maxReachPx;

        for (int i = 0; i < pool.Count; i++)
        {
            SpatialPortalPool.Entry entry = pool[i];
            if (!IsWithinViewport(entry.Position, BaseQuadHalfHeight * 1.5f))
                continue;

            DrawSinglePortal(
                device,
                fx,
                in uniforms,
                owner.MountedCenter,
                isLocalOwner,
                mpAlpha,
                maxReachPx,
                maxReachSq,
                entry
            );
        }
    }

    private static void DrawSinglePortal(
        GraphicsDevice device,
        Effect fx,
        in TearUniforms uniforms,
        Vector2 ownerCenter,
        bool isLocalOwner,
        float mpAlpha,
        float maxReachPx,
        float maxReachSq,
        SpatialPortalPool.Entry entry
    )
    {
        SpatialPortalPool.ComputeRenderScale(entry, out float widthScale, out float heightScale);

        bool isOpen = entry.State == SpatialPortalPool.State.Open;
        float openVal = isOpen ? MathHelper.Clamp(entry.OpenProgress, 0.05f, 1f) : 0f;
        float decayVal = isOpen
            ? MathHelper.Clamp(
                (float)entry.TicksLeft / WeepBalance.SpatialPortalOpenDurationTicks,
                0f,
                1f
            )
            : 0f;

        float collapseVal =
            isOpen
            && entry.TicksLeft > 0
            && entry.TicksLeft <= WeepBalance.SpatialPortalCollapseWarningTicks
                ? 1f - (float)entry.TicksLeft / WeepBalance.SpatialPortalCollapseWarningTicks
                : 0f;

        float reachGlint = 0f;
        if (isLocalOwner)
        {
            float distSq = Vector2.DistanceSquared(ownerCenter, entry.Position);
            if (distSq <= maxReachSq)
                reachGlint = 1f - MathF.Sqrt(distSq) / maxReachPx;
        }

        float spawnFade = MathHelper.Clamp(entry.SpawnPopProgress * 1.4f, 0.15f, 1f);
        float endFade =
            isOpen && entry.TicksLeft <= 6 ? MathHelper.Clamp(entry.TicksLeft / 6f, 0f, 1f) : 1f;
        float fade = mpAlpha * spawnFade * endFade;
        if (fade <= 0.01f)
            return;

        float seed = ((entry.Id * 0.6180339887f) % 1f + 1f) % 1f;
        uniforms.Open?.SetValue(openVal);
        uniforms.Crack?.SetValue(entry.CrackImpulse);
        uniforms.Decay?.SetValue(decayVal);
        uniforms.Collapse?.SetValue(collapseVal);
        uniforms.ReachGlint?.SetValue(reachGlint);
        uniforms.Flare?.SetValue(entry.FlareIntensity);
        uniforms.Fade?.SetValue(fade);
        uniforms.Seed?.SetValue(seed);

        WeepRenderScope.DrawCenteredQuad(
            device,
            fx,
            entry.Position,
            BaseQuadHalfWidth * widthScale,
            BaseQuadHalfHeight * heightScale,
            entry.Angle - MathHelper.PiOver2
        );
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
}
