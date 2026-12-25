using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
    private static void CaptureBeforeWorld(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        _captured = false;
        if (!CanReflect || ShaderLoader.WaterReflectionShader == null)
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
            ChrysosRenderState.JanitorAfterPrimitives(device);
            if (previousTargets.Length > 0)
                device.SetRenderTargets(previousTargets);
            else
                device.SetRenderTarget(null);
        }
    }

    private static void EnsureSource()
    {
        int width = Math.Max(1, Main.screenWidth / NihilityDomainVisualTuning.ReflectionDownsample);
        int height = Math.Max(
            1,
            Main.screenHeight / NihilityDomainVisualTuning.ReflectionDownsample
        );
        if (_source != null && (_source.Width != width || _source.Height != height))
            ChrysosRenderTargetPool.Release(SourceOwner);
        _source = ChrysosRenderTargetPool
            .Request(SourceOwner, width, height, usage: RenderTargetUsage.PreserveContents)
            .Target;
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

    private static void BeginSourceBatch(SpriteBatch batch, BlendState blend)
    {
        batch.Begin(
            SpriteSortMode.Immediate,
            blend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            WeepRenderScope.WorldTransform
        );
    }

    private static void DrawLocalCharacter(SpriteBatch batch)
    {
        Player player = Main.LocalPlayer;
        BeginSourceBatch(batch, BlendState.AlphaBlend);
        try
        {
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                player,
                player.position,
                player.fullRotation,
                player.fullRotationOrigin
            );
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawIsolatedProjectiles(SpriteBatch batch)
    {
        BeginSourceBatch(batch, BlendState.AlphaBlend);
        try
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile projectile = Main.projectile[i];
                if (!projectile.active || CasterProjectile.Slot(projectile) != Main.myPlayer)
                    continue;
                if (
                    projectile.ModProjectile
                    is not (
                        NaughtClone
                        or NaughtCycleSlash
                        or NaughtDashTrail
                        or NaughtExWave
                        or CrimsonKnotTransferBeam
                    )
                )
                    continue;
                Color light = Lighting.GetColor(projectile.Center.ToTileCoordinates());
                projectile.ModProjectile.PreDraw(ref light);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawParticles(
        SpriteBatch batch,
        ChrysosParticleBlend blend,
        BlendState state
    )
    {
        BeginSourceBatch(batch, state);
        try
        {
            NaughtParticleReflection.Draw(batch, Main.myPlayer, blend);
            if (blend == ChrysosParticleBlend.AlphaBlend)
                NaughtDustReflection.Draw(batch, Main.myPlayer);
        }
        finally
        {
            batch.End();
        }
    }
}
