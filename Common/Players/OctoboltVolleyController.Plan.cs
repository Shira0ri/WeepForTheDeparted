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
        public byte PauseTicks;
        public byte StrikeTick;
        public byte PoseVariant;
        public bool StartWorldFixed;
        public bool EndWorldFixed;
        public bool HasWaypoint;
        public bool HasSpinRing;
        public bool IsFinalLunge;
        public bool DealsDamage;
        public bool IsBonusCut;
    }

    private int BuildCollectorLegPlan(int baseCuts, int bonusCuts)
    {
        cycleVolley.Legs ??= new List<CollectorLegPlan>(8);
        cycleVolley.Legs.Clear();
        cycleVolley.LegIndex = 0;

        List<Vector2>? anchors = cycleVolley.CloneAnchors;
        List<int>? slots = cycleVolley.CloneSlots;
        int n = anchors?.Count ?? 0;
        cycleVolley.LaunchCloneSlot = (slots != null && slots.Count > 0) ? slots[0] : -1;
        cycleVolley.LaunchedFirstClone = false;

        int remBase = baseCuts;
        int remBonus = bonusCuts;
        if (n >= 2 && anchors != null && slots != null)
            AddGatherLegs(anchors, slots, n, ref remBase, ref remBonus);

        AddPostGatherLegs(anchors, n, ref remBase, ref remBonus);

        int totalTicks = WeepOctoboltTuning.FinaleTensionTicks;
        for (int i = 0; i < cycleVolley.Legs.Count; i++)
            totalTicks += cycleVolley.Legs[i].TravelTicks + cycleVolley.Legs[i].PauseTicks;
        return totalTicks;
    }

    private void AddGatherLegs(
        List<Vector2> anchors,
        List<int> slots,
        int n,
        ref int remBase,
        ref int remBonus
    )
    {
        cycleVolley.Legs!.Add(
            new CollectorLegPlan
            {
                StartWorld = anchors[0],
                EndWorld = anchors[1],
                AbsorbCloneSlot = slots[1],
                TravelTicks = WeepOctoboltTuning.CollectorGatherTravelTicks,
                PauseTicks = WeepOctoboltTuning.CollectorGatherPauseTicks,
                StrikeTick = 1,
                PoseVariant = 2,
                StartWorldFixed = true,
                EndWorldFixed = true,
                DealsDamage = false,
            }
        );

        for (int i = 2; i < n; i++)
        {
            bool hasCut = ConsumeCutBudget(ref remBase, ref remBonus, out bool isBonus);
            byte travel = WeepOctoboltTuning.CollectorSlashGatherTravelTicks;
            cycleVolley.Legs.Add(
                new CollectorLegPlan
                {
                    StartWorld = anchors[i - 1],
                    EndWorld = anchors[i],
                    AbsorbCloneSlot = slots[i],
                    TravelTicks = travel,
                    PauseTicks = WeepOctoboltTuning.CollectorSlashGatherPauseTicks,
                    StrikeTick = (byte)(travel / 2),
                    PoseVariant = (byte)(i % 3),
                    StartWorldFixed = true,
                    EndWorldFixed = true,
                    HasWaypoint = true,
                    DealsDamage = hasCut,
                    IsBonusCut = isBonus,
                }
            );
        }
    }

    private void AddPostGatherLegs(List<Vector2>? anchors, int n, ref int remBase, ref int remBonus)
    {
        int remainingTotal = remBase + remBonus;
        bool firstPostCut = true;
        while (remainingTotal > 0)
        {
            ConsumeCutBudget(ref remBase, ref remBonus, out bool isBonus);
            remainingTotal--;
            bool isLast = remainingTotal == 0;
            bool isPenultimate = remainingTotal == 1;
            bool startAtLastClone = firstPostCut && n > 0 && anchors != null;
            Vector2 startAnchor = startAtLastClone ? anchors![n - 1] : Vector2.Zero;
            firstPostCut = false;

            int nonLastTravel = isBonus
                ? WeepOctoboltTuning.CollectorBonusTravelTicks
                : WeepOctoboltTuning.CollectorSpinLegTravelTicks;
            byte travel = (byte)(
                isLast ? WeepOctoboltTuning.CollectorFinalLungeTravelTicks : nonLastTravel
            );
            int nonLastPause = isBonus
                ? WeepOctoboltTuning.CollectorBonusPauseTicks
                : WeepOctoboltTuning.CollectorSpinLegPauseTicks;
            byte pause = (byte)(isLast ? 0 : nonLastPause);

            cycleVolley.Legs!.Add(
                new CollectorLegPlan
                {
                    StartWorld = startAnchor,
                    AbsorbCloneSlot = -1,
                    TravelTicks = travel,
                    PauseTicks = pause,
                    StrikeTick = (byte)Math.Max(1, travel / 2),
                    PoseVariant = (byte)(isLast ? 2 : 1),
                    StartWorldFixed = startAtLastClone,
                    EndWorldFixed = false,
                    HasWaypoint = !startAtLastClone,
                    HasSpinRing =
                        isPenultimate
                        || (isLast && n <= 1)
                        || (isLast && cycleVolley.Legs.Count > 0 && !HasAnySpinRing()),
                    IsFinalLunge = isLast,
                    DealsDamage = true,
                    IsBonusCut = isBonus,
                }
            );
        }
    }

    private bool HasAnySpinRing()
    {
        if (cycleVolley.Legs == null)
            return false;

        for (int i = 0; i < cycleVolley.Legs.Count; i++)
            if (cycleVolley.Legs[i].HasSpinRing)
                return true;
        return false;
    }

    private static bool ConsumeCutBudget(ref int remBase, ref int remBonus, out bool isBonus)
    {
        if (remBase > 0)
        {
            remBase--;
            isBonus = false;
            return true;
        }
        if (remBonus > 0)
        {
            remBonus--;
            isBonus = true;
            return true;
        }
        isBonus = false;
        return false;
    }

    private void ResolveLegGeometry(
        CollectorLegPlan leg,
        int cutIdx,
        Vector2 targetCenter,
        out Vector2 segStart,
        out Vector2 midOffset,
        out Vector2 segEnd,
        out bool useWaypoint
    )
    {
        if (leg.StartWorldFixed)
            segStart = leg.StartWorld;
        else if (cycleVolley.LastLegExitOffset != Vector2.Zero)
            segStart = targetCenter + cycleVolley.LastLegExitOffset;
        else
            segStart = targetCenter - owner.PickNextCycleSlashAngle().ToRotationVector2() * 185f;

        Vector2 dirIn = (targetCenter - segStart).SafeNormalize(
            owner.PickNextCycleSlashAngle().ToRotationVector2()
        );

        if (leg.EndWorldFixed)
        {
            segEnd = leg.EndWorld;
            cycleVolley.LastLegExitOffset = segEnd - targetCenter;
        }
        else
        {
            float exitDist = Main.rand.NextFloat(155f, 205f);
            Vector2 exitDir;
            if (leg.StartWorldFixed)
            {
                exitDir = dirIn;
            }
            else
            {
                float turnSign = (cutIdx & 1) == 0 ? 1f : -1f;
                float inAngle = (segStart - targetCenter).ToRotation();
                exitDir = MathHelper
                    .WrapAngle(inAngle + turnSign * Main.rand.NextFloat(1.95f, 2.55f))
                    .ToRotationVector2();
            }

            Vector2 exitOffset = exitDir * exitDist;
            segEnd = targetCenter + exitOffset;
            cycleVolley.LastLegExitOffset = exitOffset;
        }

        useWaypoint = false;
        midOffset = Vector2.Zero;
        if (!leg.HasWaypoint)
            return;

        if (leg.EndWorldFixed)
        {
            Vector2 dirOut = (segEnd - targetCenter).SafeNormalize(dirIn);
            float dot = Vector2.Dot(dirIn, dirOut);
            float perpDist = DistancePointToSegment(targetCenter, segStart, segEnd);
            if (dot > 0.45f && perpDist <= 42f)
                return;
        }

        useWaypoint = true;
        midOffset = dirIn * WeepOctoboltTuning.CollectorWaypointOvershootPx;
    }

    private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 1f)
            return Vector2.Distance(p, a);
        float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }
}
