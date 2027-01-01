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
        CheckRainbladeStageParity();
        CheckCameraDirectorInputStruct();
        CheckPlayerPoseBuilderInputStruct();
        CheckFinisherBridgeDedServGuards();
        CheckFinisherBridgeLifecycleAndSync();
        CheckFinisherBridgeDetonationAndCleanup();
        CheckResurgeRemoteAudienceFractureThenSeamProjection();
    }

    private static void CheckMultiSegmentAnchorKnotBonus()
    {
        var seen = new HashSet<int>();
        if (UltimateStrikePlanner.ShouldAwardKnotBonus(2, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "Lower-whoAmI body segment stole knot bonus from in-range anchor."
            );
        if (!UltimateStrikePlanner.ShouldAwardKnotBonus(5, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "In-range anchor failed to receive knot bonus after body segment was visited."
            );
        if (UltimateStrikePlanner.ShouldAwardKnotBonus(8, 5, anchorInStrikeSet: true, seen))
            throw new InvalidOperationException(
                "Second segment incorrectly received duplicate knot bonus."
            );

        var ordered = new List<int>();
        var segmentsScratch = new List<int>();
        UltimateStrikePlanner.OrderStrikeTargetsAnchorsFirst(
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
            if (UltimateStrikePlanner.ShouldAwardKnotBonus(id, 5, anchorInStrikeSet: true, seen))
                awardedTo = id;
            if (id == 2)
                bossAlive = false;
        }
        if (awardedTo != 5)
            throw new InvalidOperationException(
                $"Lethal body-segment hit dropped anchor knot bonus (awardedTo={awardedTo})."
            );

        seen.Clear();
        if (!UltimateStrikePlanner.ShouldAwardKnotBonus(3, 9, anchorInStrikeSet: false, seen))
            throw new InvalidOperationException(
                "Fallback segment failed to claim knot bonus when anchor was out of range."
            );
        if (UltimateStrikePlanner.ShouldAwardKnotBonus(4, 9, anchorInStrikeSet: false, seen))
            throw new InvalidOperationException(
                "Second fallback segment incorrectly claimed duplicate knot bonus."
            );

        var uniqueOrdered = new List<int>();
        seen.Clear();
        UltimateStrikePlanner.OrderUniqueStrikeTargetsAnchorsFirst(
            [2, 5, 8, 9],
            static id => id is 2 or 5 or 8 ? 5 : id,
            uniqueOrdered,
            segmentsScratch,
            seen
        );
        if (uniqueOrdered.Count != 2 || uniqueOrdered[0] != 5 || uniqueOrdered[1] != 9)
            throw new InvalidOperationException(
                $"Unique strike ordering expected [5, 9], got [{string.Join(", ", uniqueOrdered)}]."
            );

        uniqueOrdered.Clear();
        seen.Clear();
        UltimateStrikePlanner.OrderUniqueStrikeTargetsAnchorsFirst(
            [3, 4, 7],
            static id => id is 3 or 4 ? 9 : id,
            uniqueOrdered,
            segmentsScratch,
            seen
        );
        if (uniqueOrdered.Count != 2 || uniqueOrdered[0] != 7 || uniqueOrdered[1] != 3)
            throw new InvalidOperationException(
                $"Fallback unique strike ordering expected [7, 3], got [{string.Join(", ", uniqueOrdered)}]."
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

    private static UltimateRainbladePose.RainbladeInput BuildRainbladeInput(
        SlashedDreamUltimate ult,
        float preFwd = 58f
    ) =>
        new()
        {
            OwnerSlot = ult.OwnerSlot,
            SafeFrameOrigin = ult.SafeFrameOrigin,
            LockedFacingDir = ult.LockedFacingDir,
            PreemptiveForwardOffset = preFwd,
            SwingTimer = ult.swingTimer,
            PrePhaseEndTick = ult.prePhaseEndTick,
            CoilEndTick = ult.coilEndTick,
            BlurEndTick = ult.blurEndTick,
            SwingDuration = ult.swingDuration,
        };

    private static (int R1Coil, int R1Dash, int R2Coil) SampleRainbladeFacings(
        SlashedDreamUltimate ult,
        int facing
    )
    {
        ult.LockedFacingDir = facing;

        ult.timeline.SetSwingTimerForTest(12);
        UltimateRainbladePose.RainbladeInput coilInput = BuildRainbladeInput(ult);
        UltimateRainbladePose.EvaluateCoil(0, ult.choreo, ult.Scene, in coilInput);
        int r1Coil = ult.VisualDrawDirection;

        ult.timeline.SetSwingTimerForTest(16);
        UltimateRainbladePose.RainbladeInput dashInput = BuildRainbladeInput(ult);
        UltimateRainbladePose.EvaluateDash(0, ult.choreo, ult.Scene, default, in dashInput);
        int r1Dash = ult.VisualDrawDirection;

        ult.timeline.SetSwingTimerForTest(12);
        coilInput = BuildRainbladeInput(ult);
        UltimateRainbladePose.EvaluateCoil(1, ult.choreo, ult.Scene, in coilInput);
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

        UltimateRainbladePose.RainbladeInput dashInput = BuildRainbladeInput(ult);
        UltimateRainbladePose.EvaluateDash(0, ult.choreo, ult.Scene, default, in dashInput);
        float r1Lean = ult.PlayerLeanShear;

        UltimateRainbladePose.EvaluateDash(1, ult.choreo, ult.Scene, default, in dashInput);
        float r2Lean = ult.PlayerLeanShear;

        UltimateRainbladePose.EvaluateDash(2, ult.choreo, ult.Scene, default, in dashInput);
        int r3Facing = ult.VisualDrawDirection;
        float r3Lean = ult.PlayerLeanShear;

        var resurgeInput = new UltimateResurgePose.ResurgeInput
        {
            OwnerSlot = ult.OwnerSlot,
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

    private static void CheckRainbladeStageParity()
    {
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = false;
            CheckRainbladeStageFullCycle(0, expectedDashDirSign: 1, expectedPreRibbon: true);
            CheckRainbladeStageFullCycle(1, expectedDashDirSign: -1, expectedPreRibbon: true);
            CheckRainbladeStageFullCycle(2, expectedDashDirSign: 1, expectedPreRibbon: false);
            CheckRainbladePhaseLeanSymmetry();
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }
    }

    private static void CheckRainbladeStageFullCycle(
        int stageIndex,
        int expectedDashDirSign,
        bool expectedPreRibbon
    )
    {
        var origin = new Vector2(400f, 300f);
        foreach (int facing in new[] { -1, 1 })
        {
            var state = new UltimateChoreoState
            {
                StageStartPos3D = new Common.Visuals.Ult3D.UltCoord3D(10f, 0f, 0f),
                StageStartLean = 0f,
            };
            var scene = new Common.Visuals.Ult3D.Ult3DScene();
            int[] sampleTicks = [1, 4, 9, 12, 16, 22];
            foreach (int tick in sampleTicks)
            {
                var input = new UltimateRainbladePose.RainbladeInput
                {
                    OwnerSlot = Main.maxPlayers,
                    SafeFrameOrigin = origin,
                    LockedFacingDir = facing,
                    PreemptiveForwardOffset = stageIndex == 1 ? 56f : 58f,
                    SwingTimer = tick,
                    PrePhaseEndTick = 10,
                    CoilEndTick = 14,
                    BlurEndTick = 18,
                    SwingDuration = 24,
                };
                UltimateRainbladePose.Evaluate(
                    stageIndex,
                    state,
                    scene,
                    state.PlayerPos3D,
                    in input
                );
                if (tick == 16 && state.VisualDrawDirection != expectedDashDirSign * facing)
                    throw new InvalidOperationException(
                        $"Stage {stageIndex} dash facing mismatch for facing={facing}."
                    );
                if (tick == 22 && state.VisualDrawDirection != expectedDashDirSign * facing)
                    throw new InvalidOperationException(
                        $"Stage {stageIndex} zanshin facing mismatch for facing={facing}."
                    );
            }

            if (state.PreRibbonSpawned != expectedPreRibbon || !state.RealRibbonSpawned)
                throw new InvalidOperationException(
                    $"Stage {stageIndex} ribbon spawn flags mismatch (pre={state.PreRibbonSpawned}, real={state.RealRibbonSpawned})."
                );
            if (state.PreRippleSpawned != expectedPreRibbon)
                throw new InvalidOperationException(
                    $"Stage {stageIndex} preemptive ripple flag mismatch."
                );
            bool expectedCoilRipple = stageIndex < 2;
            if (state.CoilRippleSpawned != expectedCoilRipple)
                throw new InvalidOperationException(
                    $"Stage {stageIndex} coil ripple flag mismatch."
                );
            int expectedRibbonCount = expectedPreRibbon ? 2 : 1;
            if (scene.ActiveRibbons.Count != expectedRibbonCount)
                throw new InvalidOperationException(
                    $"Stage {stageIndex} spawned {scene.ActiveRibbons.Count} ribbons, expected {expectedRibbonCount}."
                );
        }
    }

    private static void CheckRainbladePhaseLeanSymmetry()
    {
        var origin = new Vector2(400f, 300f);
        int[] phases = [4, 12, 16, 22];
        for (int stage = 0; stage < 3; stage++)
        {
            foreach (int tick in phases)
            {
                float leftLean = EvalStageLean(stage, tick, -1, origin);
                float rightLean = EvalStageLean(stage, tick, 1, origin);
                if (MathF.Abs(leftLean + rightLean) > 0.001f)
                    throw new InvalidOperationException(
                        $"Stage {stage} tick {tick} lean asymmetry: left={leftLean}, right={rightLean}."
                    );
            }
        }
    }

    private static float EvalStageLean(int stage, int tick, int facing, Vector2 origin)
    {
        var state = new UltimateChoreoState
        {
            StageStartPos3D = default,
            StageStartLean = 0f,
            PreRippleSpawned = true,
            PreRibbonSpawned = true,
            CoilRippleSpawned = true,
            RealRibbonSpawned = true,
        };
        var scene = new Common.Visuals.Ult3D.Ult3DScene();
        var input = new UltimateRainbladePose.RainbladeInput
        {
            OwnerSlot = Main.maxPlayers,
            SafeFrameOrigin = origin,
            LockedFacingDir = facing,
            PreemptiveForwardOffset = 58f,
            SwingTimer = tick,
            PrePhaseEndTick = 10,
            CoilEndTick = 14,
            BlurEndTick = 18,
            SwingDuration = 24,
        };
        UltimateRainbladePose.Evaluate(stage, state, scene, default, in input);
        return state.PlayerLeanShear;
    }

    private static void CheckCameraDirectorInputStruct()
    {
        var director = new UltimateCameraDirector();
        var hold = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSheathing = true,
                HiddenCameraReleased = false,
            }
        );
        var released = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSheathing = true,
                HiddenCameraReleased = true,
            }
        );
        if (
            hold.Mode != UltimateCameraDirector.DirectiveMode.Hold
            || released.Mode != UltimateCameraDirector.DirectiveMode.None
        )
            throw new InvalidOperationException("CameraEvalInput sheathing directive mismatch.");

        var unsheath = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                Timer = 10,
                UnsheathDuration = 20,
                LockedFacingDir = 1,
                UltOrigin = new Vector2(1000f, 800f),
            }
        );
        if (
            unsheath.Mode != UltimateCameraDirector.DirectiveMode.Target
            || unsheath.Zoom < 1.0f
            || unsheath.Zoom > 1.061f
        )
            throw new InvalidOperationException("CameraEvalInput unsheath directive mismatch.");

        var crashDash = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSwinging = true,
                SwingType = 2,
                SwingTimer = 16,
                CoilEndTick = 14,
                BlurEndTick = 18,
                Timer = 40,
                UnsheathDuration = 20,
                LockedFacingDir = 1,
                UltOrigin = new Vector2(1000f, 800f),
                SafeFrameOrigin = new Vector2(1000f, 800f),
            }
        );
        if (
            crashDash.Mode != UltimateCameraDirector.DirectiveMode.Target
            || MathF.Abs(crashDash.Zoom - 0.995f) > 0.001f
            || MathF.Abs(crashDash.Vignette - 0.62f) > 0.001f
        )
            throw new InvalidOperationException("CameraEvalInput crash dash directive mismatch.");

        var resurgeWindup = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSwinging = true,
                SwingType = 3,
                SwingTimer = 5,
                CoilEndTick = 10,
                LockedFacingDir = 1,
                ResurgeAnchor = new Vector2(1000f, 800f),
                CurrentLockedScreenPos = new Vector2(500f, 400f),
                CurrentZoom = 1.04f,
                CurrentVignette = 0.36f,
                CurrentAppliedZoom = 1.0f,
            }
        );
        var resurgeHold = director.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSwinging = true,
                SwingType = 3,
                SwingTimer = 10,
                CoilEndTick = 10,
                LockedFacingDir = 1,
                ResurgeAnchor = new Vector2(1000f, 800f),
                CurrentAppliedZoom = 1.0f,
            }
        );
        if (
            resurgeWindup.Mode != UltimateCameraDirector.DirectiveMode.Exact
            || resurgeHold.Mode != UltimateCameraDirector.DirectiveMode.HoldAt
            || MathF.Abs(resurgeHold.Zoom - 1.00f) > 0.001f
        )
            throw new InvalidOperationException("CameraEvalInput resurge directive mismatch.");
    }

    private static void CheckPlayerPoseBuilderInputStruct()
    {
        var scene = new Common.Visuals.Ult3D.Ult3DScene();
        var owner = new Player
        {
            whoAmI = 0,
            active = true,
            gravDir = 1f,
            bodyFrame = new Rectangle(0, 56, 40, 56),
            legFrame = new Rectangle(0, 0, 40, 56),
        };
        var preservedPose = UltimatePlayerPoseBuilder.CreateFallback(owner, -1);
        scene.Afterimages.Add(new Common.Visuals.Ult3D.UltAfterimage3D { Pose = preservedPose });
        scene.Afterimages.Add(new Common.Visuals.Ult3D.UltAfterimage3D());

        var sheathPose = UltimatePlayerPoseBuilder.EvaluateAndApplyToAfterimages(
            scene,
            firstNewAfterimage: 1,
            owner,
            new UltimatePlayerPoseBuilder.PlayerPoseInput
            {
                VisualDrawDirection = 1,
                SafeFrameOrigin = new Vector2(400f, 300f),
                LockedFacingDir = 1,
                IsSheathPoseActive = true,
                IsSheathing = false,
                Timer = 10,
                UnsheathDuration = 20,
                SheathSlideDuration = 20,
            }
        );
        if (
            sheathPose.Direction != 1
            || sheathPose.BodyFrame.Y != 0
            || scene.Afterimages[0].Pose?.Direction != -1
            || scene.Afterimages[1].Pose?.Direction != 1
        )
            throw new InvalidOperationException(
                "PlayerPoseInput sheath pose or afterimage slice update mismatch."
            );

        var swingPose = UltimatePlayerPoseBuilder.EvaluateAndApplyToAfterimages(
            scene,
            firstNewAfterimage: 1,
            owner,
            new UltimatePlayerPoseBuilder.PlayerPoseInput
            {
                VisualDrawDirection = -1,
                Hilt3D = default,
                Tip3D = new Common.Visuals.Ult3D.UltCoord3D(60f, 0f, 0f),
                SafeFrameOrigin = new Vector2(400f, 300f),
                LockedFacingDir = 1,
                IsSheathPoseActive = false,
                IsSwinging = true,
            }
        );
        if (
            swingPose.Direction != -1
            || swingPose.FrontArm.stretch != Player.CompositeArmStretchAmount.Full
            || scene.Afterimages[1].Pose?.FrontArm.stretch != Player.CompositeArmStretchAmount.Full
        )
            throw new InvalidOperationException("PlayerPoseInput active swing pose mismatch.");
    }

    private static void CheckFinisherBridgeDedServGuards()
    {
        bool prevDedServ = Main.dedServ;
        try
        {
            var scene = new Common.Visuals.Ult3D.Ult3DScene();
            Main.dedServ = true;
            UltimateFinisherBridge.PresentRainbladeImpact(
                new UltimateFinisherBridge.RainbladeImpactEvent
                {
                    Scene = scene,
                    OwnerSlot = 0,
                    Variant = 1,
                    Position = new Vector2(100f, 200f),
                    Angle = 0.5f,
                    Target = ushort.MaxValue,
                }
            );
            UltimateFinisherBridge.PresentResurgeImpact(
                new UltimateFinisherBridge.ResurgeImpactEvent
                {
                    Scene = scene,
                    OwnerSlot = 0,
                    FocalPosition = new Vector2(100f, 200f),
                    ImpactPosition = new Vector2(100f, 200f),
                    ScreenOrigin = Vector2.Zero,
                    ScreenSize = new Vector2(1920f, 1080f),
                    ViewTransform = Matrix.Identity,
                    Zoom = 1f,
                    SeamSeed = 0.91f,
                    Target = ushort.MaxValue,
                    FacingDir = 1,
                    BeginFracture = true,
                    HasViewTransform = true,
                    ProjectFromViewport = true,
                }
            );
            if (scene.ActiveSeams.Count != 0)
                throw new InvalidOperationException(
                    "Deepened finisher bridge mutated scene seams on dedicated server."
                );
        }
        finally
        {
            Main.dedServ = prevDedServ;
        }
    }

    private static void CheckFinisherBridgeLifecycleAndSync()
    {
        bool prevDedServ = Main.dedServ;
        int prevNetMode = Main.netMode;
        bool prevGameMenu = Main.gameMenu;
        try
        {
            Main.dedServ = false;
            Main.gameMenu = false;
            Main.netMode = NetmodeID.SinglePlayer;
            ScreenBreakFinisherSystem.Start(0, new Vector2(500f, 300f), ushort.MaxValue, 0, 1);
            bool musicStarted = false;
            var baseSync = new UltimateFinisherBridge.FinisherMusicSyncInput
            {
                OwnerSlot = 0,
                CastId = 1,
                CanPresent = true,
                SyncMusic = false,
                IsSheathing = true,
                SheathTimer = 1,
                SheathSlideDuration = 100,
                FinisherFocal = new Vector2(500f, 300f),
                IsFastUltimate = false,
            };
            bool releaseBeforeOpaque = UltimateFinisherBridge.SyncFinisherAndMusic(
                in baseSync,
                ref musicStarted
            );
            var opaqueSync = baseSync with { SheathTimer = 100 };
            bool releaseWhenOpaque = UltimateFinisherBridge.SyncFinisherAndMusic(
                in opaqueSync,
                ref musicStarted
            );
            if (releaseBeforeOpaque || !releaseWhenOpaque)
                throw new InvalidOperationException(
                    "SyncFinisherAndMusic hidden-camera release threshold mismatch."
                );

            Main.netMode = NetmodeID.MultiplayerClient;
            musicStarted = true;
            var mpOutSync = baseSync with { CanPresent = false, SyncMusic = true };
            bool mpOutsideRelease = UltimateFinisherBridge.SyncFinisherAndMusic(
                in mpOutSync,
                ref musicStarted
            );
            if (mpOutsideRelease || musicStarted)
                throw new InvalidOperationException(
                    "SyncFinisherAndMusic failed to clear audience music flag outside MP audience."
                );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            Main.dedServ = prevDedServ;
            Main.netMode = prevNetMode;
            Main.gameMenu = prevGameMenu;
        }
    }

    private static void CheckFinisherBridgeDetonationAndCleanup()
    {
        bool prevDedServ = Main.dedServ;
        int prevNetMode = Main.netMode;
        bool prevGameMenu = Main.gameMenu;
        int prevW = Main.screenWidth;
        int prevH = Main.screenHeight;
        float prevAnomaly = NihilityDomainSystem.AnomalyPulse;
        float prevSilence = NihilityDomainSystem.TargetMusicSilence;
        float prevReassemble = Common.Visuals.Dismember.NihilityDismember.ReassembleFactor;
        try
        {
            var scene = new Common.Visuals.Ult3D.Ult3DScene();
            Main.dedServ = false;
            Main.gameMenu = false;
            Main.screenWidth = 0;
            Main.screenHeight = 0;
            Main.netMode = NetmodeID.SinglePlayer;
            NihilityDomainSystem.AnomalyPulse = 0f;
            NihilityDomainSystem.TargetMusicSilence = 1f;
            Common.Visuals.Dismember.NihilityDismember.ReassembleFactor = 0.75f;

            ScreenBreakFinisherSystem.Start(0, new Vector2(500f, 300f), ushort.MaxValue, 0, 1);
            bool releasedOnDetonation = UltimateFinisherBridge.PresentFinisherDetonation(
                scene,
                ownerSlot: 0,
                focal: new Vector2(500f, 300f),
                safeFrameOrigin: new Vector2(500f, 300f),
                lockedFacingDir: 1,
                waterPlaneU: -22f,
                triggerScreenBreakDetonation: true,
                anomalyPulse: 0.85f
            );
            if (
                !releasedOnDetonation
                || scene.WaterRipples.Count == 0
                || MathF.Abs(NihilityDomainSystem.AnomalyPulse - 0.85f) > 1e-4f
            )
                throw new InvalidOperationException(
                    "PresentFinisherDetonation did not coordinate detonation, ripple, and pulse."
                );

            ScreenBreakFinisherSystem.Start(0, new Vector2(500f, 300f), ushort.MaxValue, 0, 1);
            UltimateFinisherBridge.EndPresentation(0, 1);
            if (
                UltimateFinisherBridge.IsFinisherPresentingFor(0)
                || MathF.Abs(NihilityDomainSystem.TargetMusicSilence) > 1e-4f
                || MathF.Abs(Common.Visuals.Dismember.NihilityDismember.ReassembleFactor) > 1e-4f
            )
                throw new InvalidOperationException(
                    "EndPresentation failed to cancel finisher and reset SP presentation state."
                );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            Main.dedServ = prevDedServ;
            Main.netMode = prevNetMode;
            Main.gameMenu = prevGameMenu;
            Main.screenWidth = prevW;
            Main.screenHeight = prevH;
            NihilityDomainSystem.AnomalyPulse = prevAnomaly;
            NihilityDomainSystem.TargetMusicSilence = prevSilence;
            Common.Visuals.Dismember.NihilityDismember.ReassembleFactor = prevReassemble;
        }
    }

    private sealed class StubDomainVisualHost(bool canPresentPlayer) : IWeepDomainVisualHost
    {
        public DomainFieldPresentationState SelectDomainField() => default;

        public LocalPlayerVignetteState GetLocalPlayerVignettes() => default;

        public bool IsLocalPlayerInUltimate() => false;

        public bool CanDrawIdleSheath(Player player) => false;

        public bool CanPresentPlayer(Player player) => canPresentPlayer;

        public bool CanCaptureDomainAttack(int owner, Vector2 worldPos) => false;

        public bool Contains(int owner, Vector2 worldPos) => false;
    }

    private static void CheckResurgeRemoteAudienceFractureThenSeamProjection()
    {
        (bool prevDedServ, bool prevGameMenu, int prevMyPlayer, int prevW, int prevH) = (
            Main.dedServ,
            Main.gameMenu,
            Main.myPlayer,
            Main.screenWidth,
            Main.screenHeight
        );
        Player prevRemotePlayer = Main.player[1];
        IWeepDomainVisualHost? prevDomainHost = WeepVisualHost.Domain;
        try
        {
            (Main.dedServ, Main.gameMenu, Main.myPlayer, Main.screenWidth, Main.screenHeight) = (
                false,
                false,
                0,
                1920,
                1080
            );
            Main.player[1] = new Player { whoAmI = 1, active = true };

            Vector2 screenOrigin = new(4000f, 2000f);
            Vector2 screenSize = new(1920f, 1080f);
            Vector2 focalWorld = new(100f, 100f);
            var expected = ScreenBreakKinetics.GetResurgeSeamWorld(
                screenOrigin,
                screenSize,
                Matrix.Identity,
                1,
                focalWorld
            );

            WeepVisualHost.RegisterDomain(new StubDomainVisualHost(canPresentPlayer: true));
            var audienceScene = new Common.Visuals.Ult3D.Ult3DScene();
            var baseEvent = new UltimateFinisherBridge.ResurgeImpactEvent
            {
                Scene = audienceScene,
                OwnerSlot = 1,
                FocalPosition = focalWorld,
                ImpactPosition = focalWorld,
                ScreenOrigin = screenOrigin,
                ScreenSize = screenSize,
                SeamSeed = 0.23f,
                Target = ushort.MaxValue,
                FacingDir = 1,
                BeginFracture = true,
                ProjectFromViewport = false,
                ProjectWhenPresenting = true,
            };
            UltimateFinisherBridge.PresentResurgeImpact(in baseEvent);
            if (
                !ScreenBreakFinisherSystem.IsPresentingFor(1)
                || audienceScene.ActiveSeams.Count != 1
                || Vector2.Distance(audienceScene.ActiveSeams[0].WorldCenter, expected.WorldCenter)
                    > 0.1f
            )
                throw new InvalidOperationException(
                    "Remote audience resurge impact did not begin fracture before projecting viewport seam."
                );

            ScreenBreakFinisherSystem.ClearAll();
            WeepVisualHost.RegisterDomain(new StubDomainVisualHost(canPresentPlayer: false));
            var outsideScene = new Common.Visuals.Ult3D.Ult3DScene();
            var outsideEvent = baseEvent with { Scene = outsideScene };
            UltimateFinisherBridge.PresentResurgeImpact(in outsideEvent);
            if (
                ScreenBreakFinisherSystem.IsPresentingFor(1)
                || outsideScene.ActiveSeams.Count != 1
                || outsideScene.ActiveSeams[0].WorldCenter != focalWorld
            )
                throw new InvalidOperationException(
                    "Non-audience remote resurge impact should not start fracture or project viewport seam."
                );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            if (prevDomainHost != null)
                WeepVisualHost.RegisterDomain(prevDomainHost);
            else
                WeepVisualHost.ClearDomain();
            Main.player[1] = prevRemotePlayer;
            (Main.myPlayer, Main.dedServ, Main.gameMenu, Main.screenWidth, Main.screenHeight) = (
                prevMyPlayer,
                prevDedServ,
                prevGameMenu,
                prevW,
                prevH
            );
        }
    }
}
