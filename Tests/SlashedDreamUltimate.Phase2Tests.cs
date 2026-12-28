using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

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
        // Body segment (whoAmI=2) visited before anchor/head (whoAmI=5) while anchor is in range.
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

        // Body segment (whoAmI=2) arrives in Main.npc before anchor (whoAmI=5).
        // Anchor-first ordering ensures anchor detonates knots before a lethal body hit kills the boss.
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

        // Simulate lethal body-segment hit after anchor-first ordering: anchor detonates first.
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

        // When anchor itself is NOT in strike set, first valid segment may detonate once.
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

    private static void CheckLeftFacingRainbladeFlip()
    {
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var ult = (SlashedDreamUltimate)
                new SlashedDreamUltimate().NewInstance(new Projectile { owner = Main.maxPlayers });
            ult.LockedFacingDir = -1;
            ult.timeline.ConfigurePoseTimingForTest(10, 14, 18, 24, 12);
            ult.windupAudioPlayed = true;
            ult.realRibbonSpawned = true;

            ult.EvaluateRainblade1Coil(default, default);
            int r1CoilFacing = ult.VisualDrawDirection;

            ult.timeline.SetSwingTimerForTest(16);
            ult.EvaluateRainblade1Dash(default, default, default);
            int r1DashFacing = ult.VisualDrawDirection;

            ult.timeline.SetSwingTimerForTest(12);
            ult.EvaluateRainblade2Coil(default, default);
            int r2CoilFacing = ult.VisualDrawDirection;

            if (r1CoilFacing != 1 || r1DashFacing != -1 || r2CoilFacing != 1)
                throw new InvalidOperationException(
                    $"Left-facing Rainblade flip mismatch: r1Coil={r1CoilFacing}, r1Dash={r1DashFacing}, r2Coil={r2CoilFacing}."
                );

            ult.LockedFacingDir = 1;
            ult.timeline.SetSwingTimerForTest(12);
            ult.EvaluateRainblade1Coil(default, default);
            int rightR1Coil = ult.VisualDrawDirection;
            ult.timeline.SetSwingTimerForTest(16);
            ult.EvaluateRainblade1Dash(default, default, default);
            int rightR1Dash = ult.VisualDrawDirection;
            ult.timeline.SetSwingTimerForTest(12);
            ult.EvaluateRainblade2Coil(default, default);
            int rightR2Coil = ult.VisualDrawDirection;
            if (rightR1Coil != -1 || rightR1Dash != 1 || rightR2Coil != -1)
                throw new InvalidOperationException(
                    $"Right-facing Rainblade flip regressed: r1Coil={rightR1Coil}, r1Dash={rightR1Dash}, r2Coil={rightR2Coil}."
                );

            CheckStageSymmetry(ult);
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }
    }

    private static void CheckStageSymmetry(SlashedDreamUltimate ult)
    {
        ult.LockedFacingDir = -1;
        ult.stageStartLean = 0f;
        ult.timeline.SetSwingTimerForTest(16);
        ult.EvaluateRainblade1Dash(default, default, default);
        float leftR1Lean = ult.PlayerLeanShear;
        ult.EvaluateRainblade2Dash(default, default, default);
        float leftR2Lean = ult.PlayerLeanShear;
        ult.EvaluateRainblade3Dash(default, default, default);
        int leftR3Facing = ult.VisualDrawDirection;
        float leftR3Lean = ult.PlayerLeanShear;
        ult.EvaluateResurgeDash(default, default, default, default, 0f, 1f);
        int leftResurgeFacing = ult.VisualDrawDirection;
        float leftResurgeLean = ult.PlayerLeanShear;

        ult.LockedFacingDir = 1;
        ult.EvaluateRainblade1Dash(default, default, default);
        float rightR1Lean = ult.PlayerLeanShear;
        ult.EvaluateRainblade2Dash(default, default, default);
        float rightR2Lean = ult.PlayerLeanShear;
        ult.EvaluateRainblade3Dash(default, default, default);
        int rightR3Facing = ult.VisualDrawDirection;
        float rightR3Lean = ult.PlayerLeanShear;
        ult.EvaluateResurgeDash(default, default, default, default, 0f, 1f);
        int rightResurgeFacing = ult.VisualDrawDirection;
        float rightResurgeLean = ult.PlayerLeanShear;

        if (
            leftR3Facing != -1
            || rightR3Facing != 1
            || leftResurgeFacing != -1
            || rightResurgeFacing != 1
            || MathF.Abs(leftR1Lean + rightR1Lean) > 0.001f
            || MathF.Abs(leftR2Lean + rightR2Lean) > 0.001f
            || MathF.Abs(leftR3Lean + rightR3Lean) > 0.001f
            || MathF.Abs(leftResurgeLean + rightResurgeLean) > 0.001f
        )
            throw new InvalidOperationException(
                "Left/right-facing lean or draw direction symmetry failed across Rainblade/Resurge dashes."
            );
    }
}
