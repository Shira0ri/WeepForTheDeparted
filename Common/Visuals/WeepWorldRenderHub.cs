using System.Collections.Generic;
using ChrysosLib.Rendering;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Projectiles;
using WeepProjectileBucket = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileBucket;
using WeepProjectileSnapshot = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileSnapshot;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Single client ModSystem owning all ChrysosWorldRenderSystem pass registrations,
/// symmetric unregistrations, and a unified per-tick active-projectile bucket scan.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WeepWorldRenderHub : ModSystem
{
    private static readonly List<OctoboltCrossRift> ActiveRiftsScratch = new(8);
    private static readonly List<NaughtCycleSlash> ActiveCycleSlashesScratch = new(8);
    private static readonly List<INaughtSwingRenderable> ActiveSwingsScratch = new(8);
    private static readonly List<INaughtMirrorRenderable> ActiveMirrorsScratch = new(16);
    private static readonly List<Ult3DScene> ActiveUltScenesScratch = new(4);
    private static int cachedRiftType = -1;
    private static int cachedCycleSlashType = -1;
    private static int cachedSwingType = -1;
    private static int cachedMirrorType = -1;
    private static int cachedUltType = -1;

    internal static IReadOnlyList<OctoboltCrossRift> ActiveRifts => ActiveRiftsScratch;
    internal static IReadOnlyList<NaughtCycleSlash> ActiveCycleSlashes => ActiveCycleSlashesScratch;
    internal static IReadOnlyList<INaughtSwingRenderable> ActiveSwings => ActiveSwingsScratch;
    internal static IReadOnlyList<INaughtMirrorRenderable> ActiveMirrors => ActiveMirrorsScratch;
    internal static IReadOnlyList<Ult3DScene> ActiveUltScenes => ActiveUltScenesScratch;

    public override void Load()
    {
        RegisterTilePasses();
        RegisterPlayerAndInfernoPasses();
        WeepEntityChainSystem.Load();
        DomainWater.Load();
        RainbladeFlowerSystem.Load();
    }

    private static void RegisterTilePasses()
    {
        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeTiles,
            NihilityDomainRender.DrawBeforeTiles,
            isActive: static () => DomainPresentation.ResolveFrame().HasBeforeTilesLayer,
            weight: 1.1f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDismemberRender.CapturePendingActors,
            isActive: static () =>
                !Main.gameMenu
                && (NihilityDismember.Targets.Count > 0 || NihilityDismember.Actors.Count > 0),
            weight: 0f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDomainRender.DrawNPCsOverTiles,
            isActive: static () => DomainPresentation.ResolveFrame().HasOverTilesLayer,
            weight: 1.1f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            OctoboltPortalRenderSystem.DrawMiniDomainPortals,
            isActive: static () => OctoboltPortalRenderSystem.HasAnyPortalBackground(),
            weight: 1.15f
        );
    }

    private static void RegisterBeforePlayerPasses()
    {
        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            NaughtSlashRenderSystem.DrawFarPass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.05f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            OctoboltPortalRenderSystem.DrawRiftForegrounds,
            isActive: static () => OctoboltPortalRenderSystem.HasAnyForegroundRift(),
            weight: 1.20f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            Ult3DRenderHandle.DrawBeforePlayers,
            isActive: static () => !Main.gameMenu && ActiveUltScenesScratch.Count > 0,
            weight: 1.2f
        );
    }

    private static void RegisterPlayerAndInfernoPasses()
    {
        RegisterBeforePlayerPasses();

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearSlashPass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.00f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearBladePass,
            isActive: NaughtSlashRenderSystem.HasAnyDrawable,
            weight: 1.08f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            Ult3DRenderHandle.DrawAfterPlayers,
            isActive: static () => !Main.gameMenu && ActiveUltScenesScratch.Count > 0,
            weight: 1.2f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            OctoboltPortalRenderSystem.DrawCasterImpactVignette,
            isActive: static () => OctoboltPortalRenderSystem.GetLocalVignetteAlpha() > 0.01f,
            weight: 2.5f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeInfernoRings,
            CrimsonKnotDrawAdapter.Draw,
            isActive: static () => !Main.gameMenu,
            weight: 2.0f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            RainbladeFlowerSystem.DrawAfterDust,
            isActive: RainbladeFlowerSystem.HasAnyDrawable,
            weight: 1.5f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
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
        ScreenBreakFinisherSystem.ClearAll();
        DomainPresentation.ClearBreakState();
        ClearBuckets();
        cachedRiftType =
            cachedCycleSlashType =
            cachedSwingType =
            cachedMirrorType =
            cachedUltType =
                -1;
        NaughtSlashRenderSystem.ClearAll();
        Ult3DRenderHandle.DisposeAllResources();
    }

    private static void UnregisterTilePasses()
    {
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforeTiles,
            NihilityDomainRender.DrawBeforeTiles
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDismemberRender.CapturePendingActors
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDomainRender.DrawNPCsOverTiles
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            OctoboltPortalRenderSystem.DrawMiniDomainPortals
        );
    }

    private static void UnregisterOtherPasses()
    {
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            NaughtSlashRenderSystem.DrawFarPass
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            OctoboltPortalRenderSystem.DrawRiftForegrounds
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            Ult3DRenderHandle.DrawBeforePlayers
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearSlashPass
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            NaughtSlashRenderSystem.DrawNearBladePass
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            Ult3DRenderHandle.DrawAfterPlayers
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            OctoboltPortalRenderSystem.DrawCasterImpactVignette
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.BeforeInfernoRings,
            CrimsonKnotDrawAdapter.Draw
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            RainbladeFlowerSystem.DrawAfterDust
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            DomainAtmosphereSystem.Draw
        );
    }

    public override void PostDrawTiles() => DomainWater.PostDrawTiles();

    private static void ResetVisualSession()
    {
        ScreenBreakFinisherSystem.ClearAll();
        DomainPresentation.ClearBreakState();
        ClearBuckets();
        NaughtSlashRenderSystem.ClearAll();
        DomainWater.ResetWorld();
        DomainAtmosphereSystem.Reset();
        NihilityAfterimageRenderer.ResetState();
        RainbladeFlowerSystem.Reset();
        WeepEntityChainSystem.Reset();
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
            ClearBuckets();
            DomainPresentation.ClearBreakState();
            NihilityDismember.ResetSession();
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

    private static void ClearBuckets()
    {
        ActiveRiftsScratch.Clear();
        ActiveCycleSlashesScratch.Clear();
        ActiveSwingsScratch.Clear();
        ActiveMirrorsScratch.Clear();
        ActiveUltScenesScratch.Clear();
    }

    private static void RefreshProjectileBuckets()
    {
        ClearBuckets();
        if (Main.gameMenu)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
            AddProjectile(Main.projectile[i]);
    }

    private static void AddProjectile(Projectile projectile)
    {
        if (!projectile.active)
            return;

        var kind = GetProjectileKind(projectile);
        if (kind == WeepProjectileBucket.None)
            return;

        Player? owner = projectile.ModProjectile switch
        {
            NaughtHeldSwing swing => swing.Owner,
            NaughtSlashVisual visual => visual.Owner,
            SlashedDreamUltimate ult => ult.Owner,
            _ => null,
        };
        var snapshot = new WeepProjectileSnapshot(
            kind,
            projectile.active,
            owner != null,
            owner?.active ?? false,
            owner?.dead ?? false,
            owner?.ghost ?? false,
            owner == null || DomainNet.CanPresent(owner)
        );
        switch (WeepProjectileBucketClassifier.Classify(snapshot))
        {
            case WeepProjectileBucket.Rift:
                ActiveRiftsScratch.Add((OctoboltCrossRift)projectile.ModProjectile);
                break;
            case WeepProjectileBucket.CycleSlash:
                ActiveCycleSlashesScratch.Add((NaughtCycleSlash)projectile.ModProjectile);
                break;
            case WeepProjectileBucket.Swing:
                ActiveSwingsScratch.Add((NaughtHeldSwing)projectile.ModProjectile);
                break;
            case WeepProjectileBucket.Mirror:
                ActiveMirrorsScratch.Add((NaughtSlashVisual)projectile.ModProjectile);
                break;
            case WeepProjectileBucket.Ultimate:
                var ultimate = (SlashedDreamUltimate)projectile.ModProjectile;
                ultimate.SyncScene();
                ActiveUltScenesScratch.Add(ultimate.Scene);
                break;
        }
    }

    private static void EnsureProjectileTypesCached()
    {
        if (cachedRiftType >= 0)
            return;
        cachedRiftType = ModContent.ProjectileType<OctoboltCrossRift>();
        cachedCycleSlashType = ModContent.ProjectileType<NaughtCycleSlash>();
        cachedSwingType = ModContent.ProjectileType<NaughtHeldSwing>();
        cachedMirrorType = ModContent.ProjectileType<NaughtSlashVisual>();
        cachedUltType = ModContent.ProjectileType<SlashedDreamUltimate>();
    }

    private static WeepProjectileBucket GetProjectileKind(Projectile p)
    {
        EnsureProjectileTypesCached();
        if (p.type == cachedRiftType && p.ModProjectile is OctoboltCrossRift)
            return WeepProjectileBucket.Rift;
        if (p.type == cachedCycleSlashType && p.ModProjectile is NaughtCycleSlash)
            return WeepProjectileBucket.CycleSlash;
        if (p.type == cachedSwingType && p.ModProjectile is NaughtHeldSwing)
            return WeepProjectileBucket.Swing;
        if (p.type == cachedMirrorType && p.ModProjectile is NaughtSlashVisual)
            return WeepProjectileBucket.Mirror;
        if (p.type == cachedUltType && p.ModProjectile is SlashedDreamUltimate)
            return WeepProjectileBucket.Ultimate;
        return WeepProjectileBucket.None;
    }
}
