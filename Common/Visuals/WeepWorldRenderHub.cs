using ChrysosLib.Rendering;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepProjectileBucket = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileBucket;
using WeepProjectileSnapshot = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileSnapshot;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Single client ModSystem owning all ChrysosWorldRender pass registrations,
/// symmetric unregistrations, and a unified per-tick active-projectile bucket scan.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WeepWorldRenderHub : ModSystem
{
    public override void Load()
    {
        Ult3DRenderHandle.SetLogger(Mod.Logger);
        RegisterTilePasses();
        RegisterPlayerAndInfernoPasses();
        WeepEntityChainSystem.Load();
        DomainWater.Load();
        RainbladeFlowerSystem.Load();
    }

    private static void RegisterTilePasses()
    {
        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeTiles,
            NihilityDomainRender.DrawBeforeTiles,
            isActive: static () => DomainPresentation.ResolveFrame().HasBeforeTilesLayer,
            weight: 1.1f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDismemberRender.CapturePendingActors,
            isActive: static () =>
                !Main.gameMenu
                && (NihilityDismember.Targets.Count > 0 || NihilityDismember.Actors.Count > 0),
            weight: 0f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDomainRender.DrawNPCsOverTiles,
            isActive: static () => DomainPresentation.ResolveFrame().HasOverTilesLayer,
            weight: 1.1f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            OctoboltPortalRenderSystem.DrawMiniDomainPortals,
            isActive: static () => OctoboltPortalRenderSystem.HasAnyPortalBackground(),
            weight: 1.15f
        );
    }

    private static void RegisterBeforePlayerPasses()
    {
        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            NaughtSlashRenderSystem.DrawFarPass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.05f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            OctoboltPortalRenderSystem.DrawRiftForegrounds,
            isActive: static () => OctoboltPortalRenderSystem.HasAnyForegroundRift(),
            weight: 1.20f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            Ult3DRenderHandle.DrawBeforePlayers,
            isActive: static () =>
                !Main.gameMenu && WeepVisualFrameBuckets.ActiveUltScenes.Count > 0,
            weight: 1.2f
        );
    }

    private static void RegisterPlayerAndInfernoPasses()
    {
        RegisterBeforePlayerPasses();

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearSlashPass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.00f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearBladePass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.08f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            Ult3DRenderHandle.DrawAfterPlayers,
            isActive: static () =>
                !Main.gameMenu && WeepVisualFrameBuckets.ActiveUltScenes.Count > 0,
            weight: 1.2f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            OctoboltPortalRenderSystem.DrawCasterImpactVignette,
            isActive: static () => OctoboltPortalRenderSystem.GetLocalVignetteAlpha() > 0.01f,
            weight: 2.5f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeInfernoRings,
            CrimsonKnotDrawAdapter.Draw,
            isActive: static () => !Main.gameMenu,
            weight: 2.0f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            RainbladeFlowerSystem.DrawAfterDust,
            isActive: RainbladeFlowerSystem.HasAnyDrawable,
            weight: 1.5f
        );

        ChrysosWorldRender.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            DomainAtmosphereSystem.Draw,
            isActive: DomainAtmosphereSystem.HasWork,
            weight: DomainAtmosphereTuning.PassWeight
        );
    }

    public override void Unload()
    {
        UnregisterTilePasses();
        UnregisterOtherPasses();
        WeepEntityChainSystem.Unload();
        DomainWater.Unload();
        DomainAtmosphereSystem.Unload();
        NihilityAfterimageRenderer.ResetState();
        RainbladeFlowerSystem.Unload();
        NihilityDismemberRender.ResetSession();
        ScreenBreakFinisherSystem.ClearAll();
        DomainPresentation.ClearBreakState();
        WeepVisualFrameBuckets.ClearAll();
        OctoboltPortalRenderSystem.ClearFrameBuckets();
        NaughtSlashRenderSystem.ClearAll();
        Ult3DRenderHandle.DisposeAllResources();
        Ult3DRenderHandle.SetLogger(null);
    }

    private static void UnregisterTilePasses()
    {
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforeTiles,
            NihilityDomainRender.DrawBeforeTiles
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDismemberRender.CapturePendingActors
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDomainRender.DrawNPCsOverTiles
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            OctoboltPortalRenderSystem.DrawMiniDomainPortals
        );
    }

    private static void UnregisterOtherPasses()
    {
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            NaughtSlashRenderSystem.DrawFarPass
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            OctoboltPortalRenderSystem.DrawRiftForegrounds
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            Ult3DRenderHandle.DrawBeforePlayers
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearSlashPass
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearBladePass
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            Ult3DRenderHandle.DrawAfterPlayers
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            OctoboltPortalRenderSystem.DrawCasterImpactVignette
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforeInfernoRings,
            CrimsonKnotDrawAdapter.Draw
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            RainbladeFlowerSystem.DrawAfterDust
        );
        ChrysosWorldRender.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            DomainAtmosphereSystem.Draw
        );
    }

    public override void PostDrawTiles()
    {
        NihilityDomainRender.DrawForegroundWater(Main.spriteBatch);
        DomainWater.PostDrawTiles();
    }

    private static void ResetVisualSession()
    {
        ScreenBreakFinisherSystem.ClearAll();
        DomainPresentation.ClearBreakState();
        WeepVisualFrameBuckets.ClearAll();
        OctoboltPortalRenderSystem.ClearFrameBuckets();
        NaughtSlashRenderSystem.ClearAll();
        DomainWater.ResetWorld();
        DomainAtmosphereSystem.Reset();
        NihilityAfterimageRenderer.ResetState();
        RainbladeFlowerSystem.Reset();
        WeepEntityChainSystem.Reset();
        NihilityDismemberRender.ResetSession();
    }

    public override void OnWorldLoad() => ResetVisualSession();

    public override void OnWorldUnload()
    {
        ResetVisualSession();
        Ult3DRenderHandle.ResetSessionHealth();
    }

    public override void ClearWorld() => OnWorldUnload();

    public override void PostUpdateProjectiles()
    {
        NaughtSlashRenderSystem.UpdateLingering();
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
        {
            WeepVisualFrameBuckets.ClearAll();
            OctoboltPortalRenderSystem.ClearFrameBuckets();
            DomainPresentation.ClearBreakState();
            NihilityDismember.ResetSession();
            NihilityDismemberRender.ResetSession();
        }
        else
        {
            RefreshProjectileBuckets();
        }

        DomainPresentationFrame domainFrame = DomainPresentation.ResolveFrame();
        DomainAtmosphereSystem.Update();
        DomainWater.Update(in domainFrame);
        RainbladeFlowerSystem.Update();
        WeepDualFieldDistortionSystem.Update();
        WeepEntityChainSystem.Update();
    }

    private static void RefreshProjectileBuckets()
    {
        WeepVisualFrameBuckets.Clear();
        OctoboltPortalRenderSystem.ClearFrameBuckets();
        if (Main.gameMenu)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
            AddProjectile(Main.projectile[i]);
    }

    private static void AddProjectile(Projectile projectile)
    {
        if (!projectile.active)
            return;

        ModProjectile? modProj = projectile.ModProjectile;
        if (modProj is null)
            return;

        WeepProjectileBucket kind = modProj switch
        {
            IRiftRenderable => WeepProjectileBucket.Rift,
            ICycleSlashRenderable => WeepProjectileBucket.CycleSlash,
            INaughtSwingRenderable => WeepProjectileBucket.Swing,
            INaughtMirrorRenderable => WeepProjectileBucket.Mirror,
            IUltSceneProvider => WeepProjectileBucket.Ultimate,
            _ => WeepProjectileBucket.None,
        };
        if (kind == WeepProjectileBucket.None)
            return;

        Player? owner = modProj switch
        {
            INaughtSwingRenderable swing => swing.RenderOwner,
            INaughtMirrorRenderable mirror => mirror.RenderOwner,
            IUltSceneProvider ult => ult.RenderOwner,
            _ => null,
        };
        var snapshot = new WeepProjectileSnapshot(
            kind,
            projectile.active,
            owner != null,
            owner?.active ?? false,
            owner?.dead ?? false,
            owner?.ghost ?? false,
            owner == null || WeepVisualHost.CanPresentPlayer(owner)
        );
        switch (WeepProjectileBucketClassifier.Classify(snapshot))
        {
            case WeepProjectileBucket.Rift:
                OctoboltPortalRenderSystem.AddRift((IRiftRenderable)modProj);
                break;
            case WeepProjectileBucket.CycleSlash:
                OctoboltPortalRenderSystem.AddCycleSlash((ICycleSlashRenderable)modProj);
                break;
            case WeepProjectileBucket.Swing:
                WeepVisualFrameBuckets.AddSwing((INaughtSwingRenderable)modProj);
                break;
            case WeepProjectileBucket.Mirror:
                WeepVisualFrameBuckets.AddMirror((INaughtMirrorRenderable)modProj);
                break;
            case WeepProjectileBucket.Ultimate:
                var ultimate = (IUltSceneProvider)modProj;
                ultimate.SyncScene();
                WeepVisualFrameBuckets.AddUltScene(ultimate.Scene);
                break;
        }
    }
}
