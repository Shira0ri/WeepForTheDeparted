using System;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only renderer and lifecycle controller for the out-of-domain Beat 3 Sure-Hit
/// 2D raycasted tile-shadowed monochrome bleach sector.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class SureHitSectorSystem : ModSystem
{
    private enum SectorPhase
    {
        Idle,
        Gather,
        Dissolve,
    }

    private static SectorPhase _phase;
    private static Vector2 _origin;
    private static float _aimAngle;
    private static float _phaseTicks;
    private static float _horizonFlash;
    private static float _domainFade = 1f;

    private static RenderTarget2D? _sceneCopy;
    private static readonly SectorRayHit[] RayScratch = new SectorRayHit[
        SureHitSectorTuning.RayCount + 1
    ];
    private static readonly VertexPositionColorTexture[] VertexScratch =
        new VertexPositionColorTexture[SureHitSectorTuning.RayCount * 3];

    public static bool HasDrawable =>
        !Main.dedServ
        && !Main.gameMenu
        && _phase != SectorPhase.Idle
        && IsEnabled
        && ComputeOpacity() > SureHitSectorTuning.MinVisibleOpacity;

    private static bool IsEnabled => WeepClientConfig.Instance.ShowSureHitSector;

    public static void BeginBeat3(Vector2 origin, float aimAngle)
    {
        if (Main.dedServ || !IsEnabled)
            return;

        _phase = SectorPhase.Gather;
        _origin = origin;
        _aimAngle = aimAngle;
        _phaseTicks = 0f;
        _horizonFlash = 0f;
        _domainFade = 1f;
    }

    public static void TriggerHorizonFlash(Vector2 origin, float aimAngle)
    {
        if (Main.dedServ || _phase == SectorPhase.Idle || _domainFade < 1f || !IsEnabled)
            return;

        _origin = origin;
        _aimAngle = aimAngle;
        _phase = SectorPhase.Dissolve;
        _phaseTicks = 0f;
        _horizonFlash = 1f;
    }

    public override void PostUpdateEverything() => TickState();

    private static void TickState()
    {
        if (Main.gameMenu || _phase == SectorPhase.Idle)
            return;

        Player local = Main.LocalPlayer;
        if (!local.active || local.dead || !IsEnabled)
        {
            ResetState();
            return;
        }

        bool inDomain =
            local.GetModPlayer<NaughtPlayer>().IsTargetInAnyDomainForE4(local.MountedCenter)
            || (
                NihilityDomainSystem.IsDomainActive
                && NihilityDomainSystem.DomainIntensity
                    > SureHitSectorTuning.DomainSuppressThreshold
            );

        if (inDomain)
        {
            _domainFade = MathF.Max(0f, _domainFade - 1f / SureHitSectorTuning.DomainFadeOutTicks);
            if (_domainFade <= 0f)
            {
                ResetState();
                return;
            }
        }

        _phaseTicks += 1f;

        if (_phase == SectorPhase.Gather)
        {
            _origin = local.Center;
            if (
                _phaseTicks > SureHitSectorTuning.MaxGatherFallbackTicks
                || !HasActiveLocalBeat3Swing()
            )
            {
                _phase = SectorPhase.Dissolve;
                _phaseTicks = 0f;
            }
            return;
        }

        _horizonFlash = MathF.Max(0f, _horizonFlash - 1f / SureHitSectorTuning.FlashDecayTicks);
        if (_phaseTicks >= SureHitSectorTuning.DissolveTicks)
            ResetState();
    }

    internal static void DrawBeforePlayers(SpriteBatch spriteBatch, GraphicsDevice device)
    {
        if (WeepRenderScope.IsReflectionCapture || !HasDrawable)
            return;

        Effect? shader = ShaderLoader.SureHitSectorShader;
        if (shader is null || device.IsDisposed)
            return;

        RenderTargetBinding[] previousTargets = device.GetRenderTargets();
        if (!TryGetActiveTarget(previousTargets, out RenderTarget2D? activeRt))
            return;

        int rayPointCount = SureHitSectorGeometry.CastSectorRays(
            _origin,
            _aimAngle,
            WeepBalance.SureHitConeHalfAngleRad,
            WeepBalance.SureHitRangePx,
            SureHitSectorTuning.RayCount,
            IsSolidTile,
            RayScratch
        );
        int primitiveCount = SureHitSectorGeometry.BuildFanVertices(
            _origin,
            RayScratch.AsSpan(0, rayPointCount),
            VertexScratch
        );
        if (primitiveCount <= 0)
            return;

        RenderTarget2D sceneCopy = EnsureSceneCopy(
            device,
            activeRt!.Width,
            activeRt.Height,
            activeRt.Format
        );

        using var scope = WeepPrimitiveScope.Begin(spriteBatch, BlendState.AlphaBlend);
        if (!scope.IsValid)
            return;

        CopyActiveScene(spriteBatch, device, activeRt, sceneCopy, previousTargets);
        BindAndDrawSector(device, shader, scope.ViewProjection, sceneCopy, primitiveCount);
    }

    public override void ClearWorld() => ResetState();

    public override void OnWorldUnload() => ResetAndRelease();

    public override void Unload() => ResetAndRelease();

    private static void ResetAndRelease()
    {
        ResetState();
        ReleaseSceneCopy();
    }

    private static bool TryGetActiveTarget(
        RenderTargetBinding[] previousTargets,
        out RenderTarget2D? activeRt
    )
    {
        activeRt =
            previousTargets.Length == 1
            && previousTargets[0].RenderTarget is RenderTarget2D candidate
            && ReferenceEquals(candidate, Main.screenTarget)
            && !candidate.IsDisposed
                ? candidate
                : null;
        return activeRt is not null;
    }

    private static void CopyActiveScene(
        SpriteBatch spriteBatch,
        GraphicsDevice device,
        RenderTarget2D activeRt,
        RenderTarget2D sceneCopy,
        RenderTargetBinding[] previousTargets
    )
    {
        Viewport savedViewport = device.Viewport;
        Rectangle savedScissor = device.ScissorRectangle;
        try
        {
            device.Textures[0] = null;
            device.SetRenderTarget(sceneCopy);
            BlitTexture(spriteBatch, activeRt);
            device.Textures[0] = null;
        }
        finally
        {
            device.SetRenderTargets(previousTargets);
            device.Viewport = savedViewport;
            device.ScissorRectangle = savedScissor;
        }

        // FNA discards DiscardContents targets on re-bind; restore the copied scene before compositing.
        if (activeRt.RenderTargetUsage == RenderTargetUsage.DiscardContents)
        {
            BlitTexture(spriteBatch, sceneCopy);
            device.Textures[0] = null;
        }
    }

    private static void BlitTexture(SpriteBatch spriteBatch, Texture2D source)
    {
        spriteBatch.Begin(
            SpriteSortMode.Immediate,
            BlendState.Opaque,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        spriteBatch.Draw(source, Vector2.Zero, Color.White);
        spriteBatch.End();
    }

    private static void BindAndDrawSector(
        GraphicsDevice device,
        Effect shader,
        Matrix viewProjection,
        RenderTarget2D sceneCopy,
        int primitiveCount
    )
    {
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        device.SamplerStates[0] = SamplerState.LinearClamp;

        shader.Parameters["uTransform"]?.SetValue(viewProjection);
        shader.Parameters["uOpacity"]?.SetValue(ComputeOpacity());
        shader.Parameters["uBleachStrength"]?.SetValue(SureHitSectorTuning.BleachStrength);
        shader.Parameters["uHorizonFlash"]?.SetValue(_horizonFlash * _domainFade);
        shader.Parameters["uFeatherWidth"]?.SetValue(SureHitSectorTuning.EdgeFeatherWidth);
        shader.Parameters["uInnerFadeFrac"]?.SetValue(SureHitSectorTuning.InnerFadeRadiusFrac);
        shader.Parameters["uHorizonRimStart"]?.SetValue(SureHitSectorTuning.HorizonRimStartFrac);
        shader
            .Parameters["uFallbackGrade"]
            ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
        shader.Parameters["uFlashColor"]?.SetValue(SureHitSectorTuning.HorizonFlashColor);

        try
        {
            foreach (EffectPass pass in shader.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.Textures[0] = sceneCopy;
                device.SamplerStates[0] = SamplerState.LinearClamp;
                device.DrawUserPrimitives(
                    PrimitiveType.TriangleList,
                    VertexScratch,
                    0,
                    primitiveCount
                );
            }
        }
        finally
        {
            device.Textures[0] = null;
        }
    }

    private static float ComputeOpacity()
    {
        float phaseAlpha = _phase switch
        {
            SectorPhase.Gather => Math.Clamp(
                _phaseTicks / SureHitSectorTuning.GatherFadeInTicks,
                SureHitSectorTuning.GatherStartAlpha,
                1f
            ),
            SectorPhase.Dissolve => 1f
                - Math.Clamp(_phaseTicks / SureHitSectorTuning.DissolveTicks, 0f, 1f),
            _ => 0f,
        };

        float configIntensity = Math.Clamp(
            WeepClientConfig.Instance.SureHitSectorIntensity,
            SureHitSectorTuning.MinIntensity,
            SureHitSectorTuning.MaxIntensity
        );

        return Math.Clamp(phaseAlpha * _domainFade * configIntensity, 0f, 1f);
    }

    private static bool HasActiveLocalBeat3Swing()
    {
        int heldType = ModContent.ProjectileType<NaughtHeldSwing>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (
                proj.owner == Main.myPlayer
                && proj.type == heldType
                && proj.ModProjectile is NaughtHeldSwing swing
                && swing.IsFinisher
            )
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsSolidTile(int tileX, int tileY)
    {
        if (!WorldGen.InWorld(tileX, tileY, 1))
            return true;

        Tile tile = Main.tile[tileX, tileY];
        return tile.HasUnactuatedTile
            && Main.tileSolid[tile.TileType]
            && !Main.tileSolidTop[tile.TileType];
    }

    private static RenderTarget2D EnsureSceneCopy(
        GraphicsDevice device,
        int width,
        int height,
        SurfaceFormat format
    )
    {
        if (
            _sceneCopy is not null
            && !_sceneCopy.IsDisposed
            && _sceneCopy.Width == width
            && _sceneCopy.Height == height
            && _sceneCopy.Format == format
        )
        {
            return _sceneCopy;
        }

        ReleaseSceneCopy();
        _sceneCopy = new RenderTarget2D(
            device,
            width,
            height,
            mipMap: false,
            format,
            DepthFormat.None,
            0,
            RenderTargetUsage.DiscardContents
        );
        return _sceneCopy;
    }

    private static void ResetState()
    {
        _phase = SectorPhase.Idle;
        _phaseTicks = 0f;
        _horizonFlash = 0f;
        _domainFade = 1f;
    }

    private static void ReleaseSceneCopy()
    {
        RenderTarget2D? target = Interlocked.Exchange(ref _sceneCopy, null);
        if (target is null || target.IsDisposed)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!target.IsDisposed)
                target.Dispose();
        });
    }
}
