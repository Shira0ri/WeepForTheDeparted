using System;
using System.IO;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class RainbladeFlowerTests
{
    internal static void Run()
    {
        CheckDiameterClampAndSpan();
        CheckVariantTuning();
        CheckSymmetryAndUniformScale();
        CheckImpactAdmission();
        CheckTimelineMilestones();
        CheckInkSplashTimeline();
        CheckAnimationSpeedScaling();
        CheckCoreReplacementFootprint();
        CheckImpactTargetPayload();
        CheckAuraPhases();
        CheckRandomization();
    }

    private static void CheckDiameterClampAndSpan()
    {
        float expectedMid = Math.Clamp(
            80f * RainbladeFlowerTuning.TargetDiameterScale,
            RainbladeFlowerTuning.MinDiameter,
            RainbladeFlowerTuning.MaxDiameter
        );
        CheckNear(
            RainbladeFlowerSystem.ClampDiameter(new Vector2(1f, 1f)),
            RainbladeFlowerTuning.MinDiameter
        );
        CheckNear(RainbladeFlowerSystem.ClampDiameter(new Vector2(40f, 80f)), expectedMid);
        CheckNear(
            RainbladeFlowerSystem.ClampDiameter(new Vector2(200f, 180f)),
            RainbladeFlowerTuning.MaxDiameter
        );
        float diameter = expectedMid;
        float radius = RainbladeFlowerSystem.PetalRadius(diameter);
        CheckNear(RainbladeFlowerSystem.MaximumTipSpan(radius * 2f), diameter);
    }

    private static void CheckVariantTuning()
    {
        float[] expectedDiameters =
        [
            RainbladeFlowerTuning.Rainblade1DiameterScale,
            RainbladeFlowerTuning.Rainblade2DiameterScale,
            RainbladeFlowerTuning.Rainblade3DiameterScale,
        ];
        float[] expectedHolds =
        [
            RainbladeFlowerTuning.Rainblade1HoldScale,
            RainbladeFlowerTuning.Rainblade2HoldScale,
            RainbladeFlowerTuning.Rainblade3HoldScale,
        ];
        for (byte variant = 1; variant <= 3; variant++)
        {
            float dScale = RainbladeFlowerTuning.DiameterScale(variant);
            float hScale = RainbladeFlowerTuning.HoldScale(variant);
            if (!float.IsFinite(dScale) || dScale <= 0f || !float.IsFinite(hScale) || hScale <= 0f)
                throw new InvalidOperationException("Variant tuning must be finite and positive.");
            CheckNear(dScale, expectedDiameters[variant - 1]);
            CheckNear(hScale, expectedHolds[variant - 1]);
        }
    }

    private static void CheckSymmetryAndUniformScale()
    {
        for (int i = 0; i < RainbladeFlowerTuning.PetalAngles.Length; i++)
        {
            int next = (i + 1) % RainbladeFlowerTuning.PetalAngles.Length;
            float spacing = MathHelper.WrapAngle(
                RainbladeFlowerTuning.PetalAngles[next] - RainbladeFlowerTuning.PetalAngles[i]
            );
            CheckNear(spacing, MathHelper.TwoPi / RainbladeFlowerTuning.PetalAngles.Length);
            if (
                RainbladeFlowerTuning.PetalVariants[i] != RainbladeFlowerTuning.PetalVariants[0]
                || RainbladeFlowerTuning.PetalFlip[i] != RainbladeFlowerTuning.PetalFlip[0]
            )
                throw new InvalidOperationException("Petal silhouettes differ across spokes.");
        }
        bool[] seen = new bool[RainbladeFlowerTuning.PetalAngles.Length];
        foreach (int index in RainbladeFlowerTuning.PetalOrder)
        {
            if (index < 0 || index >= seen.Length || seen[index])
                throw new InvalidOperationException("Petal depth order is not a permutation.");
            seen[index] = true;
        }
        if (RainbladeFlowerTuning.PetalOrder.Length != seen.Length)
            throw new InvalidOperationException("Expected five petals in draw order.");
    }

    private static void CheckImpactAdmission()
    {
        if (
            RainbladeFlowerSystem.ShouldCreate(ushort.MaxValue)
            || RainbladeFlowerSystem.ShouldCreate(1, false)
            || !RainbladeFlowerSystem.ShouldCreate(1, true)
            || !RainbladeFlowerSystem.ShouldCreate(1)
            || RainbladeFlowerSystem.ShouldCreate((ushort)Terraria.Main.maxNPCs)
        )
            throw new InvalidOperationException("Rainblade flower admitted the wrong target.");
    }

    private static void CheckTimelineMilestones()
    {
        float totalTicks = RainbladeFlowerTuning.TotalTicks;
        float popPeakTick = RainbladeFlowerTuning.DiamondPopPeakTick;
        float growEndTick = RainbladeFlowerTuning.PetalGrowEndTick;
        float halfGoneTick = RainbladeFlowerTuning.PetalHalfGoneTick;
        CheckNear(
            RainbladeFlowerTuning.TotalSeconds,
            totalTicks / RainbladeFlowerTuning.TicksPerSecond
        );

        var t0 = RainbladeFlowerTimeline.EvaluateTimeline(0f);
        var tPopBefore = RainbladeFlowerTimeline.EvaluateTimeline(popPeakTick - 0.001f);
        var tPop = RainbladeFlowerTimeline.EvaluateTimeline(popPeakTick);
        var tGrowEnd = RainbladeFlowerTimeline.EvaluateTimeline(growEndTick);
        var tHalf = RainbladeFlowerTimeline.EvaluateTimeline(halfGoneTick);
        var tMidA = RainbladeFlowerTimeline.EvaluateTimeline(
            MathHelper.Lerp(halfGoneTick, totalTicks, 0.25f)
        );
        var tPinchStart = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.DiamondPinchStartTick
        );
        var tMidB = RainbladeFlowerTimeline.EvaluateTimeline(
            MathHelper.Lerp(halfGoneTick, totalTicks, 0.60f)
        );
        var tNeedle = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.DiamondNeedleAtTick
        );
        var tDiamondEnd = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.DiamondEndTick
        );
        var tAlphaFadeStart = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.PetalAlphaFadeStartTick
        );
        var tEnd = RainbladeFlowerTimeline.EvaluateTimeline(totalTicks);
        var past = RainbladeFlowerTimeline.EvaluateTimeline(totalTicks + 1f);

        if (!t0.Active || past.Active)
            throw new InvalidOperationException("Timeline active bounds mismatch.");

        CheckNear(t0.PetalScale, RainbladeFlowerTuning.PetalStartScale);
        CheckNear(t0.PopFlash, 0f);
        CheckNear(tPopBefore.PopFlash, tPop.PopFlash, 0.005f);
        if (tPop.DiamondScaleX <= 2.0f || tPop.DiamondScaleY <= 2.0f || tPop.PopFlash <= 0.5f)
            throw new InvalidOperationException("Diamond pop peak did not exceed 2.0x.");
        CheckNear(tPop.DiamondScaleX, RainbladeFlowerTuning.DiamondPopPeakScale);

        CheckNear(tGrowEnd.DiamondScaleX, 1f);
        CheckNear(tGrowEnd.DiamondScaleY, 1f);
        CheckNear(tGrowEnd.PetalScale, 1f);
        CheckNear(tGrowEnd.ErodeFront, RainbladeFlowerTuning.ErodeOpenStart);

        CheckNear(tHalf.ErodeFront, RainbladeFlowerTuning.ErodeHalfGoneFront);
        CheckNear(tHalf.LightningPhase, 1f);
        CheckNear(tHalf.TendrilPhase, 1f);
        CheckNear(RainbladeFlowerTimeline.LightningOpacity(tHalf.LightningPhase), 0f);
        if (RainbladeFlowerTimeline.LightningOpacity(tGrowEnd.LightningPhase) <= 0.5f)
            throw new InvalidOperationException("Lightning faded too early before halfway mark.");

        CheckLateMilestones(
            tHalf,
            tMidA,
            tPinchStart,
            tMidB,
            tNeedle,
            tDiamondEnd,
            tAlphaFadeStart,
            tEnd
        );
    }

    private static void CheckInkSplashTimeline()
    {
        var tSplashBurst = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.InkSplashBurstEndTick
        );
        var tSplashFadeEnd = RainbladeFlowerTimeline.EvaluateTimeline(
            RainbladeFlowerTuning.InkSplashFadeEndTick
        );
        if (
            tSplashBurst.InkSplashAlpha < RainbladeFlowerTuning.InkSplashPeakAlpha * 0.9f
            || tSplashBurst.InkSplashScaleX < 0.99f
            || tSplashBurst.InkSplashScaleY < 0.99f
            || tSplashFadeEnd.InkSplashAlpha > RainbladeFlowerTuning.MinDrawAlpha
        )
            throw new InvalidOperationException("Ink splash timeline bounds mismatch.");
    }

    private static void CheckLateMilestones(
        RainbladeFlowerTimeline.FlowerState tHalf,
        RainbladeFlowerTimeline.FlowerState tMidA,
        RainbladeFlowerTimeline.FlowerState tPinchStart,
        RainbladeFlowerTimeline.FlowerState tMidB,
        RainbladeFlowerTimeline.FlowerState tNeedle,
        RainbladeFlowerTimeline.FlowerState tDiamondEnd,
        RainbladeFlowerTimeline.FlowerState tAlphaFadeStart,
        RainbladeFlowerTimeline.FlowerState tEnd
    )
    {
        float halfGoneTick = RainbladeFlowerTuning.PetalHalfGoneTick;
        float totalTicks = RainbladeFlowerTuning.TotalTicks;
        float midATick = MathHelper.Lerp(halfGoneTick, totalTicks, 0.25f);
        float midBTick = MathHelper.Lerp(halfGoneTick, totalTicks, 0.60f);
        float expectedSlope =
            (RainbladeFlowerTuning.ErodeEndFront - RainbladeFlowerTuning.ErodeHalfGoneFront)
            / (totalTicks - halfGoneTick);

        float slopeA = (tMidA.ErodeFront - tHalf.ErodeFront) / (midATick - halfGoneTick);
        float slopeB = (tMidB.ErodeFront - tMidA.ErodeFront) / (midBTick - midATick);
        float slopeC = (tEnd.ErodeFront - tMidB.ErodeFront) / (totalTicks - midBTick);
        CheckNear(slopeA, expectedSlope, 0.0002f);
        CheckNear(slopeB, expectedSlope, 0.0002f);
        CheckNear(slopeC, expectedSlope, 0.0002f);
        CheckNear(tAlphaFadeStart.PetalAlpha, 1f);
        CheckNear(tEnd.PetalAlpha, 0f);

        CheckNear(tPinchStart.DiamondScaleX, 1f);
        CheckNear(tNeedle.DiamondScaleX, RainbladeFlowerTuning.DiamondPinchMinX);
        CheckNear(tNeedle.DiamondScaleY, 1f + RainbladeFlowerTuning.DiamondPinchStretchY);

        CheckNear(tDiamondEnd.DiamondAlpha, 0f);
        if (tDiamondEnd.PetalAlpha <= 0.9f || tDiamondEnd.ErodeFront >= 1.0f)
            throw new InvalidOperationException("Petals vanished before diamond tail ended.");
    }

    private static void CheckAnimationSpeedScaling()
    {
        float total = RainbladeFlowerTuning.TotalSeconds;
        float totalTicks = RainbladeFlowerTuning.TotalTicks;
        float baseDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 1f);
        float fastDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 0.5f);
        float slowDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 1.6f);
        CheckNear(baseDur, total);
        CheckNear(fastDur, total * 0.5f);
        CheckNear(slowDur, total * 1.6f);

        float[] ratios =
        [
            RainbladeFlowerTuning.DiamondPopPeakTick / totalTicks,
            RainbladeFlowerTuning.PetalGrowEndTick / totalTicks,
            RainbladeFlowerTuning.PetalHalfGoneTick / totalTicks,
            RainbladeFlowerTuning.DiamondPinchStartTick / totalTicks,
            RainbladeFlowerTuning.DiamondNeedleAtTick / totalTicks,
            RainbladeFlowerTuning.DiamondEndTick / totalTicks,
            1f,
        ];
        foreach (float ratio in ratios)
        {
            var sBase = RainbladeFlowerTimeline.EvaluateTimelineAtAge(baseDur * ratio, baseDur);
            var sFast = RainbladeFlowerTimeline.EvaluateTimelineAtAge(fastDur * ratio, fastDur);
            var sSlow = RainbladeFlowerTimeline.EvaluateTimelineAtAge(slowDur * ratio, slowDur);
            CheckStateEqual(sBase, sFast);
            CheckStateEqual(sBase, sSlow);
        }
    }

    private static void CheckStateEqual(
        RainbladeFlowerTimeline.FlowerState a,
        RainbladeFlowerTimeline.FlowerState b
    )
    {
        if (a.Active != b.Active)
            throw new InvalidOperationException("Speed scaling changed active state.");
        CheckNear(a.PetalScale, b.PetalScale);
        CheckNear(a.PetalAlpha, b.PetalAlpha);
        CheckNear(a.ErodeFront, b.ErodeFront);
        CheckNear(a.BurnFade, b.BurnFade);
        CheckNear(a.CurlRadians, b.CurlRadians);
        CheckNear(a.DiamondScaleX, b.DiamondScaleX);
        CheckNear(a.DiamondScaleY, b.DiamondScaleY);
        CheckNear(a.DiamondAlpha, b.DiamondAlpha);
        CheckNear(a.PopFlash, b.PopFlash);
        CheckNear(a.HaloAlpha, b.HaloAlpha);
        CheckNear(a.LightningPhase, b.LightningPhase);
        CheckNear(a.TendrilPhase, b.TendrilPhase);
        CheckNear(a.DissolvePhase, b.DissolvePhase);
        CheckNear(a.LockPhase, b.LockPhase);
        CheckNear(a.Plasma, b.Plasma);
        CheckNear(a.ScrollTime, b.ScrollTime);
        CheckNear(a.InkSplashScaleX, b.InkSplashScaleX);
        CheckNear(a.InkSplashScaleY, b.InkSplashScaleY);
        CheckNear(a.InkSplashOffset, b.InkSplashOffset);
        CheckNear(a.InkSplashAlpha, b.InkSplashAlpha);
        CheckNear(a.InkDropletPhase, b.InkDropletPhase);
    }

    private static void CheckCoreReplacementFootprint()
    {
        float diameter = 100f;
        float totalSec = RainbladeFlowerTuning.TotalSeconds;
        float corePairRadius =
            RainbladeFlowerSystem.PetalRadius(diameter)
            * 2f
            * RainbladeFlowerTuning.CoreDiameterRatio
            * RainbladeFlowerTuning.CoreDiamondHalfWidthRatio
            * RainbladeFlowerTuning.CoreHaloScale;
        if (
            corePairRadius >= RainbladeFlowerSystem.PetalRadius(diameter)
            || !RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                diameter,
                new Vector2(corePairRadius - 1f, 0f),
                diameter
            )
            || RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                diameter,
                new Vector2(corePairRadius + 1f, 0f),
                diameter
            )
        )
            throw new InvalidOperationException("Rainblade core replacement used petal bounds.");
        if (
            RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                totalSec * 0.08f,
                totalSec,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || !RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                totalSec * 0.40f,
                totalSec,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                false,
                totalSec * 0.40f,
                totalSec,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                totalSec * 0.92f,
                totalSec,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
        )
            throw new InvalidOperationException("Rainblade replaced a non-lingering core.");
    }

    private static void CheckImpactTargetPayload()
    {
        const ushort expectedTarget = 17;
        const uint expectedGeneration = 0xDEADBEEFu;
        Vector2 expectedSize = new(256f, 96f);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            WeepCueRouter.WriteImpactTarget(
                writer,
                expectedTarget,
                expectedGeneration,
                expectedSize
            );
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        WeepCueRouter.ReadImpactTarget(
            reader,
            out ushort target,
            out uint generation,
            out Vector2 size
        );
        if (
            target != expectedTarget
            || generation != expectedGeneration
            || size != expectedSize
            || stream.Position != stream.Length
        )
            throw new InvalidOperationException(
                "Rainblade impact cue lost target identity or size."
            );
    }

    private static void CheckAuraPhases()
    {
        float totalSec = RainbladeFlowerTuning.TotalSeconds;
        float lightningEndAge =
            RainbladeFlowerTuning.LightningEndTick / RainbladeFlowerTuning.TicksPerSecond;
        float fadeStartAge =
            RainbladeFlowerTuning.PetalFadeStartTick / RainbladeFlowerTuning.TicksPerSecond;
        float popPeakAge =
            RainbladeFlowerTuning.DiamondPopPeakTick / RainbladeFlowerTuning.TicksPerSecond;
        CheckNear(RainbladeFlowerTimeline.EvaluateTimelineAtAge(0f, totalSec).LightningPhase, 0f);
        CheckNear(
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(lightningEndAge, totalSec).LightningPhase,
            1f
        );
        CheckNear(
            RainbladeFlowerTimeline
                .EvaluateTimelineAtAge(lightningEndAge * 0.5f, totalSec * 0.5f)
                .LightningPhase,
            1f
        );
        CheckNear(RainbladeFlowerTimeline.EvaluateTimelineAtAge(0f, totalSec).TendrilPhase, 0f);
        CheckNear(
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(lightningEndAge, totalSec).TendrilPhase,
            1f
        );
        CheckNear(
            RainbladeFlowerTimeline
                .EvaluateTimelineAtAge(lightningEndAge * 0.5f, totalSec * 0.5f)
                .TendrilPhase,
            1f
        );
        CheckNear(RainbladeFlowerTimeline.EvaluateTimelineAtAge(0f, totalSec).LockPhase, 0f);
        CheckNear(
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(fadeStartAge, totalSec).LockPhase,
            1f
        );
        CheckNear(RainbladeFlowerTimeline.EvaluateTimelineAtAge(0f, totalSec).Plasma, 1f);
        CheckNear(RainbladeFlowerTimeline.EvaluateTimelineAtAge(popPeakAge, totalSec).Plasma, 0f);
        CheckNear(RainbladeFlowerTimeline.TendrilRoot(0f), RainbladeFlowerTuning.TendrilRoot);
        CheckNear(RainbladeFlowerTimeline.TendrilRoot(1f), RainbladeFlowerTuning.TendrilRoot);
        float tendrilRoot = RainbladeFlowerTimeline.TendrilRoot(0f);
        if (
            !float.IsFinite(tendrilRoot)
            || tendrilRoot <= 0.4f
            || RainbladeFlowerTuning.BoltMinRoot <= 0.4f
        )
            throw new InvalidOperationException("Aura entered the diamond eye.");
        CheckLightningGrowthAndRootRetraction();
        CheckNear(
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(fadeStartAge, totalSec).DissolvePhase,
            0f
        );
        CheckNear(
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(totalSec, totalSec).DissolvePhase,
            1f
        );
        CheckNear(
            RainbladeFlowerTimeline
                .EvaluateTimelineAtAge(totalSec * 0.5f, totalSec * 0.5f)
                .DissolvePhase,
            1f
        );
        if (
            RainbladeFlowerTimeline.EvaluateTimelineAtAge(float.NaN, totalSec).Active
            || RainbladeFlowerTimeline.EvaluateTimelineAtAge(-1f, totalSec).Active
            || RainbladeFlowerTimeline.EvaluateTimelineAtAge(1f, 0f).Active
            || RainbladeFlowerTimeline
                .EvaluateTimelineAtAge(float.PositiveInfinity, totalSec)
                .Active
        )
            throw new InvalidOperationException(
                "EvaluateTimelineAtAge admitted non-finite or out-of-range age."
            );
    }

    private static void CheckLightningGrowthAndRootRetraction()
    {
        var (growTailA, growHeadA) = RainbladeFlowerTimeline.ComputeLightningSpan(
            0.05f,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );
        var (growTailB, growHeadB) = RainbladeFlowerTimeline.ComputeLightningSpan(
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );
        var (retractTailA, retractHeadA) = RainbladeFlowerTimeline.ComputeLightningSpan(
            0.55f,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );
        var (retractTailB, retractHeadB) = RainbladeFlowerTimeline.ComputeLightningSpan(
            0.85f,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );
        var (endTail, endHead) = RainbladeFlowerTimeline.ComputeLightningSpan(
            1f,
            RainbladeFlowerTuning.BoltGrowEnd,
            RainbladeFlowerTuning.BoltRetractStart
        );

        if (
            growTailA != 0f
            || growHeadA <= 0f
            || growHeadA >= growHeadB
            || growTailB != 0f
            || MathF.Abs(growHeadB - 1f) > 0.001f
            || retractTailA <= 0f
            || retractTailA >= retractTailB
            || MathF.Abs(retractHeadA - 1f) > 0.001f
            || MathF.Abs(retractHeadB - 1f) > 0.001f
            || endHead > endTail
        )
            throw new InvalidOperationException(
                "Lightning did not grow out from root and disappear cleanly from root."
            );

        CheckForkSpanAndAnchoredRoots();
    }

    private static void CheckForkSpanAndAnchoredRoots()
    {
        var (forkBeforeT, forkBeforeH) = RainbladeFlowerTimeline.ComputeForkSpan(
            0f,
            0.30f,
            0.50f,
            RainbladeFlowerTuning.BoltForkGrowSpan,
            RainbladeFlowerTuning.BoltForkRetractSpan
        );
        var (forkDuringT, forkDuringH) = RainbladeFlowerTimeline.ComputeForkSpan(
            0f,
            0.90f,
            0.50f,
            RainbladeFlowerTuning.BoltForkGrowSpan,
            RainbladeFlowerTuning.BoltForkRetractSpan
        );
        var (forkRetractT, forkRetractH) = RainbladeFlowerTimeline.ComputeForkSpan(
            0.62f,
            1f,
            0.50f,
            RainbladeFlowerTuning.BoltForkGrowSpan,
            RainbladeFlowerTuning.BoltForkRetractSpan
        );
        var (forkDoneT, forkDoneH) = RainbladeFlowerTimeline.ComputeForkSpan(
            0.95f,
            1f,
            0.50f,
            RainbladeFlowerTuning.BoltForkGrowSpan,
            RainbladeFlowerTuning.BoltForkRetractSpan
        );
        if (
            forkBeforeH > forkBeforeT
            || forkDuringT != 0f
            || forkDuringH < 0.99f
            || forkRetractT <= 0f
            || forkRetractT >= forkRetractH
            || forkDoneH > forkDoneT
        )
            throw new InvalidOperationException(
                "Lightning fork did not grow and retract from its branch root."
            );

        var aura = RainbladeFlowerAura.CreateAura(42);
        Vector2 boltRootEarly = RainbladeFlowerAura.BoltPoint(
            Vector2.Zero,
            100f,
            0.05f,
            aura.Bolts[0],
            0
        );
        Vector2 boltRootLate = RainbladeFlowerAura.BoltPoint(
            Vector2.Zero,
            100f,
            0.95f,
            aura.Bolts[0],
            0
        );
        Vector2 tendrilRootEarly = RainbladeFlowerTendrils.TendrilPoint(
            Vector2.Zero,
            100f,
            0.05f,
            aura.Tendrils[0],
            0
        );
        Vector2 tendrilRootLate = RainbladeFlowerTendrils.TendrilPoint(
            Vector2.Zero,
            100f,
            0.95f,
            aura.Tendrils[0],
            0
        );
        CheckNear(boltRootEarly.Length(), boltRootLate.Length(), 0.001f);
        CheckNear(tendrilRootEarly.Length(), tendrilRootLate.Length(), 0.001f);
    }

    private static void CheckRandomization()
    {
        Vector2 center = new(123.4f, -87.2f);
        int first = RainbladeFlowerSystem.ComputeFlowerSeed(2, 1, 17, 99, center);
        int second = RainbladeFlowerSystem.ComputeFlowerSeed(2, 2, 17, 99, center);
        int third = RainbladeFlowerSystem.ComputeFlowerSeed(2, 3, 17, 99, center);
        if (
            first != RainbladeFlowerSystem.ComputeFlowerSeed(2, 1, 17, 99, center)
            || first == second
            || first == third
            || second == third
        )
            throw new InvalidOperationException(
                "Flower cue seed is not deterministic and variant-specific."
            );
        for (int seed = 0; seed < 500; seed++)
            CheckAuraRandomization(RainbladeFlowerAura.CreateAura(seed));
    }

    private static void CheckAuraRandomization(RainbladeFlowerAuraData aura)
    {
        if (
            !float.IsFinite(aura.FlowerTilt)
            || MathF.Abs(aura.FlowerTilt) > RainbladeFlowerTuning.FlowerTiltMax
            || aura.InkSplashVariant < 0
            || aura.InkSplashVariant >= RainbladeFlowerTuning.InkSplashVariants
            || !float.IsFinite(aura.InkSplashAngleJitter)
            || MathF.Abs(aura.InkSplashAngleJitter) > RainbladeFlowerTuning.InkSplashAngleJitter
            || aura.InkDroplets.Length < RainbladeFlowerTuning.InkDropletMinCount
            || aura.InkDroplets.Length > RainbladeFlowerTuning.InkDropletMaxCount
            || aura.Tendrils.Length < RainbladeFlowerTuning.TendrilMinCount
            || aura.Tendrils.Length > RainbladeFlowerTuning.TendrilMaxCount
            || aura.Bolts.Length < RainbladeFlowerTuning.BoltMinCount
            || aura.Bolts.Length > RainbladeFlowerTuning.BoltMaxCount
        )
            throw new InvalidOperationException("Flower variation outside allowed bounds.");
        foreach (var drop in aura.InkDroplets)
        {
            if (
                !float.IsFinite(drop.AngleOffset)
                || MathF.Abs(drop.AngleOffset) > RainbladeFlowerTuning.InkDropletConeHalfAngle
                || drop.Reach < RainbladeFlowerTuning.InkDropletMinReach
                || drop.Reach > RainbladeFlowerTuning.InkDropletMaxReach
            )
                throw new InvalidOperationException("Invalid ink splash droplet.");
        }
        int tendrilForks = 0;
        foreach (var strand in aura.Tendrils)
        {
            CheckTendrilGeometry(strand);
            if (strand.ForkSegment == -1)
                continue;
            tendrilForks++;
            if (
                strand.ForkSegment < RainbladeFlowerTuning.TendrilForkMinSegment
                || strand.ForkSegment > RainbladeFlowerTuning.TendrilForkMaxSegment
                || strand.ForkKinks.Length != RainbladeFlowerTuning.TendrilForkSegments + 1
                || !float.IsFinite(strand.ForkAngleOffset)
                || MathF.Abs(strand.ForkAngleOffset) < RainbladeFlowerTuning.TendrilForkMinAngle
                || MathF.Abs(strand.ForkAngleOffset) > RainbladeFlowerTuning.TendrilForkMaxAngle
            )
                throw new InvalidOperationException("Invalid black lightning fork.");
        }

        int boltForks = 0;
        foreach (var bolt in aura.Bolts)
        {
            if (bolt.ForkSegment == -1)
                continue;
            boltForks++;
            if (
                bolt.ForkSegment < RainbladeFlowerTuning.BoltForkMinSegment
                || bolt.ForkSegment > RainbladeFlowerTuning.BoltForkMaxSegment
                || !float.IsFinite(bolt.ForkAngleOffset)
                || !float.IsFinite(bolt.ForkLength)
                || MathF.Abs(bolt.ForkAngleOffset) < RainbladeFlowerTuning.BoltForkMinAngle
                || MathF.Abs(bolt.ForkAngleOffset) > RainbladeFlowerTuning.BoltForkMaxAngle
                || bolt.ForkLength < RainbladeFlowerTuning.ForkMinLength
                || bolt.ForkLength > RainbladeFlowerTuning.ForkMaxLength
            )
                throw new InvalidOperationException("Invalid bolt fork.");
        }
        if (
            tendrilForks != aura.Tendrils.Length
            || boltForks < RainbladeFlowerTuning.ForkMinCount
            || boltForks > RainbladeFlowerTuning.ForkMaxCount
        )
            throw new InvalidOperationException("Invalid fork count.");
    }

    private static void CheckTendrilGeometry(RainbladeFlowerAuraData.AuraStrand strand)
    {
        if (
            strand.Kinks.Length != RainbladeFlowerTuning.TendrilSegments + 1
            || strand.Steps.Length != RainbladeFlowerTuning.TendrilSegments + 1
            || strand.StartDelay < 0f
            || strand.EndTime > 1f
            || strand.EndTime <= strand.StartDelay
        )
            throw new InvalidOperationException("Invalid black lightning geometry.");
        CheckNear(strand.Steps[0], 0f);
        CheckNear(strand.Steps[^1], 1f);
        bool irregular = false;
        for (int i = 1; i < strand.Steps.Length; i++)
        {
            float step = strand.Steps[i] - strand.Steps[i - 1];
            if (step <= 0f)
                throw new InvalidOperationException("Tendril steps are not increasing.");
            irregular |= MathF.Abs(step - 1f / RainbladeFlowerTuning.TendrilSegments) > 0.001f;
        }
        if (!irregular)
            throw new InvalidOperationException("Tendril steps are evenly spaced.");
    }

    private static void CheckNear(float actual, float expected, float tolerance = 0.01f)
    {
        if (!float.IsFinite(actual) || MathF.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException(
                $"Rainblade flower value mismatch: expected {expected}, got {actual}."
            );
    }
}
