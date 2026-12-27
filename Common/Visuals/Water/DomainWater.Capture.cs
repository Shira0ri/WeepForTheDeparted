using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals.Water;

public static partial class DomainWater
{
    private static void CaptureBeforeWorld(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        _captured = false;
        DomainPresentationFrame frame = DomainPresentation.ResolveFrame();
        if (!CanReflect(in frame) || ShaderLoader.WaterReflectionShader == null)
            return;
        if (
            !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device)
            || Main.screenWidth <= 0
            || Main.screenHeight <= 0
        )
            return;

        RenderTargetBinding[] previousTargets = device.GetRenderTargets();
        if (
            Array.Exists(previousTargets, static binding =>
                binding.RenderTarget
                    is RenderTarget2D { RenderTargetUsage: RenderTargetUsage.DiscardContents }
            )
        )
            return;
        EnsureSource();
        if (_source is null)
            return;

        using var previousState = new ChrysosGraphicsDeviceScope(
            device,
            restoreScissorRectangle: true,
            restoreVertexBuffers: true,
            restoreIndexBuffer: true
        );
        using var capture = new WeepRenderScope.ReflectionCaptureScope(
            new Vector2(
                (float)_source.Width / Main.screenWidth,
                (float)_source.Height / Main.screenHeight
            )
        );
        try
        {
            device.Textures[0] = null;
            ChrysosRenderState.JanitorAfterPrimitives(device);
            device.SetRenderTarget(_source);
            device.Clear(Color.Transparent);
            DrawIsolatedSources(Main.spriteBatch, device);
            _captureScreenPosition = Main.screenPosition;
            _captured = true;
        }
        finally
        {
            if (!device.IsDisposed)
                ChrysosRenderState.JanitorAfterPrimitives(device);
        }
    }

    private static void EnsureSource()
    {
        int width = Math.Max(1, Main.screenWidth / NihilityDomainVisualTuning.ReflectionDownsample);
        int height = Math.Max(
            1,
            Main.screenHeight / NihilityDomainVisualTuning.ReflectionDownsample
        );
        if (
            _source != null
            && (
                _source.IsDisposed
                || _source.IsContentLost
                || _source.Width != width
                || _source.Height != height
            )
        )
            ChrysosRenderTargetPool.Release(SourceOwner);
        _source = ChrysosRenderTargetPool
            .Request(SourceOwner, width, height, usage: RenderTargetUsage.PreserveContents)
            .Target;
        if (_source is not { IsDisposed: false, IsContentLost: false })
            _source = null;
    }

    private static void DrawIsolatedSources(SpriteBatch batch, GraphicsDevice device)
    {
        OctoboltPortalRenderSystem.DrawMiniDomainPortals(batch, device);
        NaughtSlashRenderSystem.DrawFarPass(batch, device);
        OctoboltPortalRenderSystem.DrawRiftForegrounds(batch, device);
        Ult3DRenderHandle.DrawBeforePlayers(batch, device);
        DrawIsolatedProjectiles(batch);
        DrawLocalCharacter(batch);
        NaughtSlashRenderSystem.DrawNearSlashPass(batch, device);
        NaughtSlashRenderSystem.DrawNearBladePass(batch, device);
        Ult3DRenderHandle.DrawAfterPlayers(batch, device);
        DrawParticles(batch, ChrysosParticleBlend.AlphaBlend, BlendState.AlphaBlend);
        DrawParticles(
            batch,
            ChrysosParticleBlend.Additive,
            ChrysosRenderState.AdditivePreserveAlpha
        );
        DrawParticles(
            batch,
            ChrysosParticleBlend.NonPremultiplied,
            ChrysosRenderState.NonPremultipliedToRT
        );
    }

    private static void DrawLocalCharacter(SpriteBatch batch)
    {
        Player player = Main.LocalPlayer;
        using var scope = WeepSpriteBatchScope.Begin(
            batch,
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transform: WeepRenderScope.WorldTransform
        );
        if (!scope.IsValid)
            return;
        Main.PlayerRenderer.DrawPlayer(
            Main.Camera,
            player,
            player.position,
            player.fullRotation,
            player.fullRotationOrigin
        );
    }

    private static void DrawIsolatedProjectiles(SpriteBatch batch)
    {
        using var scope = WeepSpriteBatchScope.Begin(
            batch,
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transform: WeepRenderScope.WorldTransform
        );
        if (!scope.IsValid)
            return;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || CasterProjectile.Slot(projectile) != Main.myPlayer)
                continue;
            if (
                projectile.ModProjectile
                is not (NaughtClone or NaughtCycleSlash or NaughtDashTrail or NaughtExWave)
            )
                continue;
            Color light = Lighting.GetColor(projectile.Center.ToTileCoordinates());
            projectile.ModProjectile.PreDraw(ref light);
        }
    }

    private static void DrawParticles(
        SpriteBatch batch,
        ChrysosParticleBlend blend,
        BlendState state
    )
    {
        using var scope = WeepSpriteBatchScope.Begin(
            batch,
            SpriteSortMode.Immediate,
            state,
            SamplerState.PointClamp,
            transform: WeepRenderScope.WorldTransform
        );
        if (!scope.IsValid)
            return;
        NaughtParticleReflection.Draw(batch, Main.myPlayer, blend);
        if (blend == ChrysosParticleBlend.AlphaBlend)
            NaughtDustReflection.Draw(batch, Main.myPlayer);
    }

    private static void DrawCapturedPlayerLayers(
        On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig,
        ref PlayerDrawSet drawInfo
    )
    {
        if (!WeepRenderScope.IsReflectionCapture)
        {
            orig(ref drawInfo);
            return;
        }

        // The isolated capture draws owned Naught projectiles explicitly, never Main.DrawProj.
        int heldProjectilePosition = drawInfo.projectileDrawPosition;
        drawInfo.projectileDrawPosition = -1;
        try
        {
            orig(ref drawInfo);
        }
        finally
        {
            drawInfo.projectileDrawPosition = heldProjectilePosition;
        }
    }
}
