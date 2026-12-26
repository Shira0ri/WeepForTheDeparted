using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems;

/// <summary>
/// Token-scoped single-player time-stop controller for Slashed Dream Ultimate.
/// Suspends liquid flow, hotbar scrolling, NPC AI/DoTs, and non-exempt projectiles.
/// </summary>
public sealed class NihilityTimeStopSystem : ModSystem
{
    private static readonly HashSet<string> activeTokens = new(StringComparer.Ordinal);
    private static int[]? exemptProjectileTypes;

    public static bool IsFrozen => Main.netMode == NetmodeID.SinglePlayer && activeTokens.Count > 0;

    public static void Enter(string token)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || string.IsNullOrEmpty(token))
            return;

        activeTokens.Add(token);
    }

    public static void Exit(string token)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || string.IsNullOrEmpty(token))
            return;

        if (activeTokens.Remove(token) && activeTokens.Count == 0)
            ResumeAllEntities();
    }

    public static void ClearAll()
    {
        if (activeTokens.Count == 0)
            return;

        activeTokens.Clear();
        ResumeAllEntities();
    }

    private static void ResumeAllEntities()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                npc != null
                && npc.active
                && npc.TryGetGlobalNPC<NihilityTimeStopNpc>(out var stasis)
                && stasis.IsSuspended
            )
                stasis.Restore(npc);
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (
                projectile != null
                && projectile.active
                && projectile.TryGetGlobalProjectile<GlobalProjectiles.NihilityTimeStopProjectile>(
                    out var projStasis
                )
                && projStasis.IsFrozen
            )
                projStasis.Restore(projectile);
        }
    }

    public static bool IsProjectileExempt(Projectile projectile)
    {
        if (projectile == null || !projectile.active)
            return false;

        exemptProjectileTypes ??=
        [
            ModContent.ProjectileType<SlashedDreamUltimate>(),
            ModContent.ProjectileType<NaughtHeldSwing>(),
            ModContent.ProjectileType<NaughtSlashVisual>(),
            ModContent.ProjectileType<NaughtDash>(),
            ModContent.ProjectileType<NaughtDashTrail>(),
            ModContent.ProjectileType<NaughtClone>(),
            ModContent.ProjectileType<OctoboltCrossRift>(),
            ModContent.ProjectileType<MirageWeftThread>(),
            ModContent.ProjectileType<BloodLotusShockwave>(),
        ];

        int type = projectile.type;
        for (int i = 0; i < exemptProjectileTypes.Length; i++)
        {
            if (exemptProjectileTypes[i] == type)
                return true;
        }
        return false;
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Liquid.UpdateLiquid += HandleLiquidUpdate;
        On_Player.ScrollHotbar += HandleScrollHotbar;
        On_NPC.UpdateNPC += HandleNpcUpdate;
        On_NPC.AI += HandleNpcAi;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_Liquid.UpdateLiquid -= HandleLiquidUpdate;
            On_Player.ScrollHotbar -= HandleScrollHotbar;
            On_NPC.UpdateNPC -= HandleNpcUpdate;
            On_NPC.AI -= HandleNpcAi;
        }
        exemptProjectileTypes = null;
        ClearAll();
    }

    public override void ClearWorld() => ClearAll();

    public override void OnWorldUnload() => ClearAll();

    private static void HandleLiquidUpdate(On_Liquid.orig_UpdateLiquid orig)
    {
        if (IsFrozen)
            return;
        orig();
    }

    private static void HandleScrollHotbar(
        On_Player.orig_ScrollHotbar orig,
        Player self,
        int offset
    )
    {
        if (IsFrozen)
        {
            self.HotbarOffset = 0;
            self.changeItem = -1;
            return;
        }
        orig(self, offset);
    }

    private static void HandleNpcUpdate(On_NPC.orig_UpdateNPC orig, NPC self, int i)
    {
        // Intercept UpdateNPC directly so mods detouring NPCLoader.NPCAI (e.g. InnoVault/CWR)
        // and vanilla gravity/velocity integration cannot bypass single-player time-stop.
        if (self.active)
        {
            if (IsFrozen)
            {
                if (self.TryGetGlobalNPC<NihilityTimeStopNpc>(out var stasis))
                    stasis.Hold(self, compensateUpdateTick: false);
                else
                    self.velocity = Vector2.Zero;
                return;
            }

            if (
                self.TryGetGlobalNPC<NihilityTimeStopNpc>(out var suspended)
                && suspended.IsSuspended
            )
                suspended.Restore(self);
        }

        orig(self, i);
    }

    private static void HandleNpcAi(On_NPC.orig_AI orig, NPC self)
    {
        if (IsFrozen && self != null && self.active)
        {
            if (self.TryGetGlobalNPC<NihilityTimeStopNpc>(out var stasis))
                stasis.Hold(self);
            else
                self.velocity = Vector2.Zero;
            return;
        }

        orig(self);
    }
}
