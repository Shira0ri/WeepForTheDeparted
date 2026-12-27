using System.Threading;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class NaughtWaterReflectionSystem
{
    private const string SourceOwner = "WeepForTheDeparted.WaterReflection.Source";
    private static RenderTarget2D? _source;
    private static bool _captured;
    private static Vector2 _captureScreenPosition;

    internal static void Load()
    {
        On_Main.CheckMonoliths += CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += DrawCapturedPlayerLayers;
    }

    internal static void Unload()
    {
        On_Main.CheckMonoliths -= CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= DrawCapturedPlayerLayers;
        ResetWorld();
    }

    internal static void PostDrawTiles()
    {
        NihilityDomainRender.DrawForegroundWater(Main.spriteBatch);
        if (NihilityDomainSystem.WorldDarkenAmount <= 0.005f)
            CompositeAfterTerrain();
    }

    internal static void Update()
    {
        Player player = Main.LocalPlayer;
        if (Main.gameMenu || !player.active || player.dead || player.ghost)
        {
            ResetWorld();
            return;
        }

        NaughtParticleReflection.Prune();
        NaughtDustReflection.Prune();
        if (!IsDomainReflectionActive)
            ReleaseSource();
    }

    internal static void ResetWorld()
    {
        NaughtParticleReflection.Clear();
        NaughtDustReflection.Clear();
        ReleaseSource();
    }

    private static void ReleaseSource()
    {
        _captured = false;
        if (Interlocked.Exchange(ref _source, null) is not null)
            ChrysosRenderTargetPool.Release(SourceOwner);
    }

    private static bool IsDomainReflectionActive =>
        NihilityDomainSystem.IsDomainActive
        && NihilityDomainSystem.DomainIntensity > NihilityDomainVisualTuning.VisibilityThreshold;

    private static bool CanReflect =>
        !Main.gameMenu
        && IsDomainReflectionActive
        && Main.LocalPlayer.active
        && !Main.LocalPlayer.dead
        && !Main.LocalPlayer.ghost;
}
