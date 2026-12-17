using System;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only Filters.Scene controller for the out-of-domain Beat 3 Sure-Hit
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

    private static Filter? _sectorFilter;
    private static Texture2D? _rayLut;
    private static bool _lutDirty = true;
    private static readonly SectorRayHit[] RayScratch = new SectorRayHit[
        SureHitSectorTuning.RayLutWidth
    ];
    private static readonly Color[] RayPixelScratch = new Color[SureHitSectorTuning.RayLutWidth];

    internal static Vector2 CurrentOrigin => _origin;
    internal static float CurrentAimAngle => _aimAngle;
    internal static float CurrentOpacity => ComputeOpacity();

    private static bool IsEnabled => WeepClientConfig.Instance.ShowSureHitSector;

    public override void Load() => RegisterFilter();

    public static void BeginBeat3(Vector2 origin, float aimAngle)
    {
        if (Main.dedServ || !IsEnabled)
            return;

        _phase = SectorPhase.Gather;
        _origin = origin;
        _aimAngle = aimAngle;
        _phaseTicks = 0f;
        _domainFade = 1f;
        _lutDirty = true;
        UpdateFilterState();
    }

    public static void BeginDissolve(Vector2 origin, float aimAngle)
    {
        if (Main.dedServ || _phase == SectorPhase.Idle || _domainFade < 1f || !IsEnabled)
            return;

        _origin = origin;
        _aimAngle = aimAngle;
        _phase = SectorPhase.Dissolve;
        _phaseTicks = 0f;
        _lutDirty = true;
    }

    public override void PostUpdateEverything() => TickState();

    public override void ClearWorld() => DeactivateAndReset();

    public override void OnWorldUnload() => ResetAndRelease();

    public override void Unload() => UnloadResources();

    internal static Texture2D? PrepareRayLut(GraphicsDevice device)
    {
        if (device.IsDisposed)
            return null;

        if (!_lutDirty && _rayLut is not null && !_rayLut.IsDisposed)
            return _rayLut;

        int count = SureHitSectorGeometry.CastSectorRays(
            _origin,
            _aimAngle,
            WeepBalance.SureHitConeHalfAngleRad,
            WeepBalance.SureHitRangePx,
            SureHitSectorTuning.RayCount,
            IsSolidTile,
            RayScratch
        );
        if (count != SureHitSectorTuning.RayLutWidth)
            return null;

        for (int i = 0; i < count; i++)
        {
            int quantized = (int)
                MathF.Round(Math.Clamp(RayScratch[i].NormalizedDistance, 0f, 1f) * 65535f);
            RayPixelScratch[i] = new Color(
                (byte)(quantized >> 8),
                (byte)(quantized & 0xFF),
                (byte)0,
                (byte)255
            );
        }

        if (_rayLut is null || _rayLut.IsDisposed)
        {
            _rayLut = new Texture2D(
                device,
                SureHitSectorTuning.RayLutWidth,
                1,
                mipMap: false,
                SurfaceFormat.Color
            );
        }

        if (ReferenceEquals(device.Textures[1], _rayLut))
            device.Textures[1] = null;

        _rayLut.SetData(RayPixelScratch);
        _lutDirty = false;
        return _rayLut;
    }

    private static void RegisterFilter()
    {
        try
        {
            Asset<Effect>? shaderAsset = ShaderLoader.SureHitSectorShaderAsset;
            if (shaderAsset is null)
            {
                ModContent
                    .GetInstance<WeepForTheDepartedMod>()
                    ?.Logger.Warn("SureHitSector shader asset was null during RegisterFilter.");
                return;
            }

            _sectorFilter = new Filter(
                new SureHitSectorShaderData(shaderAsset, "P0"),
                EffectPriority.VeryHigh
            );
            Filters.Scene[SureHitSectorTuning.FilterName] = _sectorFilter;
        }
        catch (Exception ex)
            when (ex is AssetLoadException or InvalidOperationException or ObjectDisposedException)
        {
            _sectorFilter = null;
            ModContent
                .GetInstance<WeepForTheDepartedMod>()
                ?.Logger.Warn("Failed to register SureHitSector filter.", ex);
        }
    }

    private static void TickState()
    {
        if (Main.gameMenu || _phase == SectorPhase.Idle)
        {
            UpdateFilterState();
            return;
        }

        Player local = Main.LocalPlayer;
        if (!local.active || local.dead || !IsEnabled)
        {
            DeactivateAndReset();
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
                DeactivateAndReset();
                return;
            }
        }

        _phaseTicks += 1f;

        if (_phase == SectorPhase.Gather)
        {
            _origin = local.Center;
            _lutDirty = true;
            if (
                _phaseTicks > SureHitSectorTuning.MaxGatherFallbackTicks
                || !HasActiveLocalBeat3Swing()
            )
            {
                _phase = SectorPhase.Dissolve;
                _phaseTicks = 0f;
            }
        }
        else if (_phaseTicks >= SureHitSectorTuning.DissolveTicks)
        {
            DeactivateAndReset();
            return;
        }

        UpdateFilterState();
    }

    private static void UpdateFilterState()
    {
        if (_sectorFilter is null)
            return;

        float opacity =
            !Main.gameMenu && _phase != SectorPhase.Idle && IsEnabled ? ComputeOpacity() : 0f;
        if (opacity > SureHitSectorTuning.MinVisibleOpacity)
        {
            if (!_sectorFilter.IsActive())
                Filters.Scene.Activate(SureHitSectorTuning.FilterName, _origin);

            _sectorFilter.Opacity = 1f;
            _sectorFilter.GetShader().UseOpacity(opacity).UseGlobalOpacity(1f);
        }
        else if (_sectorFilter.IsActive())
        {
            _sectorFilter.Opacity = 0f;
            Filters.Scene.Deactivate(SureHitSectorTuning.FilterName);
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

    private static void DeactivateAndReset()
    {
        _phase = SectorPhase.Idle;
        _phaseTicks = 0f;
        _domainFade = 1f;
        UpdateFilterState();
    }

    private static void ResetAndRelease()
    {
        DeactivateAndReset();
        ReleaseRayLut();
    }

    private static void UnloadResources()
    {
        DeactivateAndReset();
        _sectorFilter = null;
        ReleaseRayLut();
    }

    private static void ReleaseRayLut()
    {
        Texture2D? tex = Interlocked.Exchange(ref _rayLut, null);
        if (tex is null || tex.IsDisposed)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!tex.IsDisposed)
                tex.Dispose();
        });
    }
}
