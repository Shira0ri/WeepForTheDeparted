using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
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
        CheckAuthoritySwingCueEdges();
        CheckAuthorityDirectionResolution();
        CheckSheathPosePredicateAndDedServChoreoSkip();
        CheckReplicaChoreoAnchors();
        CheckResurgeAnchorUpdate();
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
            ult.coilEndTick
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
            ult.coilEndTick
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
            ult.choreo.CoilRippleSpawned = true;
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

    private static UltimateStrikePlanner.SwingCueEdges EvalSwingCue(
        ref UltimateStrikePlanner.SwingCueState state,
        int timer,
        int swingType,
        int swingTimer,
        int preEnd,
        int coilEnd,
        bool fast = false
    )
    {
        var timing = new UltimateStrikePlanner.AuthorityTiming(
            timer,
            UnsheathDuration: 20,
            IsSheathing: false,
            IsSwinging: true,
            swingType,
            swingTimer,
            preEnd,
            coilEnd,
            SlashStage: swingType + 1,
            fast
        );
        return UltimateStrikePlanner.EvaluateSwingCueEdges(ref state, in timing);
    }

    private static void CheckAuthoritySwingCueEdges()
    {
        CheckRainbladeSwingCueEdges();
        CheckResurgeSwingCueEdges();
    }

    private static void CheckRainbladeSwingCueEdges()
    {
        UltimateStrikePlanner.SwingCueState state = default;

        var unsheathEdge = EvalSwingCue(ref state, 10, 0, 1, 8, 14);
        if (unsheathEdge.TriggerWindupCue || unsheathEdge.KatanaVariantCue != -1)
            throw new InvalidOperationException("Unsheath phase emitted unexpected swing cue.");

        state.Reset();
        var r1PreFirst = EvalSwingCue(ref state, 25, 0, 1, 8, 14);
        var r1PreSecond = EvalSwingCue(ref state, 26, 0, 2, 8, 14);
        var r1CoilFirst = EvalSwingCue(ref state, 33, 0, 9, 8, 14);
        var r1CoilSecond = EvalSwingCue(ref state, 34, 0, 10, 8, 14);
        if (
            r1PreFirst != new UltimateStrikePlanner.SwingCueEdges(false, 0)
            || r1PreSecond != new UltimateStrikePlanner.SwingCueEdges(false, -1)
            || r1CoilFirst != new UltimateStrikePlanner.SwingCueEdges(true, -1)
            || r1CoilSecond != new UltimateStrikePlanner.SwingCueEdges(false, -1)
        )
            throw new InvalidOperationException("Rainblade 1 cue edge sequence mismatch.");

        state.Reset();
        var r2Pre = EvalSwingCue(ref state, 50, 1, 1, 8, 14);
        state.Reset(windupAlreadySent: true);
        var r3Edge = EvalSwingCue(ref state, 80, 2, 4, 0, 10);
        if (
            r2Pre != new UltimateStrikePlanner.SwingCueEdges(false, 1)
            || r3Edge != new UltimateStrikePlanner.SwingCueEdges(false, -1)
        )
            throw new InvalidOperationException("Rainblade 2/3 cue edge mismatch.");
    }

    private static void CheckResurgeSwingCueEdges()
    {
        UltimateStrikePlanner.SwingCueState state = default;
        state.Reset(windupAlreadySent: true);
        var resurgeEarly = EvalSwingCue(ref state, 100, 3, 6, 0, 10);
        var resurgeFlash = EvalSwingCue(ref state, 101, 3, 7, 0, 10);
        var resurgeRepeat = EvalSwingCue(ref state, 102, 3, 8, 0, 10);
        state.Reset(windupAlreadySent: true);
        var resurgeFast = EvalSwingCue(ref state, 103, 3, 1, 0, 2, fast: true);
        if (
            resurgeEarly != new UltimateStrikePlanner.SwingCueEdges(false, -1)
            || resurgeFlash != new UltimateStrikePlanner.SwingCueEdges(false, 2)
            || resurgeRepeat != new UltimateStrikePlanner.SwingCueEdges(false, -1)
            || resurgeFast != new UltimateStrikePlanner.SwingCueEdges(false, 2)
        )
            throw new InvalidOperationException("Resurge windup flash cue edge mismatch.");
    }

    private static void CheckAuthorityDirectionResolution()
    {
        foreach (int facing in new[] { -1, 1 })
        {
            var unsheath = new UltimateStrikePlanner.AuthorityTiming(
                5,
                20,
                false,
                false,
                0,
                0,
                8,
                14,
                0,
                false
            );
            var r1Coil = new UltimateStrikePlanner.AuthorityTiming(
                40,
                20,
                false,
                true,
                0,
                10,
                8,
                14,
                1,
                false
            );
            var r1Dash = new UltimateStrikePlanner.AuthorityTiming(
                45,
                20,
                false,
                true,
                0,
                15,
                8,
                14,
                1,
                false
            );
            var r2Dash = new UltimateStrikePlanner.AuthorityTiming(
                55,
                20,
                false,
                true,
                1,
                15,
                8,
                14,
                2,
                false
            );
            var r2Idle = new UltimateStrikePlanner.AuthorityTiming(
                65,
                20,
                false,
                false,
                1,
                0,
                8,
                14,
                2,
                false
            );
            var sheath = new UltimateStrikePlanner.AuthorityTiming(
                75,
                20,
                true,
                false,
                3,
                0,
                0,
                10,
                4,
                false
            );
            if (
                UltimateStrikePlanner.ResolveAuthorityDirection(facing, in unsheath) != facing
                || UltimateStrikePlanner.ResolveAuthorityDirection(facing, in r1Coil) != -facing
                || UltimateStrikePlanner.ResolveAuthorityDirection(facing, in r1Dash) != facing
                || UltimateStrikePlanner.ResolveAuthorityDirection(facing, in r2Dash) != -facing
                || UltimateStrikePlanner.ResolveAuthorityDirection(facing, in r2Idle) != -facing
                || UltimateStrikePlanner.ResolveAuthorityDirection(facing, in sheath) != facing
            )
                throw new InvalidOperationException(
                    $"Authority direction resolution mismatch for facing={facing}."
                );
        }
    }

    private static void CheckSheathPosePredicateAndDedServChoreoSkip()
    {
        if (
            !UltimateChoreographyEvaluator.IsSheathPoseActive(
                timer: 10,
                unsheathDuration: 20,
                isSheathing: false
            )
            || UltimateChoreographyEvaluator.IsSheathPoseActive(
                timer: 25,
                unsheathDuration: 20,
                isSheathing: false
            )
            || UltimateChoreographyEvaluator.IsSheathPoseActive(
                timer: 25,
                unsheathDuration: 20,
                isSheathing: true
            ) != UltimateFinisherBridge.IsClassicSheathEnabled()
        )
            throw new InvalidOperationException("IsSheathPoseActive canonical predicate mismatch.");

        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var state = new UltimateChoreoState { VisualDrawDirection = -1 };
            var scene = new Common.Visuals.Ult3D.Ult3DScene();
            var owner = new Player { whoAmI = 0, active = true };
            var input = new UltimateChoreographyEvaluator.FrameInput
            {
                OwnerSlot = 0,
                SafeFrameOrigin = new Vector2(100f, 100f),
                LockedFacingDir = 1,
                Timer = 30,
                UnsheathDuration = 20,
                IsSwinging = true,
                SwingType = 0,
                SwingTimer = 1,
                PrePhaseEndTick = 8,
                CoilEndTick = 14,
                BlurEndTick = 18,
                SwingDuration = 24,
            };
            UltimateChoreographyEvaluator.UpdateFrame(state, scene, owner, in input);
            if (state.HasPlayerPose || state.VisualDrawDirection != -1)
                throw new InvalidOperationException(
                    "UltimateChoreographyEvaluator.UpdateFrame mutated state on dedicated server."
                );
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }
    }

    private static void CheckReplicaChoreoAnchors()
    {
        var state = new UltimateChoreoState
        {
            PlayerPos3D = new Common.Visuals.Ult3D.UltCoord3D(42f, -10f, -80f),
            PlayerLeanShear = 0.25f,
        };
        var origin = new Vector2(400f, 300f);

        state.ApplyReplicaAnchors(
            origin,
            1,
            1,
            wasReady: true,
            newSwing: true,
            enteredSheath: false,
            Vector2.Zero,
            0f,
            0f,
            Vector2.Zero,
            0f,
            0f
        );
        if (
            MathF.Abs(state.StageStartPos3D.F - 42f) > 0.001f
            || MathF.Abs(state.StageStartLean - 0.25f) > 0.001f
        )
            throw new InvalidOperationException(
                "Zero-payload newSwing did not capture local PlayerPos3D/Lean."
            );

        state.PlayerPos3D = new Common.Visuals.Ult3D.UltCoord3D(88f, -4f, 60f);
        state.ApplyReplicaAnchors(
            origin,
            1,
            1,
            wasReady: true,
            newSwing: false,
            enteredSheath: false,
            Vector2.Zero,
            0f,
            0f,
            Vector2.Zero,
            0f,
            0f
        );
        if (MathF.Abs(state.StageStartPos3D.F - 42f) > 0.001f)
            throw new InvalidOperationException(
                "Mid-swing zero-payload heartbeat clobbered locally captured StageStartPos3D."
            );

        Vector2 beforeWorld = UltimateChoreoState.Project(state.PlayerPos3D, origin, 1, out _);
        state.ApplyReplicaAnchors(
            origin,
            1,
            -1,
            wasReady: true,
            newSwing: false,
            enteredSheath: true,
            Vector2.Zero,
            0f,
            0f,
            Vector2.Zero,
            0f,
            0f
        );
        Vector2 afterWorld = UltimateChoreoState.Project(state.PlayerPos3D, origin, -1, out _);
        if (
            MathF.Abs(beforeWorld.X - afterWorld.X) > 0.5f
            || state.VisualDrawDirection != -1
            || MathF.Abs(state.SheathStartPos3D.F - state.PlayerPos3D.F) > 0.001f
        )
            throw new InvalidOperationException(
                "Facing-flip reprojection or sheath anchor capture failed on replica."
            );
    }

    private static void CheckResurgeAnchorUpdate()
    {
        Vector2 anchor = Vector2.Zero;
        bool init = false;
        bool locked = false;
        var origin = new Vector2(400f, 300f);
        var npc = new NPC
        {
            position = new Vector2(520f, 260f),
            width = 40,
            height = 40,
        };
        UltimateStrikePlanner.UpdateResurgeAnchor(
            ref anchor,
            ref init,
            ref locked,
            isRemoteSpectator: false,
            isAuthority: true,
            swingTimer: 10,
            coilEndTick: 10,
            origin,
            npc
        );
        if (!init || !locked || Vector2.DistanceSquared(anchor, npc.Center) > 0.001f)
            throw new InvalidOperationException(
                "Resurge anchor failed to track primary target and lock at coilEndTick."
            );
    }
}
