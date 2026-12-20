using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;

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
    private static readonly List<NaughtHeldSwing> ActiveSwingsScratch = new(8);
    private static readonly List<NaughtSlashVisual> ActiveMirrorsScratch = new(16);
    private static readonly List<SlashedDreamUltimate> ActiveUltsScratch = new(4);

    internal static IReadOnlyList<OctoboltCrossRift> ActiveRifts => ActiveRiftsScratch;
    internal static IReadOnlyList<NaughtCycleSlash> ActiveCycleSlashes => ActiveCycleSlashesScratch;
    internal static IReadOnlyList<NaughtHeldSwing> ActiveSwings => ActiveSwingsScratch;
    internal static IReadOnlyList<NaughtSlashVisual> ActiveMirrors => ActiveMirrorsScratch;
    internal static IReadOnlyList<SlashedDreamUltimate> ActiveUlts => ActiveUltsScratch;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        RegisterTilePasses();
        RegisterPlayerAndInfernoPasses();
    }

    private static void RegisterTilePasses()
    {
        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeTiles,
            NihilityDomainRender.DrawBeforeTiles,
            isActive: static () =>
                !Main.dedServ
                && (
                    ScreenBreakFinisherSystem.IsHoldingDomainFull()
                    || (
                        NihilityDomainSystem.IsDomainActive
                        && NihilityDomainSystem.DomainIntensity > 0.005f
                    )
                ),
            weight: 1.1f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDismemberRender.CapturePendingActors,
            isActive: static () =>
                !Main.dedServ
                && !Main.gameMenu
                && (NihilityDismember.Targets.Count > 0 || NihilityDismember.Actors.Count > 0),
            weight: 0f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            NihilityDomainRender.DrawNPCsOverTiles,
            isActive: static () =>
                !Main.dedServ
                && (
                    ScreenBreakFinisherSystem.IsHoldingDomainFull()
                    || NihilityDomainSystem.WorldDarkenAmount > 0.005f
                ),
            weight: 1.1f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.NPCsOverTiles,
            OctoboltPortalRenderSystem.DrawMiniDomainPortals,
            isActive: static () =>
                !Main.dedServ && OctoboltPortalRenderSystem.HasAnyPortalBackground(),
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
            isActive: static () =>
                !Main.dedServ && OctoboltPortalRenderSystem.HasAnyForegroundRift(),
            weight: 1.20f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforePlayers,
            Ult3DRenderHandle.DrawBeforePlayers,
            isActive: static () => !Main.gameMenu && !Main.dedServ && ActiveUltsScratch.Count > 0,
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
            isActive: static () => !Main.gameMenu && !Main.dedServ && ActiveUltsScratch.Count > 0,
            weight: 1.2f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.AfterPlayers,
            OctoboltPortalRenderSystem.DrawCasterImpactVignette,
            isActive: static () =>
                !Main.dedServ && OctoboltPortalRenderSystem.GetLocalVignetteAlpha() > 0.01f,
            weight: 2.5f
        );

        ChrysosWorldRenderSystem.RegisterWorldPass(
            ChrysosWorldRenderPass.BeforeInfernoRings,
            DrawCrimsonKnots,
            isActive: static () => !Main.gameMenu && !Main.dedServ,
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
            ScreenBreakFinisherSystem.DrawAfterDust,
            isActive: ScreenBreakFinisherSystem.HasAnyDrawable,
            weight: 2.0f
        );
    }

    public override void Unload()
    {
        UnregisterTilePasses();
        UnregisterOtherPasses();
        ScreenBreakFinisherSystem.ClearAll();
        ClearBuckets();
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
            DrawCrimsonKnots
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            RainbladeFlowerSystem.DrawAfterDust
        );
        ChrysosWorldRenderSystem.UnregisterWorldPass(
            ChrysosWorldRenderPass.AfterDust,
            ScreenBreakFinisherSystem.DrawAfterDust
        );
    }

    public override void OnWorldLoad()
    {
        ScreenBreakFinisherSystem.ClearAll();
        ClearBuckets();
        NaughtSlashRenderSystem.ClearAll();
    }

    public override void OnWorldUnload()
    {
        ScreenBreakFinisherSystem.ClearAll();
        ClearBuckets();
        NaughtSlashRenderSystem.ClearAll();
        Ult3DRenderHandle.ResetSessionHealth();
    }

    public override void ClearWorld() => OnWorldLoad();

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        NaughtSlashRenderSystem.UpdateLingering();
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        if (Main.gameMenu)
        {
            ClearBuckets();
            NihilityDismember.ResetSession();
            return;
        }

        RefreshProjectileBuckets();
    }

    private static void ClearBuckets()
    {
        ActiveRiftsScratch.Clear();
        ActiveCycleSlashesScratch.Clear();
        ActiveSwingsScratch.Clear();
        ActiveMirrorsScratch.Clear();
        ActiveUltsScratch.Clear();
    }

    private static void RefreshProjectileBuckets()
    {
        ClearBuckets();
        if (Main.gameMenu)
            return;

        int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
        int cycleSlashType = ModContent.ProjectileType<NaughtCycleSlash>();
        int swingType = ModContent.ProjectileType<NaughtHeldSwing>();
        int visualType = ModContent.ProjectileType<NaughtSlashVisual>();
        int ultType = ModContent.ProjectileType<SlashedDreamUltimate>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active)
                continue;

            int type = p.type;
            if (type == riftType && p.ModProjectile is OctoboltCrossRift rift)
            {
                ActiveRiftsScratch.Add(rift);
            }
            else if (type == cycleSlashType && p.ModProjectile is NaughtCycleSlash cycleSlash)
            {
                ActiveCycleSlashesScratch.Add(cycleSlash);
            }
            else if (
                type == swingType
                && p.ModProjectile is NaughtHeldSwing swing
                && swing.Owner != null
                && swing.Owner.active
                && DomainNet.CanPresent(swing.Owner)
            )
            {
                ActiveSwingsScratch.Add(swing);
            }
            else if (
                type == visualType
                && p.ModProjectile is NaughtSlashVisual visual
                && (visual.Owner == null || DomainNet.CanPresent(visual.Owner))
            )
            {
                ActiveMirrorsScratch.Add(visual);
            }
            else if (
                type == ultType
                && p.ModProjectile is SlashedDreamUltimate ult
                && ult.Owner != null
                && DomainNet.CanPresent(ult.Owner)
                && ult.Owner.active
                && !ult.Owner.dead
                && !ult.Owner.ghost
            )
            {
                ActiveUltsScratch.Add(ult);
            }
        }
    }

    private static void DrawCrimsonKnots(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.gameMenu || Main.dedServ)
            return;

        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            CrimsonKnotGlobalNpc.DrawAllKnots(spriteBatch, Main.screenPosition);
        }
        finally
        {
            spriteBatch.End();
        }
    }
}
