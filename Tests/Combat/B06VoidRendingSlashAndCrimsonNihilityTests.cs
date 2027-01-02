using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class B06VoidRendingSlashAndCrimsonNihilityTests
{
    private sealed class StubKnotVisualHost : IWeepKnotVisualHost
    {
        public bool TryGetNpcGeneration(NPC npc, out uint generation)
        {
            generation = 42u;
            return true;
        }

        public void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPosition) { }

        public bool TryGetWitheredRiverVisualState(
            NPC npc,
            out float fade,
            out float flash,
            out float seed
        )
        {
            fade = flash = seed = 0f;
            return false;
        }

        public NPC ResolveKnotAnchor(NPC npc) => npc;

        public int GetKnotStackCount(NPC npc) => 0;

        public Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss)
        {
            isBoss = false;
            return Vector2.Zero;
        }
    }

    internal static void Run()
    {
        TestRailModifiersDropGuaranteedCritAndKeepDefPenAndKnotBonus();
        TestPointBlankGraceTightenedTo48Px();
        TestRailCallbackAndVisualRoutingExclusivity();
        TestPureRailBandLifecycle();
        TestRailBandAndMiniCutComposition();
        TestRailBandAndSeverExpiryComposition();
        TestCrimsonNihilityRejectsNonEnemyAndDeadOwner();
    }

    private sealed class RecordingHost : NaughtHeldSwingSureHitExecutor.IHost
    {
        public bool IsExecutingSureHit { get; set; }
        public int KnotStacks { get; set; }
        public int RailHitCalls { get; private set; }
        public int MiniCutCalls { get; private set; }
        public int RailBandCalls { get; private set; }
        public bool LastRailBandInDomain { get; private set; }

        public int GetRailKnotStacks(NPC target) => KnotStacks;

        public void OnSureHitApplied(
            NaughtHeldSwingActiveSlash slash,
            NPC target,
            NPC.HitInfo hit,
            int damageDone
        ) { }

        public void OnRailExecutionHit(NPC target, int damageDone) => RailHitCalls++;

        public void OnRailExecutionBatchCompleted(IReadOnlyList<NPC> struckTargets) { }

        public void TriggerMiniCut(NPC target, float cutAngle, int durationTicks) => MiniCutCalls++;

        public void TriggerRailBand(NPC target, Vector2 originWorld, Vector2 aimDir, bool inDomain)
        {
            RailBandCalls++;
            LastRailBandInDomain = inDomain;
        }
    }

    private static void TestRailModifiersDropGuaranteedCritAndKeepDefPenAndKnotBonus()
    {
        var host = new RecordingHost { KnotStacks = 6 };
        var npc = new NPC
        {
            whoAmI = 1,
            active = true,
            life = 500,
            lifeMax = 500,
        };
        var modifiers = new NPC.HitModifiers
        {
            FinalDamage = StatModifier.Default,
            ScalingArmorPenetration = AddableFloat.Zero,
        };

        NaughtHeldSwingSureHitExecutor.ApplyRailExecutionModifiers(host, npc, ref modifiers);

        // Must NOT force guaranteed CRIT when crit roll is false.
        var nonCritHit = modifiers.ToHitInfo(100, false, 0f);
        Check(
            !nonCritHit.Crit,
            "Void-Rending Slash must not force guaranteed CRIT on non-crit rolls."
        );

        // Normal crit roll still crits.
        var rolledCritHit = modifiers.ToHitInfo(100, true, 0f);
        Check(rolledCritHit.Crit, "Void-Rending Slash must still allow normal CRIT rolls.");

        // Keeps Scaling DEF Pen and Crimson Knot Final DMG scaling.
        Check(
            MathF.Abs(modifiers.ScalingArmorPenetration.Value - WeepBalance.SureHitRailDefPen)
                < 0.0001f,
            "Void-Rending Slash lost ScalingArmorPenetration bonus."
        );
        float expectedFinal = 1f + 6 * WeepBalance.SureHitRailKnotBonusPerStack;
        Check(
            MathF.Abs(modifiers.FinalDamage.ApplyTo(1f) - expectedFinal) < 0.0001f,
            $"Void-Rending Slash knot scaling expected {expectedFinal}, got {modifiers.FinalDamage.ApplyTo(1f)}."
        );
    }

    private static void TestPointBlankGraceTightenedTo48Px()
    {
        Check(
            MathF.Abs(WeepBalance.SureHitPointBlankGracePx - 48f) < 0.0001f,
            $"SureHitPointBlankGracePx expected 48f, got {WeepBalance.SureHitPointBlankGracePx}."
        );

        NPC?[] savedNpcs = SaveAndClearNpcs();
        try
        {
            Vector2 ownerCenter = new(500f, 500f);
            Vector2 aimDir = Vector2.UnitX;

            // Behind player with closest hitbox edge 60px away (>48px grace, outside forward corridor) -> NOT rail.
            NPC behind60 = MakeEnemy(1, new Vector2(500f - 60f - 32f, 500f - 16f), 32, 32);
            // Behind player with closest hitbox edge 30px away (<=48px grace) -> IS rail.
            NPC hugging30 = MakeEnemy(2, new Vector2(500f - 30f - 32f, 500f - 16f), 32, 32);
            // Forward corridor at 800px inside Domain -> IS rail.
            NPC forwardCorridor = MakeEnemy(3, new Vector2(500f + 800f, 500f - 16f), 32, 32);
            // Forward but off-corridor (Y offset 90px > 45px half-width + 16px half-height) -> off-rail inside Domain.
            NPC offCorridor = MakeEnemy(4, new Vector2(500f + 400f, 500f + 90f), 32, 32);

            bool hitBehind = NaughtSureHitEvaluator.IsSureHitTarget(
                ownerCenter,
                behind60,
                alreadyHit: false,
                beat: 3,
                inDomain: true,
                aimDir,
                out bool behindRail
            );
            Check(
                hitBehind && !behindRail,
                "Enemy 60px behind player must NOT qualify as rail execution inside Domain."
            );

            bool hitHugging = NaughtSureHitEvaluator.IsSureHitTarget(
                ownerCenter,
                hugging30,
                alreadyHit: false,
                beat: 3,
                inDomain: true,
                aimDir,
                out bool huggingRail
            );
            Check(
                hitHugging && huggingRail,
                "Enemy within 48px point-blank grace must qualify as rail execution."
            );

            bool hitForward = NaughtSureHitEvaluator.IsSureHitTarget(
                ownerCenter,
                forwardCorridor,
                alreadyHit: false,
                beat: 3,
                inDomain: true,
                aimDir,
                out bool forwardRail
            );
            Check(
                hitForward && forwardRail,
                "Enemy inside forward 45px-half-width corridor must qualify as rail execution."
            );

            bool hitOff = NaughtSureHitEvaluator.IsSureHitTarget(
                ownerCenter,
                offCorridor,
                alreadyHit: false,
                beat: 3,
                inDomain: true,
                aimDir,
                out bool offRail
            );
            Check(
                hitOff && !offRail,
                "Enemy outside forward corridor inside Domain must be off-rail Horizon Cut."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestRailCallbackAndVisualRoutingExclusivity()
    {
        var host = new RecordingHost();
        var owner = new Player
        {
            whoAmI = 0,
            active = true,
            position = new Vector2(100f, 100f),
            width = 20,
            height = 42,
        };
        var target = new NPC
        {
            whoAmI = 3,
            active = true,
            position = new Vector2(300f, 100f),
            width = 32,
            height = 32,
        };
        var proj = new Projectile { active = true, owner = 0 };
        var slash = new NaughtHeldSwingActiveSlash
        {
            Beat = 3,
            Aim = 0f,
            DomainRed = true,
        };
        var ctx = new NaughtHeldSwingSureHitExecutor.Context(
            proj,
            owner,
            ComboAge: 10f,
            SpeedMult: 1f,
            BeatDamage: 100,
            InDomain: true,
            IsAuthority: true,
            IsLocalOwner: true
        );

        // Off-rail Horizon Cut: NO OnRailExecutionHit, calls TriggerMiniCut, NO TriggerRailBand.
        NaughtHeldSwingSureHitExecutor.NotifyRailExecutionIfApplicable(
            host,
            target,
            damageDone: 100,
            isRailExecution: false
        );
        NaughtHeldSwingSureHitExecutor.DispatchPostStrikeVisual(
            slash,
            in ctx,
            host,
            target,
            targetIndex: 0,
            isRailExecution: false
        );
        Check(
            host.RailHitCalls == 0 && host.MiniCutCalls == 1 && host.RailBandCalls == 0,
            "Off-rail Horizon Cut must call TriggerMiniCut and never rail callbacks."
        );

        // Rail execution with 0 damage: NO OnRailExecutionHit.
        NaughtHeldSwingSureHitExecutor.NotifyRailExecutionIfApplicable(
            host,
            target,
            damageDone: 0,
            isRailExecution: true
        );
        Check(host.RailHitCalls == 0, "Zero-damage rail hit must not apply Crimson Nihility.");

        // Rail execution with positive damage: calls OnRailExecutionHit + TriggerRailBand, NOT TriggerMiniCut.
        NaughtHeldSwingSureHitExecutor.NotifyRailExecutionIfApplicable(
            host,
            target,
            damageDone: 120,
            isRailExecution: true
        );
        NaughtHeldSwingSureHitExecutor.DispatchPostStrikeVisual(
            slash,
            in ctx,
            host,
            target,
            targetIndex: 1,
            isRailExecution: true
        );
        Check(
            host.RailHitCalls == 1
                && host.MiniCutCalls == 1
                && host.RailBandCalls == 1
                && host.LastRailBandInDomain,
            "Rail execution must invoke OnRailExecutionHit + TriggerRailBand and skip TriggerMiniCut."
        );
    }

    private static void TestPureRailBandLifecycle()
    {
        RunDismemberVisualTest(
            static (npc, system) =>
            {
                bool triggered = NihilityDismember.TriggerRailBand(
                    npc,
                    new Vector2(200f, 300f),
                    Vector2.UnitX,
                    inDomain: true
                );
                Check(triggered, "NihilityDismember.TriggerRailBand should succeed on active NPC.");
                Check(
                    NihilityDismember.Actors.Count == 1,
                    "Expected 1 pure rail-band SeveredActor."
                );

                SeveredActor actor = NihilityDismember.Actors[0];
                Check(
                    actor.IsPureRailBand && actor.Planes.Count == 0 && actor.HasActiveContent,
                    "Pure rail-band actor must have Planes.Count == 0 and IsPureRailBand == true."
                );
                Check(
                    NihilityDismemberRender.ShouldCaptureActor(actor),
                    "Pure rail-band actor must be admitted for snapshot capture."
                );
                Check(
                    MathF.Abs(NihilityRailBand.ComputeIntensity(in actor.RailBand) - 1f) < 0.0001f,
                    "Rail band intensity must start at 1.0 on snap."
                );
                float fullFlash = NihilityRailBand.ComputeSnapFlash(
                    in actor.RailBand,
                    softenFlashes: false
                );
                float softFlash = NihilityRailBand.ComputeSnapFlash(
                    in actor.RailBand,
                    softenFlashes: true
                );
                Check(
                    fullFlash > softFlash && softFlash > 0f,
                    "SoftenScreenBreakFlashes must cap initial rail-band snap flash."
                );

                for (int tick = 0; tick < NihilityDismemberTuning.RailBandDurationTicks - 1; tick++)
                    system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 1
                        && NihilityDismember.Actors[0].RailBand.Active,
                    "Pure rail-band actor must remain alive until RailBandDurationTicks."
                );
                system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 0,
                    "Pure rail-band actor must retire cleanly after RailBandDurationTicks."
                );
            }
        );
    }

    private static void TestRailBandAndMiniCutComposition()
    {
        RunDismemberVisualTest(
            static (npc, system) =>
            {
                Check(
                    NihilityDismember.TriggerMiniCut(npc, 0.5f, durationTicks: 30, holdTicks: 0),
                    "MiniCut trigger failed."
                );
                Check(
                    NihilityDismember.TriggerRailBand(
                        npc,
                        new Vector2(200f, 300f),
                        Vector2.UnitX,
                        false
                    ),
                    "RailBand composition trigger failed."
                );
                Check(
                    NihilityDismember.Actors.Count == 1
                        && NihilityDismember.Actors[0].Planes.Count == 1
                        && NihilityDismember.Actors[0].RailBand.Active,
                    "RailBand must compose on existing MiniCut actor without duplicating actors."
                );
                for (int tick = 0; tick < NihilityDismemberTuning.RailBandDurationTicks; tick++)
                    system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 1
                        && !NihilityDismember.Actors[0].RailBand.Active
                        && NihilityDismember.Actors[0].Planes.Count == 1,
                    "After RailBand expires, co-existing MiniCut plane must keep rendering until its own expiry."
                );
                for (int tick = NihilityDismemberTuning.RailBandDurationTicks; tick < 30; tick++)
                    system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 0,
                    "Composed MiniCut + RailBand actor must retire once both effects expire."
                );
            }
        );
    }

    private static void TestRailBandAndSeverExpiryComposition()
    {
        RunDismemberVisualTest(
            static (npc, system) =>
            {
                Check(
                    NihilityDismember.Trigger(npc, npc.Center, 0.35f, duration: 8, holdFrames: 0),
                    "Sever trigger failed."
                );
                for (int tick = 0; tick < 5; tick++)
                    system.PostUpdateEverything();

                Check(
                    NihilityDismember.TriggerRailBand(
                        npc,
                        new Vector2(200f, 300f),
                        Vector2.UnitX,
                        inDomain: true
                    ),
                    "RailBand trigger on active sever actor failed."
                );
                Check(
                    NihilityDismember.Actors.Count == 1
                        && NihilityDismember.Actors[0].MaxAge == 8
                        && NihilityDismember.Actors[0].Planes.Count == 1
                        && NihilityDismember.Actors[0].RailBand.Active,
                    "RailBand must compose onto a sever actor without extending its MaxAge."
                );

                for (int tick = 0; tick < 3; tick++)
                    system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 1
                        && NihilityDismember.Actors[0].Planes.Count == 0
                        && NihilityDismember.Actors[0].IsPureRailBand,
                    "Expired sever planes must clear at original MaxAge while RailBand stays active."
                );

                for (int tick = 3; tick < NihilityDismemberTuning.RailBandDurationTicks; tick++)
                    system.PostUpdateEverything();
                Check(
                    NihilityDismember.Actors.Count == 0,
                    "Actor must retire once remaining RailBand ticks finish."
                );
            }
        );
    }

    private static void RunDismemberVisualTest(Action<NPC, NihilityDismember> testBody)
    {
        NPC?[] savedNpcs = SaveAndClearNpcs();
        bool savedDedServ = Main.dedServ;
        int savedNetMode = Main.netMode;
        IWeepKnotVisualHost? savedKnots = WeepVisualHost.Knots;
        try
        {
            Main.dedServ = false;
            Main.netMode = NetmodeID.SinglePlayer;
            WeepVisualHost.RegisterKnots(new StubKnotVisualHost());
            NihilityDismember.ResetSession();

            NPC npc = MakeEnemy(5, new Vector2(400f, 300f), 40, 60);
            npc.type = NPCID.TargetDummy;
            testBody(npc, new NihilityDismember());
        }
        finally
        {
            NihilityDismember.ResetSession();
            if (savedKnots != null)
                WeepVisualHost.RegisterKnots(savedKnots);
            else
                WeepVisualHost.ClearKnots();
            Main.dedServ = savedDedServ;
            Main.netMode = savedNetMode;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestCrimsonNihilityRejectsNonEnemyAndDeadOwner()
    {
        NPC?[] savedNpcs = SaveAndClearNpcs();
        try
        {
            var friendly = new NPC
            {
                whoAmI = 2,
                active = true,
                friendly = true,
                life = 250,
                lifeMax = 250,
            };
            Main.npc[2] = friendly;

            var enemy = MakeEnemy(3, new Vector2(200f, 200f), 32, 32);
            var deadOwner = new Player
            {
                whoAmI = 0,
                active = true,
                dead = true,
                ghost = false,
            };
            var aliveOwner = new Player
            {
                whoAmI = 0,
                active = true,
                dead = false,
                ghost = false,
            };

            int calls = 0;
            int Capture(Player _, NPC __, int ___, int dur)
            {
                calls++;
                return dur;
            }

            var friendlyReq = new NaughtDebuffApplier.RailCrimsonNihilityRequest(
                aliveOwner,
                friendly,
                100,
                HasAuthority: true,
                IsFullDomainActive: true,
                IsTargetInFullDomain: true,
                HasEidolon4: false
            );
            var deadOwnerReq = friendlyReq with { Player = deadOwner, Target = enemy };
            NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in friendlyReq, Capture);
            NaughtDebuffApplier.TryApplyCrimsonNihilityFromRail(in deadOwnerReq, Capture);
            Check(calls == 0, "Crimson Nihility must reject friendly NPCs and dead owners.");
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static NPC MakeEnemy(int whoAmI, Vector2 pos, int width, int height)
    {
        var npc = new NPC
        {
            whoAmI = whoAmI,
            active = true,
            friendly = false,
            dontTakeDamage = false,
            immortal = false,
            lifeMax = 1000,
            life = 1000,
            realLife = -1,
            position = pos,
            width = width,
            height = height,
        };
        Main.npc[whoAmI] = npc;
        return npc;
    }

    private static NPC?[] SaveAndClearNpcs()
    {
        var saved = new NPC?[Main.maxNPCs];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            saved[i] = Main.npc[i];
            Main.npc[i] = new NPC { whoAmI = i };
        }
        return saved;
    }

    private static void RestoreNpcs(NPC?[] saved)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
            Main.npc[i] = saved[i];
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
