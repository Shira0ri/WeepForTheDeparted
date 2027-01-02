using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

/// <summary>
/// Pure deterministic BFS wave planner, shared-HP worm bonus damage budget, and
/// VFX-quality scaling helpers for A6 Thunder Core Chain Lightning.
/// </summary>
internal static class ThunderCoreChainPlanner
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ChainCandidate(
        int WhoAmI,
        int AnchorWhoAmI,
        Vector2 Center,
        Rectangle Hitbox
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct FrontierNode(int WhoAmI, Vector2 Position);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ChainHitStep(
        int SourceWhoAmI,
        Vector2 SourcePos,
        int TargetWhoAmI,
        int AnchorWhoAmI,
        Vector2 TargetPos,
        int WaveIndex,
        bool IsPrimary
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ChainArc(
        int SourceWhoAmI,
        int TargetWhoAmI,
        Vector2 SourcePos,
        Vector2 TargetPos,
        int SpawnTick,
        int WaveIndex
    );

    internal const float FullBranchIntensity = 0.85f;
    internal const float ReducedBranchIntensity = 0.35f;
    internal const int ReducedMaxVisualArcsPerWave = 16;

    internal static float GetBranchIntensity(DomainVfxQuality quality) =>
        quality == DomainVfxQuality.Reduced ? ReducedBranchIntensity : FullBranchIntensity;

    internal static int GetSparkCount(DomainVfxQuality quality, int fullCount) =>
        quality == DomainVfxQuality.Reduced ? Math.Max(1, fullCount / 2) : fullCount;

    internal static int GetMaxVisualArcsPerWave(DomainVfxQuality quality) =>
        quality == DomainVfxQuality.Reduced
            ? ReducedMaxVisualArcsPerWave
            : WeepBalance.ThunderCoreMaxTargetsPerPulse;

    internal static void CollectLiveCandidates(List<ChainCandidate> destination)
    {
        destination.Clear();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC? npc = Main.npc[i];
            if (!ChrysosTargeting.IsDamageableEnemyTarget(npc))
                continue;

            int anchorId = ChrysosTargeting.ResolveTargetAnchorWhoAmI(npc);
            if (anchorId < 0)
                anchorId = npc.whoAmI;
            destination.Add(new ChainCandidate(npc.whoAmI, anchorId, npc.Center, npc.Hitbox));
        }
    }

    internal static void PlanWave0(
        int primaryWhoAmI,
        ReadOnlySpan<ChainCandidate> candidates,
        float blastRadiusPx,
        int maxTargets,
        HashSet<int> visited,
        List<ChainHitStep> waveOut
    )
    {
        waveOut.Clear();
        if (maxTargets <= 0 || visited.Count >= maxTargets)
            return;

        int primaryIdx = FindCandidateIndex(candidates, primaryWhoAmI);
        if (primaryIdx < 0 || !visited.Add(primaryWhoAmI))
            return;

        ChainCandidate primary = candidates[primaryIdx];
        waveOut.Add(
            new ChainHitStep(
                SourceWhoAmI: -1,
                SourcePos: primary.Center,
                TargetWhoAmI: primary.WhoAmI,
                AnchorWhoAmI: primary.AnchorWhoAmI,
                TargetPos: primary.Center,
                WaveIndex: 0,
                IsPrimary: true
            )
        );

        int remaining = maxTargets - visited.Count;
        if (remaining <= 0 || blastRadiusPx <= 0f)
            return;

        float blastRadiusSq = blastRadiusPx * blastRadiusPx;
        var ranked = new List<(float DistSq, float CenterDistSq, ChainCandidate Target)>(16);
        for (int i = 0; i < candidates.Length; i++)
        {
            ChainCandidate c = candidates[i];
            if (visited.Contains(c.WhoAmI))
                continue;

            float distSq = Vector2.DistanceSquared(
                primary.Center,
                c.Hitbox.ClosestPointInRect(primary.Center)
            );
            if (distSq > blastRadiusSq)
                continue;

            float centerDistSq = Vector2.DistanceSquared(primary.Center, c.Center);
            ranked.Add((distSq, centerDistSq, c));
        }

        ranked.Sort(
            static (a, b) =>
                CompareRanked(
                    a.DistSq,
                    a.CenterDistSq,
                    a.Target.WhoAmI,
                    b.DistSq,
                    b.CenterDistSq,
                    b.Target.WhoAmI
                )
        );
        int take = Math.Min(remaining, ranked.Count);
        for (int i = 0; i < take; i++)
        {
            ChainCandidate target = ranked[i].Target;
            visited.Add(target.WhoAmI);
            waveOut.Add(
                new ChainHitStep(
                    SourceWhoAmI: primary.WhoAmI,
                    SourcePos: primary.Center,
                    TargetWhoAmI: target.WhoAmI,
                    AnchorWhoAmI: target.AnchorWhoAmI,
                    TargetPos: target.Center,
                    WaveIndex: 0,
                    IsPrimary: false
                )
            );
        }
    }

    internal static void PlanNextWave(
        ReadOnlySpan<FrontierNode> frontier,
        ReadOnlySpan<ChainCandidate> candidates,
        float hopRadiusPx,
        int maxTargets,
        int waveIndex,
        HashSet<int> visited,
        List<ChainHitStep> waveOut
    )
    {
        waveOut.Clear();
        int remaining = maxTargets - visited.Count;
        if (frontier.IsEmpty || remaining <= 0 || hopRadiusPx <= 0f)
            return;

        float hopRadiusSq = hopRadiusPx * hopRadiusPx;
        var ranked = new List<(
            float DistSq,
            float CenterDistSq,
            FrontierNode Source,
            ChainCandidate Target
        )>(16);

        for (int i = 0; i < candidates.Length; i++)
        {
            ChainCandidate candidate = candidates[i];
            if (visited.Contains(candidate.WhoAmI))
                continue;

            if (
                TryFindClosestFrontierSource(
                    frontier,
                    candidate,
                    hopRadiusSq,
                    out FrontierNode bestSource,
                    out float bestDistSq,
                    out float bestCenterDistSq
                )
            )
            {
                ranked.Add((bestDistSq, bestCenterDistSq, bestSource, candidate));
            }
        }

        ranked.Sort(
            static (a, b) =>
                CompareRanked(
                    a.DistSq,
                    a.CenterDistSq,
                    a.Target.WhoAmI,
                    b.DistSq,
                    b.CenterDistSq,
                    b.Target.WhoAmI
                )
        );
        int take = Math.Min(remaining, ranked.Count);
        for (int i = 0; i < take; i++)
        {
            var entry = ranked[i];
            visited.Add(entry.Target.WhoAmI);
            waveOut.Add(
                new ChainHitStep(
                    SourceWhoAmI: entry.Source.WhoAmI,
                    SourcePos: entry.Source.Position,
                    TargetWhoAmI: entry.Target.WhoAmI,
                    AnchorWhoAmI: entry.Target.AnchorWhoAmI,
                    TargetPos: entry.Target.Center,
                    WaveIndex: waveIndex,
                    IsPrimary: false
                )
            );
        }
    }

    internal static void CountReachableExtraSegmentsPerAnchor(
        int primaryWhoAmI,
        ReadOnlySpan<ChainCandidate> candidates,
        float blastRadiusPx,
        float hopRadiusPx,
        int maxTargets,
        Dictionary<int, int> extraSegmentsByAnchor
    )
    {
        extraSegmentsByAnchor.Clear();
        var visited = new HashSet<int>();
        var wave = new List<ChainHitStep>(32);
        var frontier = new List<FrontierNode>(32);
        var totalByAnchor = new Dictionary<int, int>();

        PlanWave0(primaryWhoAmI, candidates, blastRadiusPx, maxTargets, visited, wave);
        int waveIdx = 0;
        while (wave.Count > 0)
        {
            frontier.Clear();
            for (int i = 0; i < wave.Count; i++)
            {
                ChainHitStep step = wave[i];
                totalByAnchor.TryGetValue(step.AnchorWhoAmI, out int current);
                totalByAnchor[step.AnchorWhoAmI] = current + 1;
                frontier.Add(new FrontierNode(step.TargetWhoAmI, step.TargetPos));
            }

            if (visited.Count >= maxTargets)
                break;

            waveIdx++;
            PlanNextWave(
                CollectionsMarshal.AsSpan(frontier),
                candidates,
                hopRadiusPx,
                maxTargets,
                waveIdx,
                visited,
                wave
            );
        }

        foreach (var (anchorId, count) in totalByAnchor)
        {
            if (count > 1)
                extraSegmentsByAnchor[anchorId] = count - 1;
        }
    }

    private static bool TryFindClosestFrontierSource(
        ReadOnlySpan<FrontierNode> frontier,
        in ChainCandidate candidate,
        float hopRadiusSq,
        out FrontierNode bestSource,
        out float bestDistSq,
        out float bestCenterDistSq
    )
    {
        bestSource = default;
        bestDistSq = float.MaxValue;
        bestCenterDistSq = float.MaxValue;
        bool found = false;

        for (int i = 0; i < frontier.Length; i++)
        {
            FrontierNode src = frontier[i];
            float distSq = Vector2.DistanceSquared(
                src.Position,
                candidate.Hitbox.ClosestPointInRect(src.Position)
            );
            if (distSq > hopRadiusSq)
                continue;

            float centerDistSq = Vector2.DistanceSquared(src.Position, candidate.Center);
            if (
                !found
                || CompareRanked(
                    distSq,
                    centerDistSq,
                    src.WhoAmI,
                    bestDistSq,
                    bestCenterDistSq,
                    bestSource.WhoAmI
                ) < 0
            )
            {
                found = true;
                bestSource = src;
                bestDistSq = distSq;
                bestCenterDistSq = centerDistSq;
            }
        }

        return found;
    }

    private static int FindCandidateIndex(ReadOnlySpan<ChainCandidate> candidates, int whoAmI)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].WhoAmI == whoAmI)
                return i;
        }

        return -1;
    }

    private static int CompareRanked(
        float distSqA,
        float centerDistSqA,
        int idA,
        float distSqB,
        float centerDistSqB,
        int idB
    )
    {
        int cmp = distSqA.CompareTo(distSqB);
        if (cmp != 0)
            return cmp;
        cmp = centerDistSqA.CompareTo(centerDistSqB);
        return cmp != 0 ? cmp : idA.CompareTo(idB);
    }

    /// <summary>
    /// Tracks two-tier per-pulse damage allocation: Primary (100%), normal Non-Primary (50%),
    /// and per-anchor capped bonus damage pools (+60% of first-hit damage) across shared-HP worm segments.
    /// </summary>
    internal sealed class DamageBudget
    {
        private struct AnchorPool
        {
            public bool FirstHitConsumed;
            public int RemainingPool;
            public int RemainingExtraSegments;
            public int FallbackPerSegment;
        }

        private readonly Dictionary<int, AnchorPool> pools = new();
        private int primaryDamage = 1;
        private int nonPrimaryDamage = 1;
        private float wormBonusPoolRatio;

        internal void Reset(
            int primaryDamageValue,
            float nonPrimaryRatio,
            float wormBonusPoolRatioValue,
            IReadOnlyDictionary<int, int>? plannedExtraSegmentsByAnchor = null
        )
        {
            pools.Clear();
            primaryDamage = Math.Max(1, primaryDamageValue);
            nonPrimaryDamage = Math.Max(1, (int)MathF.Round(primaryDamage * nonPrimaryRatio));
            wormBonusPoolRatio = Math.Max(0f, wormBonusPoolRatioValue);

            if (plannedExtraSegmentsByAnchor == null)
                return;

            foreach (var (anchorId, extraCount) in plannedExtraSegmentsByAnchor)
            {
                pools[anchorId] = new AnchorPool
                {
                    FirstHitConsumed = false,
                    RemainingPool = 0,
                    RemainingExtraSegments = Math.Max(0, extraCount),
                    FallbackPerSegment = 1,
                };
            }
        }

        internal int AllocateDamage(int anchorWhoAmI, bool isPrimary)
        {
            pools.TryGetValue(anchorWhoAmI, out AnchorPool pool);
            if (!pool.FirstHitConsumed)
            {
                int firstHit = isPrimary ? primaryDamage : nonPrimaryDamage;
                int bonusPool = (int)MathF.Round(firstHit * wormBonusPoolRatio);
                int fallback =
                    pool.RemainingExtraSegments > 0
                        ? Math.Max(
                            1,
                            (int)MathF.Round((float)bonusPool / pool.RemainingExtraSegments)
                        )
                        : Math.Max(1, bonusPool);
                pool.FirstHitConsumed = true;
                pool.RemainingPool = bonusPool;
                pool.FallbackPerSegment = fallback;
                pools[anchorWhoAmI] = pool;
                return firstHit;
            }

            if (pool.RemainingPool <= 0)
                return 0;

            int alloc;
            if (pool.RemainingExtraSegments > 0)
            {
                alloc = Math.Min(
                    pool.RemainingPool,
                    Math.Max(
                        1,
                        (pool.RemainingPool + pool.RemainingExtraSegments - 1)
                            / pool.RemainingExtraSegments
                    )
                );
                pool.RemainingExtraSegments--;
            }
            else
            {
                alloc = Math.Min(pool.RemainingPool, pool.FallbackPerSegment);
            }

            pool.RemainingPool -= alloc;
            pools[anchorWhoAmI] = pool;
            return alloc;
        }
    }
}
