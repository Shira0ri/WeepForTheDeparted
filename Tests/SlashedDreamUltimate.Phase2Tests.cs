using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunPhase2UltimateTests()
    {
        CheckMultiSegmentAnchorKnotBonus();
        CheckUltInvulnerabilitySpAndMp();
        CheckLeftFacingRainbladeFlip();
    }

    private static void CheckMultiSegmentAnchorKnotBonus()
    {
        var seen = new HashSet<int>();
        if (ShouldAwardKnotBonus(2, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "Lower-whoAmI body segment stole knot bonus from in-range anchor."
            );
        if (!ShouldAwardKnotBonus(5, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "In-range anchor failed to receive knot bonus after body segment was visited."
            );
        if (ShouldAwardKnotBonus(8, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "Second segment incorrectly received duplicate knot bonus."
            );

        var ordered = new List<int>();
        var segmentsScratch = new List<int>();
        OrderStrikeTargetsAnchorsFirst(
            [2, 5, 8],
            static id => id is 2 or 5 or 8 ? 5 : id,
            ordered,
            segmentsScratch
        );
        if (ordered.Count != 3 || ordered[0] != 5 || ordered[1] != 2 || ordered[2] != 8)
            throw new InvalidOperationException(
                "Strike target ordering did not process boss anchor before body segments."
            );

        bool bossAlive = true;
        int awardedTo = -1;
        seen.Clear();
        foreach (int id in ordered)
        {
            if (!bossAlive)
                break;
            if (ShouldAwardKnotBonus(id, 5, anchorInStrikeSet: true, seen))
                awardedTo = id;
            if (id == 2)
                bossAlive = false;
        }
        if (awardedTo != 5)
            throw new InvalidOperationException(
                $"Lethal body-segment hit dropped anchor knot bonus (awardedTo={awardedTo})."
            );

        seen.Clear();
        if (!ShouldAwardKnotBonus(3, 9, anchorInStrikeSet: false, seen))
            throw new InvalidOperationException(
                "Fallback segment failed to claim knot bonus when anchor was out of range."
            );
        if (ShouldAwardKnotBonus(4, 9, anchorInStrikeSet: false, seen))
            throw new InvalidOperationException(
                "Second fallback segment incorrectly claimed duplicate knot bonus."
            );
    }

    private static void CheckUltInvulnerabilitySpAndMp()
    {
        int prevMode = Main.netMode;
        try
        {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
            {
                Main.netMode = mode;
                var p = new Player
                {
                    immune = false,
                    immuneTime = 0,
                    immuneNoBlink = false,
                };
                ApplyUltInvulnerability(p);
                if (!p.immune || p.immuneTime != 2 || !p.immuneNoBlink)
                    throw new InvalidOperationException(
                        $"Ult invulnerability failed in netMode={mode}."
                    );

                p.immuneTime = 14;
                ApplyUltInvulnerability(p);
                if (p.immuneTime != 14)
                    throw new InvalidOperationException(
                        $"Ult invulnerability truncated existing immuneTime in netMode={mode}."
                    );
            }
        }
        finally
        {
            Main.netMode = prevMode;
        }
    }

    private static (int R1Coil, int R1Dash, int R2Coil) SampleRainbladeFacings(
        SlashedDreamUltimate ult,
        int facing
    )
    {
        ult.LockedFacingDir = facing;
        bool triggerWindup = false;

        ult.timeline.SetSwingTimerForTest(12);
        UltimateRainblade1Pose.EvaluateCoil(
            ult.choreo,
            ult.Scene,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.prePhaseEndTick,
            ult.coilEndTick,
            ref triggerWindup
        );
        int r1Coil = ult.VisualDrawDirection;

        ult.timeline.SetSwingTimerForTest(16);
        UltimateRainblade1Pose.EvaluateDash(
            ult.choreo,
            ult.Scene,
            default,
            ult.OwnerSlot,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.coilEndTick,
            ult.blurEndTick
        );
        int r1Dash = ult.VisualDrawDirection;

        ult.timeline.SetSwingTimerForTest(12);
        UltimateRainblade2Pose.EvaluateCoil(
            ult.choreo,
            ult.Scene,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.prePhaseEndTick,
            ult.coilEndTick,
            ref triggerWindup
        );
        return (r1Coil, r1Dash, ult.VisualDrawDirection);
    }

    private static void CheckLeftFacingRainbladeFlip()
    {
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var ult = (SlashedDreamUltimate)
                new SlashedDreamUltimate().NewInstance(new Projectile { owner = Main.maxPlayers });
            ult.timeline.ConfigurePoseTimingForTest(10, 14, 18, 24, 12);
            ult.choreo.WindupAudioPlayed = true;
            ult.choreo.RealRibbonSpawned = true;

            var left = SampleRainbladeFacings(ult, -1);
            if (left.R1Coil != 1 || left.R1Dash != -1 || left.R2Coil != 1)
                throw new InvalidOperationException(
                    $"Left-facing Rainblade flip mismatch: r1Coil={left.R1Coil}, r1Dash={left.R1Dash}, r2Coil={left.R2Coil}."
                );

            var right = SampleRainbladeFacings(ult, 1);
            if (right.R1Coil != -1 || right.R1Dash != 1 || right.R2Coil != -1)
                throw new InvalidOperationException(
                    $"Right-facing Rainblade flip regressed: r1Coil={right.R1Coil}, r1Dash={right.R1Dash}, r2Coil={right.R2Coil}."
                );

            CheckStageSymmetry(ult);
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }
    }

    private static (
        float R1Lean,
        float R2Lean,
        int R3Facing,
        float R3Lean,
        int ResurgeFacing,
        float ResurgeLean
    ) SampleDashSymmetry(SlashedDreamUltimate ult, int facing)
    {
        ult.LockedFacingDir = facing;
        ult.choreo.StageStartLean = 0f;
        ult.timeline.SetSwingTimerForTest(16);

        UltimateRainblade1Pose.EvaluateDash(
            ult.choreo,
            ult.Scene,
            default,
            ult.OwnerSlot,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.coilEndTick,
            ult.blurEndTick
        );
        float r1Lean = ult.PlayerLeanShear;

        UltimateRainblade2Pose.EvaluateDash(
            ult.choreo,
            ult.Scene,
            default,
            ult.OwnerSlot,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.coilEndTick,
            ult.blurEndTick
        );
        float r2Lean = ult.PlayerLeanShear;

        UltimateRainblade3Pose.EvaluateDash(
            ult.choreo,
            ult.Scene,
            default,
            ult.OwnerSlot,
            ult.SafeFrameOrigin,
            ult.LockedFacingDir,
            default,
            default,
            ult.swingTimer,
            ult.coilEndTick,
            ult.blurEndTick
        );
        int r3Facing = ult.VisualDrawDirection;
        float r3Lean = ult.PlayerLeanShear;

        var resurgeInput = new UltimateResurgePose.ResurgeInput
        {
            OwnerSlot = ult.OwnerSlot,
            HasOwner = true,
            SafeFrameOrigin = ult.SafeFrameOrigin,
            LockedFacingDir = ult.LockedFacingDir,
            RibbonZoom = 1f,
            SwingTimer = ult.swingTimer,
            CoilEndTick = ult.coilEndTick,
            BlurEndTick = ult.blurEndTick,
        };
        UltimateResurgePose.EvaluateDash(ult.choreo, ult.Scene, default, in resurgeInput);
        return (r1Lean, r2Lean, r3Facing, r3Lean, ult.VisualDrawDirection, ult.PlayerLeanShear);
    }

    private static void CheckStageSymmetry(SlashedDreamUltimate ult)
    {
        var left = SampleDashSymmetry(ult, -1);
        var right = SampleDashSymmetry(ult, 1);

        if (
            left.R3Facing != -1
            || right.R3Facing != 1
            || left.ResurgeFacing != -1
            || right.ResurgeFacing != 1
            || MathF.Abs(left.R1Lean + right.R1Lean) > 0.001f
            || MathF.Abs(left.R2Lean + right.R2Lean) > 0.001f
            || MathF.Abs(left.R3Lean + right.R3Lean) > 0.001f
            || MathF.Abs(left.ResurgeLean + right.ResurgeLean) > 0.001f
        )
            throw new InvalidOperationException(
                "Left/right-facing lean or draw direction symmetry failed across Rainblade/Resurge dashes."
            );
    }
}
