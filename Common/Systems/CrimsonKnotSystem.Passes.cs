using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Systems;

public partial class CrimsonKnotSystem : ModSystem
{
    private static void UpdateCrucibleVisualHeatAndParticles(NaughtPlayer naughtPlayer)
    {
        if (Main.dedServ)
            return;

        UpdateCrucibleCloneHeat();
        if (
            NihilityTimeStopSystem.IsFrozen
            || naughtPlayer == null
            || !naughtPlayer.HasShadowCrucible
        )
            return;

        SpawnCrucibleAmbientParticles(ModContent.BuffType<ShadowCrucibleDebuff>());
    }

    private static void UpdateCrucibleCloneHeat()
    {
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        float radiusSq = WeepBalance.CrucibleRadius * WeepBalance.CrucibleRadius;
        for (int pIdx = 0; pIdx < Main.maxProjectiles; pIdx++)
        {
            Projectile p = Main.projectile[pIdx];
            if (!p.active || p.type != cloneType || p.ModProjectile is not NaughtClone clone)
                continue;

            clone.CrucibleActiveOverlapMax = 0;
            clone.CrucibleHasBurningTarget = false;
            var ownerNaught = clone.Owner?.GetModPlayer<NaughtPlayer>();
            if (ownerNaught == null || !ownerNaught.HasShadowCrucible)
                continue;

            ScanCloneCrucibleHeat(clone, p.Center, radiusSq);
        }
    }

    private static void ScanCloneCrucibleHeat(NaughtClone clone, Vector2 clonePos, float radiusSq)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                !ChrysosTargeting.IsDamageableEnemyTarget(npc)
                || Vector2.DistanceSquared(clonePos, npc.Hitbox.ClosestPointInRect(clonePos))
                    >= radiusSq
            )
                continue;

            NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
            if (
                anchor == null
                || !anchor.active
                || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            )
                continue;

            if (anchorData.CrucibleOverlapCount > clone.CrucibleActiveOverlapMax)
                clone.CrucibleActiveOverlapMax = anchorData.CrucibleOverlapCount;
            if (npc.lifeRegen < 0 || anchor.lifeRegen < 0)
                clone.CrucibleHasBurningTarget = true;
        }
    }

    private static void SpawnCrucibleAmbientParticles(int crucibleDebuffType)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            NPC? anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc);
            if (
                anchor == null
                || !anchor.active
                || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
                || (anchorData.CrucibleOverlapCount <= 0 && !anchor.HasBuff(crucibleDebuffType))
            )
                continue;

            SpawnCrucibleNpcMote(npc, anchor, anchorData.CrucibleOverlapCount);
        }
    }

    private static void SpawnCrucibleNpcMote(NPC npc, NPC anchor, int overlapCount)
    {
        bool isBurning = npc.lifeRegen < 0 || anchor.lifeRegen < 0;
        if (overlapCount > 0 && isBurning)
        {
            int chance = Math.Max(4, 14 - overlapCount * 3);
            if (!Main.rand.NextBool(chance))
                return;
            Vector2 pos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            var vel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                -Main.rand.NextFloat(1.1f, 2.4f)
            );
            Color col = Main.rand.NextBool() ? new Color(195, 55, 255) : new Color(255, 45, 95);
            WeepParticles.Spawn<VoidSparkPrt>(pos, vel, col, 0.65f + 0.1f * overlapCount);
        }
        else if (Main.rand.NextBool(18))
        {
            Vector2 pos =
                npc.position
                + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            var d = Dust.NewDustPerfect(
                pos,
                DustID.Shadowflame,
                -Vector2.UnitY * Main.rand.NextFloat(0.35f, 0.85f),
                130,
                default,
                0.85f
            );
            d.noGravity = true;
        }
    }
}
