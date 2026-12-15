using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed partial class NaughtWaterReflectionSystem : ModSystem
{
    private static RenderTarget2D? _source;
    private static bool _captured;
    private static Vector2 _captureScreenPosition;

    public override void Load()
    {
        On_Main.CheckMonoliths += CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += DrawCapturedPlayerLayers;
    }

    public override void Unload()
    {
        On_Main.CheckMonoliths -= CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= DrawCapturedPlayerLayers;
        ResetWorld();
    }

    public override void PostDrawTiles()
    {
        NihilityDomainRender.DrawForegroundWater(Main.spriteBatch);
        if (NihilityDomainSystem.WorldDarkenAmount <= 0.005f)
            CompositeAfterTerrain();
    }

    public override void ClearWorld() => ResetWorld();

    public override void OnWorldLoad() => ResetWorld();

    public override void OnWorldUnload() => ResetWorld();

    public override void PostUpdateEverything()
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

    private static void ResetWorld()
    {
        NaughtParticleReflection.Clear();
        NaughtDustReflection.Clear();
        ReleaseSource();
    }

    private static void ReleaseSource()
    {
        _captured = false;
        RenderTarget2D? target = Interlocked.Exchange(ref _source, null);
        if (Main.dedServ || target is null || target.IsDisposed)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!target.IsDisposed)
                target.Dispose();
        });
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
