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
    private static readonly NaughtReflectionSurface Surface = new();
    private static RenderTarget2D? _source;
    private static bool _captured;
    private static Vector2 _captureScreenPosition;

    public override void Load()
    {
        On_Main.CheckMonoliths += CaptureBeforeWorld;
        On_Player.Teleport += ResetAfterTeleport;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += DrawCapturedPlayerLayers;
    }

    public override void Unload()
    {
        On_Main.CheckMonoliths -= CaptureBeforeWorld;
        On_Player.Teleport -= ResetAfterTeleport;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= DrawCapturedPlayerLayers;
        ResetWorld();
    }

    public override void PostDrawTiles() => CompositeAfterTerrain();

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

        bool grounded =
            player.velocity.Y == 0f
            && Collision
                .TileCollision(
                    player.position,
                    Vector2.UnitY * NihilityDomainVisualTuning.GroundProbe,
                    player.width,
                    player.height,
                    fallThrough: player.controlDown,
                    fall2: player.controlDown,
                    gravDir: (int)player.gravDir
                )
                .Y < NihilityDomainVisualTuning.GroundProbe;
        Surface.Observe(
            player.Bottom,
            grounded,
            NihilityDomainSystem.DomainIntensity > NihilityDomainVisualTuning.VisibilityThreshold
        );
        NaughtParticleReflection.Prune();
        NaughtDustReflection.Prune();
        if (!Surface.IsActive)
            ReleaseSource();
    }

    private static void ResetWorld()
    {
        Surface.Reset();
        NaughtParticleReflection.Clear();
        NaughtDustReflection.Clear();
        ReleaseSource();
    }

    private static void ReleaseSource()
    {
        _captured = false;
        RenderTarget2D? target = _source;
        _source = null;
        if (target != null)
            Main.QueueMainThreadAction(target.Dispose);
    }

    private static bool CanReflect =>
        !Main.gameMenu
        && Surface.IsActive
        && Main.LocalPlayer.active
        && !Main.LocalPlayer.dead
        && !Main.LocalPlayer.ghost;
}
