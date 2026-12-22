using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Players;

internal sealed partial class OctoboltVolleyController
{
    private struct CollectorLegPlan
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int AbsorbCloneSlot;
        public byte TravelTicks;
        public byte StrikeTick;
        public byte SrcPoseVariant;
        public sbyte SrcFacing;
        public byte DstPoseVariant;
        public sbyte DstFacing;
        public bool IsFinalClone;
        public bool DealsDamage;
        public int Damage;
        public float SeamAngle;
    }

    private int BuildCollectorLegPlan(int baseCuts, int bonusCuts)
    {
        cycleVolley.Legs ??= new List<CollectorLegPlan>(8);
        cycleVolley.Legs.Clear();
        cycleVolley.LegIndex = 0;

        List<Vector2>? anchors = cycleVolley.CloneAnchors;
        List<int>? slots = cycleVolley.CloneSlots;
        CaptureCloneIdentities(slots);
        List<byte>? poses = cycleVolley.ClonePoses;
        List<sbyte>? facings = cycleVolley.CloneFacings;
        int n = anchors?.Count ?? 0;
        cycleVolley.LaunchCloneSlot = (slots != null && slots.Count > 0) ? slots[0] : -1;
        cycleVolley.LaunchedFirstClone = false;

        int totalDamageBudget =
            baseCuts * cycleVolley.BaseCutDamage + bonusCuts * cycleVolley.BonusCutDamage;

        if (n <= 0 || anchors == null || slots == null)
            return AddFallbackCloneLeg(totalDamageBudget);

        int perSlashDmg = totalDamageBudget > 0 ? totalDamageBudget / n : 0;
        int remDmg = totalDamageBudget > 0 ? totalDamageBudget % n : 0;

        byte flowTravelTicks = ScaleVolleyByteTicks(WeepOctoboltTuning.CollectorFlowTravelTicks);
        byte openSlashTicks = ScaleVolleyByteTicks(WeepOctoboltTuning.CollectorOpenSlashTicks);

        for (int i = 0; i < n; i++)
        {
            bool isLast = i == n - 1;
            byte srcPose =
                poses != null && i < poses.Count
                    ? poses[i]
                    : (byte)(i % WeepOctoboltTuning.ClonePoseCount);
            sbyte srcFacing = facings != null && i < facings.Count ? facings[i] : (sbyte)1;
            byte dstPose = !isLast && poses != null && i + 1 < poses.Count ? poses[i + 1] : srcPose;
            sbyte dstFacing =
                !isLast && facings != null && i + 1 < facings.Count ? facings[i + 1] : srcFacing;
            int dmg = perSlashDmg + (isLast ? remDmg : 0);

            cycleVolley.Legs.Add(
                new CollectorLegPlan
                {
                    StartWorld = anchors[i],
                    EndWorld = isLast ? anchors[i] : anchors[i + 1],
                    AbsorbCloneSlot = isLast ? -1 : slots[i + 1],
                    TravelTicks = isLast ? openSlashTicks : flowTravelTicks,
                    StrikeTick = 1,
                    SrcPoseVariant = srcPose,
                    SrcFacing = srcFacing,
                    DstPoseVariant = dstPose,
                    DstFacing = dstFacing,
                    IsFinalClone = isLast,
                    DealsDamage = dmg > 0,
                    Damage = dmg,
                }
            );
        }

        AssignSeparatedSeamAngles(cycleVolley.Legs);
        return ComputeVolleyDurationTicks(cycleVolley.Legs);
    }

    private void CaptureCloneIdentities(List<int>? slots)
    {
        cycleVolley.CloneIdentities ??= new Dictionary<int, (int Owner, int Identity)>();
        cycleVolley.CloneIdentities.Clear();
        if (slots != null)
            foreach (int slot in slots)
                if (slot >= 0 && slot < Main.maxProjectiles && Main.projectile[slot].active)
                    cycleVolley.CloneIdentities[slot] = (
                        Main.projectile[slot].owner,
                        Main.projectile[slot].identity
                    );
    }

    private int ComputeVolleyDurationTicks(List<CollectorLegPlan> legs)
    {
        int totalTicks = owner.ScaleAbilityTicks(
            WeepOctoboltTuning.FinaleTensionTicks,
            minTicks: 2
        );
        for (int i = 0; i < legs.Count - 1; i++)
            totalTicks += legs[i].TravelTicks;
        return totalTicks;
    }

    private void AssignSeparatedSeamAngles(List<CollectorLegPlan> legs)
    {
        int n = legs.Count;
        if (n <= 0)
            return;

        Vector2 targetCenter =
            cycleVolley.FallbackTargetCenter != Vector2.Zero
                ? cycleVolley.FallbackTargetCenter
                : Player.MountedCenter;
        float sectorStep = MathHelper.Pi / n;
        float jitterMax = sectorStep * 0.20f;
        float baseRot = Main.rand.NextFloat(MathHelper.Pi);

        Span<float> candidates = n <= 16 ? stackalloc float[n] : new float[n];
        Span<bool> used = n <= 16 ? stackalloc bool[n] : new bool[n];
        for (int k = 0; k < n; k++)
        {
            float jitter = Main.rand.NextFloat(-jitterMax, jitterMax);
            candidates[k] = NormalizeHalfCircle(baseRot + k * sectorStep + jitter);
        }

        for (int i = 0; i < n; i++)
        {
            CollectorLegPlan leg = legs[i];
            float baseAng = (targetCenter - leg.StartWorld)
                .SafeNormalize(Vector2.UnitX * leg.SrcFacing)
                .ToRotation();
            float poseTilt =
                (leg.SrcPoseVariant % 2 == 0 ? 1f : -1f)
                * (0.45f + (leg.SrcPoseVariant % 3) * 0.24f);
            float desired = NormalizeHalfCircle(baseAng + poseTilt);

            int bestIdx = -1;
            float bestDiff = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                if (used[k])
                    continue;
                float diff = UndirectedAngleDiff(desired, candidates[k]);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIdx = k;
                }
            }

            if (bestIdx >= 0)
            {
                used[bestIdx] = true;
                leg.SeamAngle = candidates[bestIdx];
                legs[i] = leg;
            }
        }
    }

    private static float NormalizeHalfCircle(float rad)
    {
        float r = rad % MathHelper.Pi;
        return r < 0f ? r + MathHelper.Pi : r;
    }

    private static float UndirectedAngleDiff(float a, float b)
    {
        float d = MathF.Abs(a - b) % MathHelper.Pi;
        return MathF.Min(d, MathHelper.Pi - d);
    }

    private int AddFallbackCloneLeg(int totalDamageBudget)
    {
        Vector2 fallbackPos =
            cycleVolley.RewardOrigin != Vector2.Zero
                ? cycleVolley.RewardOrigin
                : Player.MountedCenter;
        sbyte fallbackDir = (sbyte)(Player.direction >= 0 ? 1 : -1);
        byte openSlashTicks = ScaleVolleyByteTicks(WeepOctoboltTuning.CollectorOpenSlashTicks);
        int tensionTicks = owner.ScaleAbilityTicks(
            WeepOctoboltTuning.FinaleTensionTicks,
            minTicks: 2
        );
        cycleVolley.Legs!.Add(
            new CollectorLegPlan
            {
                StartWorld = fallbackPos,
                EndWorld = fallbackPos,
                AbsorbCloneSlot = -1,
                TravelTicks = openSlashTicks,
                StrikeTick = 1,
                SrcPoseVariant = 0,
                SrcFacing = fallbackDir,
                DstPoseVariant = 0,
                DstFacing = fallbackDir,
                IsFinalClone = true,
                DealsDamage = totalDamageBudget > 0,
                Damage = Math.Max(1, totalDamageBudget),
                SeamAngle = Main.rand.NextFloat(MathHelper.Pi),
            }
        );
        return openSlashTicks + tensionTicks;
    }

    private byte ScaleVolleyByteTicks(int baseTicks) =>
        (byte)Math.Clamp(owner.ScaleAbilityTicks(baseTicks, minTicks: 2), 2, byte.MaxValue);
}
