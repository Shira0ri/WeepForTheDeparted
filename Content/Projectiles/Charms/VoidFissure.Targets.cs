using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class VoidFissure
{
    private static NPC? FindNearestBoss(Vector2 origin, float maxRange)
    {
        NPC? best = null;
        float bestDistSq = maxRange * maxRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.immortal || npc.lifeMax <= 5)
                continue;

            bool isBoss =
                npc.boss
                || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
                || (
                    npc.realLife >= 0
                    && npc.realLife < Main.maxNPCs
                    && Main.npc[npc.realLife].active
                    && (
                        Main.npc[npc.realLife].boss
                        || NPCID.Sets.ShouldBeCountedAsBoss[Main.npc[npc.realLife].type]
                    )
                );
            if (!isBoss)
                continue;

            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    private static bool IsValidCrowdControlTarget(NPC npc)
    {
        if (
            npc.boss
            || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
            || npc.townNPC
            || npc.isLikeATownNPC
            || npc.immortal
            || npc.type == NPCID.TargetDummy
            || npc.lifeMax <= 5
        )
            return false;

        if (npc.knockBackResist <= 0f)
            return false;

        // Multi-segment worm safety: never pull body/tail segments or any segment of a boss worm
        if (npc.realLife >= 0)
        {
            if (npc.realLife != npc.whoAmI || npc.realLife >= Main.maxNPCs)
                return false;

            NPC head = Main.npc[npc.realLife];
            if (!head.active || head.boss || NPCID.Sets.ShouldBeCountedAsBoss[head.type])
                return false;
        }

        return true;
    }

    private void ApplyVortexPull(NPC npc, float dist)
    {
        if (dist > CoreHoldRadius)
        {
            Vector2 dir = (anchorCenter - npc.Center) / dist;
            var tangent = new Vector2(-dir.Y, dir.X);
            float proximity = 1f - MathHelper.Clamp(dist / PullRadius, 0f, 1f);
            float pullSpeed = MathHelper.Lerp(1.6f, 4.6f, proximity);
            float swirlSpeed = 1.25f * proximity;
            float kbFactor = MathHelper.Clamp(npc.knockBackResist, 0.35f, 1f);

            Vector2 desiredVel = dir * (pullSpeed * kbFactor) + tangent * swirlSpeed;
            npc.velocity = Vector2.Lerp(npc.velocity, desiredVel, 0.14f);
        }
        else
        {
            npc.velocity *= 0.82f;
        }
    }

    private static void ApplyMovementSlow(NPC npc)
    {
        Vector2 moveDelta = npc.position - npc.oldPosition;
        if (moveDelta.LengthSquared() < 1600f)
        {
            npc.position.X -= moveDelta.X * SlowRatio;
            if (npc.noGravity)
            {
                npc.position.Y -= moveDelta.Y * SlowRatio;
            }
        }
    }

    private void StrikePortalTarget(NPC npc, NaughtPlayer? naughtPlayer, Vector2 hitPos)
    {
        int strikeDamage =
            naughtPlayer != null
                ? naughtPlayer.GetNaughtAbilityDamage(WeepBalance.Active.VoidHorizonDamageMult)
                : Math.Max(1, Projectile.damage);

        if (naughtPlayer != null)
        {
            Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
            naughtPlayer.StrikeNPC(
                npc,
                strikeDamage,
                hitDirection: 0,
                crit: null,
                knockBack: 0f,
                sourceProj: Projectile,
                isUltimate: true
            );
        }
        else
        {
            npc.SimpleStrikeNPC(strikeDamage, 0, false, 0f, WeepCompatibility.TrueMelee);
        }

        if (naughtPlayer != null)
        {
            WeepCueRouter.Emit(naughtPlayer, WeepCueId.VoidFissureStrike, hitPos);
            if (npc.active)
                AttributedNpcDebuffSystem.Apply(naughtPlayer.Player, npc, BuffID.Slow, 120);
        }

        if (!Main.dedServ)
            PresentStrikeSparksClient(hitPos);
    }

    internal static void PresentStrikeSparksClient(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        WeepParticles.Spawn<VoidSparkPrt>(
            pos,
            Main.rand.NextVector2Circular(3f, 3f),
            new Color(238, 26, 56),
            0.72f
        );
    }
}
