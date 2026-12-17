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
/// 2D raycasted tile-shadowed red-preserving monochrome pass.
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
    private static float _domainFade = 1f;

    private static RenderTarget2D? _sceneCopy;
    private static RenderTarget2D? _maskTarget;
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
        _domainFade = 1f;
    }

    public static void BeginDissolve(Vector2 origin, float aimAngle)
    {
        if (Main.dedServ || _phase == SectorPhase.Idle || _domainFade < 1f || !IsEnabled)
            return;

        _origin = origin;
        _aimAngle = aimAngle;
        _phase = SectorPhase.Dissolve;
        _phaseTicks = 0f;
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

        RenderTarget2D sceneCopy = EnsureTarget(
            ref _sceneCopy,
            device,
            activeRt!.Width,
            activeRt.Height,
            activeRt.Format
        );
        RenderTarget2D maskTarget = EnsureTarget(
            ref _maskTarget,
            device,
            activeRt.Width,
            activeRt.Height,
            SurfaceFormat.Color
        );

        using var scope = WeepPrimitiveScope.Begin(spriteBatch, BlendState.AlphaBlend);
        if (!scope.IsValid)
            return;

        CaptureSceneAndMask(
            spriteBatch,
            device,
            activeRt,
            sceneCopy,
            maskTarget,
            previousTargets,
            shader,
            scope.ViewProjection,
            primitiveCount
        );
        CompositeDesaturation(spriteBatch, device, shader, activeRt, sceneCopy, maskTarget);
    }

    public override void ClearWorld() => ResetState();

    public override void OnWorldUnload() => ResetAndRelease();

    public override void Unload() => ResetAndRelease();

    private static void ResetAndRelease()
    {
        ResetState();
        ReleaseTarget(ref _sceneCopy);
        ReleaseTarget(ref _maskTarget);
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

    private static void CaptureSceneAndMask(
        SpriteBatch spriteBatch,
        GraphicsDevice device,
        RenderTarget2D activeRt,
        RenderTarget2D sceneCopy,
        RenderTarget2D maskTarget,
        RenderTargetBinding[] previousTargets,
        Effect shader,
        Matrix viewProjection,
        int primitiveCount
    )
    {
        Viewport savedViewport = device.Viewport;
        Rectangle savedScissor = device.ScissorRectangle;
        bool copied = false;
        try
        {
            device.Textures[0] = null;
            device.SetRenderTarget(sceneCopy);
            CopyTarget(spriteBatch, activeRt);
            copied = true;

            device.Textures[0] = null;
            device.SetRenderTarget(maskTarget);
            device.Clear(Color.Transparent);
            DrawMaskFan(device, shader, viewProjection, primitiveCount);
        }
        finally
        {
            device.Textures[0] = null;
            device.SetRenderTargets(previousTargets);
            device.Viewport = savedViewport;
            device.ScissorRectangle = savedScissor;
            if (copied)
                CopyTarget(spriteBatch, sceneCopy);
        }
    }

    private static void DrawMaskFan(
        GraphicsDevice device,
        Effect shader,
        Matrix viewProjection,
        int primitiveCount
    )
    {
        EffectTechnique? maskTechnique = shader.Techniques["Mask"];
        if (maskTechnique is null)
            return;

        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;

        shader.CurrentTechnique = maskTechnique;
        shader.Parameters["uTransform"]?.SetValue(viewProjection);
        shader.Parameters["uOpacity"]?.SetValue(ComputeOpacity());
        shader.Parameters["uFeatherWidth"]?.SetValue(SureHitSectorTuning.EdgeFeatherWidth);
        shader.Parameters["uInnerFadeFrac"]?.SetValue(SureHitSectorTuning.InnerFadeRadiusFrac);
        shader.Parameters["uOuterFadeStart"]?.SetValue(SureHitSectorTuning.OuterFadeStartFrac);

        foreach (EffectPass pass in shader.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, VertexScratch, 0, primitiveCount);
        }
    }

    private static void CompositeDesaturation(
        SpriteBatch spriteBatch,
        GraphicsDevice device,
        Effect shader,
        RenderTarget2D activeRt,
        RenderTarget2D sceneCopy,
        RenderTarget2D maskTarget
    )
    {
        EffectTechnique? compositeTechnique = shader.Techniques["Composite"];
        if (compositeTechnique is null)
            return;

        shader.CurrentTechnique = compositeTechnique;
        shader.Parameters["uBleachStrength"]?.SetValue(SureHitSectorTuning.BleachStrength);
        shader
            .Parameters["uFallbackGrade"]
            ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);

        device.Textures[1] = maskTarget;
        device.SamplerStates[1] = SamplerState.LinearClamp;
        try
        {
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader,
                Matrix.Identity
            );
            spriteBatch.Draw(
                sceneCopy,
                new Rectangle(0, 0, activeRt.Width, activeRt.Height),
                Color.White
            );
            spriteBatch.End();
        }
        finally
        {
            device.Textures[1] = null;
        }
    }

    private static void CopyTarget(SpriteBatch spriteBatch, Texture2D source)
    {
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Opaque,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        try
        {
            spriteBatch.Draw(source, Vector2.Zero, Color.White);
        }
        finally
        {
            spriteBatch.End();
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

    private static RenderTarget2D EnsureTarget(
        ref RenderTarget2D? slot,
        GraphicsDevice device,
        int width,
        int height,
        SurfaceFormat format
    )
    {
        if (
            slot is not null
            && !slot.IsDisposed
            && slot.Width == width
            && slot.Height == height
            && slot.Format == format
        )
        {
            return slot;
        }

        ReleaseTarget(ref slot);
        slot = new RenderTarget2D(
            device,
            width,
            height,
            mipMap: false,
            format,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents
        );
        return slot;
    }

    private static void ResetState()
    {
        _phase = SectorPhase.Idle;
        _phaseTicks = 0f;
        _domainFade = 1f;
    }

    private static void ReleaseTarget(ref RenderTarget2D? slot)
    {
        RenderTarget2D? target = Interlocked.Exchange(ref slot, null);
        if (target is null || target.IsDisposed)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!target.IsDisposed)
                target.Dispose();
        });
    }
}
