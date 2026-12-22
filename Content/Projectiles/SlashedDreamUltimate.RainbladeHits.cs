using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void StrikePreemptiveRainbladeTargets(
        NaughtPlayer? naughtPlayer,
        int preDamage,
        float angle,
        ref int enemiesHit
    )
    {
        if (Owner == null)
            return;

        // 25% base damage forward slash; consumes 0 Knots and avoids main-hit Ruin/Tide charm procs
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (IsValidUltimateTarget(target))
            {
                float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
                if (dist < 1800f)
                {
                    if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
                    {
                        if (naughtPlayer != null)
                        {
                            naughtPlayer.StrikeNPC(
                                target,
                                preDamage,
                                LockedFacingDir,
                                crit: null,
                                knockBack: 2f,
                                sourceProj: Projectile,
                                isUltimate: true
                            );
                        }
                        else
                        {
                            target.SimpleStrikeNPC(
                                preDamage,
                                LockedFacingDir,
                                false,
                                2f,
                                WeepCompatibility.TrueMelee
                            );
                        }
                    }

                    SpawnPreemptiveImpactVisuals(
                        CasterProjectile.Slot(Projectile),
                        target.Center,
                        angle
                    );
                    enemiesHit++;
                }
            }
        }
    }

    private void AddPreemptiveRainbladeSeam(int preIndex, float angle, Vector2 cutCenter)
    {
        if (!Main.dedServ)
            ActiveSeams.Add(
                new UltCleaveSeam3D
                {
                    WorldCenter = cutCenter,
                    Angle = angle,
                    HalfLength = Main.screenWidth * 0.42f,
                    HalfWidth = 8.5f,
                    Seed = 0.13f * preIndex,
                    Age = 0,
                    MaxAge = 20,
                    PersistUntilSnap = false,
                }
            );
    }

    private void AddRainbladeSeam(int index, float angle, Vector2 cutCenter)
    {
        ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = cutCenter,
                Angle = angle,
                HalfLength = Main.screenWidth * 0.72f,
                HalfWidth = index == 3 ? 28f : 18f,
                Seed = 0.23f * index,
                Age = 0,
                MaxAge = 44,
                PersistUntilSnap = false,
            }
        );
    }

    private void ApplyRainbladeCameraRecoil(int index, NaughtPlayer? naughtPlayer)
    {
        if (Owner == null)
            return;

        if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            Vector2 recoilVec = index switch
            {
                1 => new Vector2(14f, 2f),
                2 => new Vector2(-12f, -15f),
                _ => new Vector2(16f, 22f),
            };
            naughtPlayer.AddUltCameraRecoil(recoilVec);
            naughtPlayer.PunchUltCameraZoom(index == 3 ? -0.45f : -0.28f);
        }
    }

    private void StrikeRainbladeTarget(
        NaughtPlayer? naughtPlayer,
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        int detonated,
        NPC target
    )
    {
        // Rainblade 1 & 2 deal 75% base + 100% knot bonus here (paired with 25% preemptive slash); Rainblade 3 deals 100% base + 100% knot bonus
        bool hasE3 = naughtPlayer != null && NaughtPlayer.HasEidolon3;
        float combinedBaseMult = hasE3 ? profile.E3RainbladeBaseMult : profile.RainbladeBaseMult;
        bool hasPreSplit = index <= 2;
        float rainbladeBaseMult = hasPreSplit ? combinedBaseMult * 0.75f : combinedBaseMult;
        float rainbladeKnotMult = hasE3 ? profile.E3RainbladeKnotMult : profile.RainbladeKnotMult;
        int strikeDamage = (int)(
            baseDamage * rainbladeBaseMult + detonated * baseDamage * rainbladeKnotMult
        );
        if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
        {
            if (naughtPlayer != null)
            {
                naughtPlayer.StrikeNPC(
                    target,
                    strikeDamage,
                    LockedFacingDir,
                    crit: null,
                    knockBack: 4f,
                    sourceProj: Projectile,
                    isUltimate: true
                );
            }
            else
            {
                target.SimpleStrikeNPC(
                    strikeDamage,
                    LockedFacingDir,
                    false,
                    4f,
                    WeepCompatibility.TrueMelee
                );
            }
        }
    }

    private void ApplyRainbladeTargetHit(
        NaughtPlayer? naughtPlayer,
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        NPC target,
        HashSet<int> uniqueKnotRoots,
        HashSet<int> cutRoots,
        float angle,
        ref int enemiesHit
    )
    {
        NPC root = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target;
        var knotNPC = root.GetGlobalNPC<CrimsonKnotGlobalNpc>();
        int detonated = uniqueKnotRoots.Add(root.whoAmI) ? knotNPC.DetonateKnots(3) : 0;
        totalKnotsDetonatedInUlt += detonated;
        if (detonated > 0 && naughtPlayer != null)
        {
            TryTriggerDepartedSiphon(naughtPlayer, target.Center, detonated);
        }

        if (naughtPlayer != null && naughtPlayer.HasBladesongRain && detonated > 0)
        {
            SpawnBladesongNeedles(naughtPlayer, profile, target, detonated);
        }

        StrikeRainbladeTarget(naughtPlayer, profile, index, baseDamage, detonated, target);

        if (
            naughtPlayer != null
            && (Main.netMode == NetmodeID.SinglePlayer || cutRoots.Add(root.whoAmI))
        )
            DismemberNet.TriggerGroup(naughtPlayer, CastId, target, angle, 240, 14);

        for (int d = 0; d < 12 + detonated * 6; d++)
        {
            int dustType = detonated > 0 ? DustID.CrimsonTorch : DustID.Shadowflame;
            Vector2 vel = Main.rand.NextVector2Circular(6f, 6f);
            var dust = NaughtDustReflection.Spawn(
                CasterProjectile.Slot(Projectile),
                target.Center,
                dustType,
                vel,
                100,
                default,
                1.5f
            );
            dust.noGravity = true;
        }

        enemiesHit++;
    }

    private void StrikeRainbladeTargets(
        NaughtPlayer? naughtPlayer,
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        HashSet<int> uniqueKnotRoots,
        HashSet<int> cutRoots,
        float angle,
        ref int enemiesHit
    )
    {
        if (Owner == null)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (IsValidUltimateTarget(target))
            {
                float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
                if (dist < 1800f)
                {
                    ApplyRainbladeTargetHit(
                        naughtPlayer,
                        profile,
                        index,
                        baseDamage,
                        target,
                        uniqueKnotRoots,
                        cutRoots,
                        angle,
                        ref enemiesHit
                    );
                }
            }
        }
    }

    private void SpawnRainbladeFallbackDust(int enemiesHit, Vector2 cutCenter, float angle)
    {
        if (!Main.dedServ && enemiesHit == 0)
        {
            SpawnRainbladeEmptyDust(cutCenter, angle);
        }
    }
}
