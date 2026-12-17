using System;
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
/// live sweeping tile-shadowed red-preserving monochrome pass with hybrid non-air masking.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed partial class SureHitSectorSystem : ModSystem
{
    private enum SectorPhase
    {
        Idle,
        Sweep,
        Dissolve,
    }

    private static SectorPhase _phase;
    private static Vector2 _origin;
    private static float _centerAngle;
    private static float _halfAngleRad;
    private static float _phaseTicks;
    private static float _domainFade = 1f;

    private static Filter? _sectorFilter;

    internal static Vector2 CurrentOrigin => _origin;
    internal static float CurrentCenterAngle => _centerAngle;
    internal static float CurrentHalfAngleRad => _halfAngleRad;
    internal static float CurrentOpacity => ComputeOpacity();

    private static bool IsEnabled => WeepClientConfig.Instance.ShowSureHitSector;

    public override void Load()
    {
        RegisterFilter();
        On_Main.DoDraw_WallsTilesNPCs += OnDoDrawWallsTilesNPCs;
    }

    internal static void UpdateLiveSweep(Vector2 origin, in SectorWedge wedge)
    {
        if (Main.dedServ || !IsEnabled)
            return;

        if (_phase != SectorPhase.Sweep)
        {
            _phase = SectorPhase.Sweep;
            _phaseTicks = 0f;
            _domainFade = 1f;
        }

        _origin = origin;
        _centerAngle = wedge.CenterAngle;
        _halfAngleRad = wedge.HalfAngleRad;
        _lutDirty = true;
        UpdateFilterState();
    }

    internal static void BeginDissolve(Vector2 origin, in SectorWedge wedge)
    {
        if (Main.dedServ || !IsEnabled)
            return;

        if (_phase == SectorPhase.Idle)
            _domainFade = 1f;
        else if (_domainFade < 1f)
            return;

        _origin = origin;
        _centerAngle = wedge.CenterAngle;
        _halfAngleRad = wedge.HalfAngleRad;
        _phase = SectorPhase.Dissolve;
        _phaseTicks = 0f;
        _lutDirty = true;
        UpdateFilterState();
    }

    public override void PostUpdateEverything() => TickState();

    public override void ClearWorld() => DeactivateAndReset();

    public override void OnWorldUnload() => ResetAndRelease();

    public override void Unload()
    {
        On_Main.DoDraw_WallsTilesNPCs -= OnDoDrawWallsTilesNPCs;
        UnloadResources();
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

        if (_phase == SectorPhase.Sweep)
        {
            _origin = local.Center;
            _lutDirty = true;
            if (
                _phaseTicks > SureHitSectorTuning.MaxSweepFallbackTicks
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

    private static bool IsSectorVisible() => IsSectorVisible(out _);

    private static bool IsSectorVisible(out float opacity)
    {
        if (
            _phase == SectorPhase.Idle
            || !IsEnabled
            || _halfAngleRad < SureHitSectorTuning.MinVisibleHalfAngleRad
        )
        {
            opacity = 0f;
            return false;
        }

        opacity = ComputeOpacity();
        return opacity > SureHitSectorTuning.MinVisibleOpacity;
    }

    private static void UpdateFilterState()
    {
        if (_sectorFilter is null)
            return;

        if (!Main.gameMenu && IsSectorVisible(out float opacity))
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
            SectorPhase.Sweep => 1f,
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

    private static void DeactivateAndReset()
    {
        _phase = SectorPhase.Idle;
        _phaseTicks = 0f;
        _halfAngleRad = 0f;
        _domainFade = 1f;
        _bgSnapshotValid = false;
        UpdateFilterState();
    }

    private static void ResetAndRelease()
    {
        DeactivateAndReset();
        ReleaseGpuResources();
    }

    private static void UnloadResources()
    {
        DeactivateAndReset();
        _sectorFilter = null;
        ReleaseGpuResources();
    }
}
