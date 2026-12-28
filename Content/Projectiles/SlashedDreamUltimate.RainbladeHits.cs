using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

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

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (UltimateStrikePlanner.IsValidUltimateTarget(target))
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

                    UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(
                        CasterProjectile.Slot(Projectile),
                        target.Center,
                        angle
                    );
                    enemiesHit++;
                }
            }
        }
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
        bool hasE3 = naughtPlayer != null && NaughtPlayer.HasEidolon3;
        int strikeDamage = UltimateStrikePlanner.ComputeRainbladeDamage(
            profile,
            index,
            baseDamage,
            detonated,
            hasE3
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

    internal static bool ShouldAwardKnotBonus(
        int targetWhoAmI,
        int anchorWhoAmI,
        bool anchorInStrikeSet,
        HashSet<int> uniqueKnotRoots
    ) =>
        UltimateStrikePlanner.ShouldAwardKnotBonus(
            targetWhoAmI,
            anchorWhoAmI,
            anchorInStrikeSet,
            uniqueKnotRoots
        );

    private bool IsAnchorInStrikeRange(NPC anchor) =>
        Owner != null
        && UltimateStrikePlanner.IsValidUltimateTarget(anchor)
        && Vector2.Distance(Owner.MountedCenter, anchor.Center) < 1800f;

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
        int detonated = ShouldAwardKnotBonus(
            target.whoAmI,
            root.whoAmI,
            IsAnchorInStrikeRange(root),
            uniqueKnotRoots
        )
            ? knotNPC.DetonateKnots(3)
            : 0;
        totalKnotsDetonatedInUlt += detonated;
        if (detonated > 0 && naughtPlayer != null)
            TryTriggerDepartedSiphon(naughtPlayer, target.Center, detonated);

        if (naughtPlayer != null && naughtPlayer.HasBladesongRain && detonated > 0)
            SpawnBladesongNeedles(naughtPlayer, profile, target, detonated);

        StrikeRainbladeTarget(naughtPlayer, profile, index, baseDamage, detonated, target);

        if (naughtPlayer != null && cutRoots.Add(root.whoAmI))
            DismemberNet.TriggerGroup(
                naughtPlayer,
                CastId,
                target,
                angle,
                240,
                14,
                RainbladeFlowerTuning.SeamIntensity
            );

        enemiesHit++;
    }

    private readonly List<int> strikeCandidatesScratch = new(32);
    private readonly List<int> strikeOrderedScratch = new(32);
    private readonly List<int> strikeSegmentsScratch = new(32);

    internal static void OrderStrikeTargetsAnchorsFirst(
        IReadOnlyList<int> candidates,
        Func<int, int> resolveAnchorWhoAmI,
        List<int> ordered,
        List<int> segmentsScratch
    ) =>
        UltimateStrikePlanner.OrderStrikeTargetsAnchorsFirst(
            candidates,
            resolveAnchorWhoAmI,
            ordered,
            segmentsScratch
        );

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

        strikeCandidatesScratch.Clear();
        strikeOrderedScratch.Clear();
        try
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC target = Main.npc[i];
                if (
                    UltimateStrikePlanner.IsValidUltimateTarget(target)
                    && Vector2.Distance(Owner.MountedCenter, target.Center) < 1800f
                )
                    strikeCandidatesScratch.Add(i);
            }

            OrderStrikeTargetsAnchorsFirst(
                strikeCandidatesScratch,
                static whoAmI =>
                    (
                        CrimsonKnotGlobalNpc.ResolveKnotAnchor(Main.npc[whoAmI]) ?? Main.npc[whoAmI]
                    ).whoAmI,
                strikeOrderedScratch,
                strikeSegmentsScratch
            );

            for (int i = 0; i < strikeOrderedScratch.Count; i++)
            {
                NPC target = Main.npc[strikeOrderedScratch[i]];
                if (!UltimateStrikePlanner.IsValidUltimateTarget(target))
                    continue;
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
        finally
        {
            strikeCandidatesScratch.Clear();
            strikeOrderedScratch.Clear();
        }
    }
}
