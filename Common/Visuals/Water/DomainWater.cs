using System.Threading;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals.Water;

public static partial class DomainWater
{
    private const string SourceOwner = "WeepForTheDeparted.WaterReflection.Source";
    private static RenderTarget2D? _source;
    private static bool _captured;
    private static Vector2 _captureScreenPosition;

    internal static bool HasWaterline => NihilityDomainSystem.HasWaterline;

    internal static float WaterlineWorldY => NihilityDomainSystem.WaterlineWorldY;

    internal static float ProjectWaterlineUV(
        float waterlineWorldY,
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        if (screenSize.Y <= 0f)
            return NihilityDomainVisualTuning.HorizonY;
        var projected = Vector2.Transform(
            new Vector2(screenSize.X * 0.5f, waterlineWorldY - screenPosition.Y),
            matrix
        );
        return projected.Y / screenSize.Y;
    }

    internal static float ProjectWaterlineUV(
        in DomainPresentationFrame frame,
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    ) =>
        frame.HasWaterline
            ? ProjectWaterlineUV(frame.WaterlineWorldY, screenPosition, screenSize, matrix)
            : NihilityDomainVisualTuning.HorizonY;

    internal static float ProjectWaterlineUV(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        DomainPresentationFrame frame = DomainPresentation.ResolveFrame();
        return ProjectWaterlineUV(in frame, screenPosition, screenSize, matrix);
    }

    internal static void Load()
    {
        On_Main.CheckMonoliths += CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += DrawCapturedPlayerLayers;
        LoadWake();
    }

    internal static void Unload()
    {
        On_Main.CheckMonoliths -= CaptureBeforeWorld;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= DrawCapturedPlayerLayers;
        ResetWorld();
        UnloadWake();
    }

    internal static void PostDrawTiles()
    {
        NihilityDomainRender.DrawForegroundWater(Main.spriteBatch);
        if (DomainPresentation.ResolveFrame().OverTilesOpacity <= 0.005f)
            CompositeAfterTerrain();
    }

    internal static void Update(in DomainPresentationFrame frame)
    {
        UpdateWakes(in frame);
        Player player = Main.LocalPlayer;
        if (Main.gameMenu || !player.active || player.dead || player.ghost)
        {
            ResetReflectionWorld();
            return;
        }

        NaughtParticleReflection.Prune();
        NaughtDustReflection.Prune();
        if (!IsDomainReflectionActive(in frame))
            ReleaseSource();
    }

    internal static void PreDraw() => PreDrawWake();

    internal static void ResetWorld()
    {
        ResetReflectionWorld();
        ResetWakes();
    }

    internal static void BindBlackHoleWaterParams(
        Effect shader,
        Vector2 screenSize,
        Matrix viewMatrix
    )
    {
        BindWakeState(shader);
        UltWaterImpulse.BindToShader(shader, screenSize, viewMatrix);
    }

    internal static Dust SpawnReflectedDust(
        int owner,
        Vector2 position,
        int type,
        Vector2? velocity = null,
        int alpha = 0,
        Color color = default,
        float scale = 1f
    ) => NaughtDustReflection.Spawn(owner, position, type, velocity, alpha, color, scale);

    private static void ResetReflectionWorld()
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

    private static bool IsDomainReflectionActive(in DomainPresentationFrame frame) =>
        frame.IsDomainActive
        && frame.RevealOpacity > NihilityDomainVisualTuning.VisibilityThreshold;

    private static bool CanReflect(in DomainPresentationFrame frame) =>
        !Main.gameMenu
        && IsDomainReflectionActive(in frame)
        && Main.LocalPlayer.active
        && !Main.LocalPlayer.dead
        && !Main.LocalPlayer.ghost;
}
