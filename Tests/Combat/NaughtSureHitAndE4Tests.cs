using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class NaughtSureHitAndE4Tests
{
    internal static void Run()
    {
        TestHeldSwingDoubleHitModifyAndTracking();
        TestDomainSureHitWormDeduplicationAndRailException();
        TestDomainSureHitWormOutOfRangeAnchorFallback();
        TestE4DomainShredAndDefenseCap();
        TestSureHitDebugRendererHelpers();
        TestHeldSwingDedServAuthoritativePose();
    }

    private sealed class StubSureHitHost : NaughtHeldSwingSureHitExecutor.IHost
    {
        public bool IsExecutingSureHit { get; set; }

        public int GetRailKnotStacks(NPC target) => 0;

        public void OnSureHitApplied(
            NaughtHeldSwingActiveSlash slash,
            NPC target,
            NPC.HitInfo hit,
            int damageDone
        ) { }

        public void OnRailExecutionHit(NPC target, int damageDone) { }

        public void OnRailExecutionBatchCompleted(IReadOnlyList<NPC> struckTargets) { }

        public void TriggerMiniCut(NPC target, float cutAngle, int durationTicks) { }

        public void TriggerRailBand(
            NPC target,
            Vector2 originWorld,
            Vector2 aimDir,
            bool inDomain
        ) { }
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

    private static void TestDomainSureHitWormDeduplicationAndRailException()
    {
        NPC?[] savedNpcs = SaveAndClearNpcs();
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var owner = new Player
            {
                whoAmI = 0,
                active = true,
                position = new Vector2(0f, 0f),
                width = 20,
                height = 42,
            };
            var host = new StubSureHitHost();
            var proj = new Projectile { active = true, owner = 0 };

            // Worm anchor at slot 5 (off-rail), lower-whoAmI body at 2 (off-rail),
            // two rail segments at 6 and 8 (along +X aim ray past point-blank grace),
            // and independent EoW-style segment at 9 (realLife = -1, off-rail).
            Main.npc[2] = MakeSureHitWormNpc(2, realLife: 5, new Vector2(400f, 500f));
            Main.npc[5] = MakeSureHitWormNpc(5, realLife: 5, new Vector2(450f, 500f));
            Main.npc[6] = MakeSureHitWormNpc(6, realLife: 5, new Vector2(500f, 0f));
            Main.npc[8] = MakeSureHitWormNpc(8, realLife: 5, new Vector2(700f, 0f));
            Main.npc[9] = MakeSureHitWormNpc(9, realLife: -1, new Vector2(520f, 500f));

            var slash = new NaughtHeldSwingActiveSlash
            {
                Beat = 3,
                DomainRed = true,
                Aim = 0f,
            };
            var ctx = new NaughtHeldSwingSureHitExecutor.Context(
                proj,
                owner,
                ComboAge: 10f,
                SpeedMult: 1f,
                BeatDamage: 100,
                InDomain: true,
                IsAuthority: false,
                IsLocalOwner: false
            );

            NaughtHeldSwingSureHitExecutor.Execute(slash, in ctx, host);

            Check(
                slash.SureHitTargets.Contains(6) && slash.SureHitTargets.Contains(8),
                "Beat 3 railgun segments must NOT be worm-deduplicated."
            );
            Check(
                slash.SureHitTargets.Contains(5) && !slash.SureHitTargets.Contains(2),
                "Off-rail Domain sure-hit must hit worm anchor (5) over lower-whoAmI body (2) independently of rail hits."
            );
            Check(
                slash.SureHitTargets.Contains(9),
                "Vanilla EoW-style segment (realLife == -1) must remain independent."
            );

            // Second sweep frame must NOT re-hit worm off-rail even if a new body segment appears.
            NaughtHeldSwingSureHitExecutor.Execute(slash, in ctx, host);
            Check(
                !slash.SureHitTargets.Contains(2),
                "Second Beat 3 sweep frame must not add another off-rail hit on the same worm."
            );

            // Anchor-match echo check: arc hit on body segment (2) matches anchor (5).
            slash.ArcHitTargets.Add(2);
            Check(
                NaughtHeldSwingSureHitExecutor.HasArcHitForAnchor(slash, Main.npc[5]),
                "HasArcHitForAnchor must match worm anchor when physical arc hit a body segment."
            );
            Check(
                !NaughtHeldSwingSureHitExecutor.HasArcHitForAnchor(slash, Main.npc[9]),
                "HasArcHitForAnchor must not match an unrelated NPC."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
            Main.dedServ = prevDedServ;
        }
    }

    private static void TestDomainSureHitWormOutOfRangeAnchorFallback()
    {
        NPC?[] savedNpcs = SaveAndClearNpcs();
        bool prevDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var owner = new Player
            {
                whoAmI = 0,
                active = true,
                position = new Vector2(0f, 0f),
                width = 20,
                height = 42,
            };
            var host = new StubSureHitHost();
            var proj = new Projectile { active = true, owner = 0 };
            Main.npc[2] = MakeSureHitWormNpc(2, realLife: 5, new Vector2(400f, 500f));
            Main.npc[5] = MakeSureHitWormNpc(5, realLife: 5, new Vector2(4000f, 4000f));
            Main.npc[6] = MakeSureHitWormNpc(6, realLife: 5, new Vector2(500f, 0f));
            Main.npc[8] = MakeSureHitWormNpc(8, realLife: 5, new Vector2(700f, 0f));
            Main.npc[9] = MakeSureHitWormNpc(9, realLife: -1, new Vector2(520f, 500f));

            var ctx = new NaughtHeldSwingSureHitExecutor.Context(
                proj,
                owner,
                ComboAge: 10f,
                SpeedMult: 1f,
                BeatDamage: 100,
                InDomain: true,
                IsAuthority: false,
                IsLocalOwner: false
            );
            var fallbackSlash = new NaughtHeldSwingActiveSlash
            {
                Beat = 1,
                DomainRed = true,
                Aim = 0f,
            };
            NaughtHeldSwingSureHitExecutor.Execute(fallbackSlash, in ctx, host);
            Check(
                fallbackSlash.SureHitTargets.Contains(2)
                    && !fallbackSlash.SureHitTargets.Contains(6)
                    && !fallbackSlash.SureHitTargets.Contains(8)
                    && fallbackSlash.SureHitTargets.Contains(9),
                "Out-of-range anchor must fall back to exactly one off-rail segment (2) while keeping EoW (9)."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
            Main.dedServ = prevDedServ;
        }
    }

    private static NPC MakeSureHitWormNpc(int whoAmI, int realLife, Vector2 pos) =>
        new()
        {
            whoAmI = whoAmI,
            active = true,
            friendly = false,
            dontTakeDamage = false,
            immortal = false,
            lifeMax = 1000,
            life = 1000,
            realLife = realLife,
            position = pos,
            width = 32,
            height = 32,
        };

    private static void TestHeldSwingDoubleHitModifyAndTracking()
    {
        Player? previousPlayer = Main.player[0];
        int previousNetMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            var owner = new Player
            {
                whoAmI = 0,
                active = true,
                position = new Vector2(100f, 100f),
                width = 20,
                height = 42,
            };
            Main.player[0] = owner;

            var projectile = new Projectile { active = true, owner = 0 };
            var swing = (NaughtHeldSwing)new NaughtHeldSwing().NewInstance(projectile);
            var slash = new NaughtHeldSwingActiveSlash { Beat = 3, DomainRed = false };
            swing.ActiveSlashes.Add(slash);

            var target = new NPC
            {
                whoAmI = 7,
                active = true,
                life = 1000,
                position = new Vector2(160f, 100f),
                width = 32,
                height = 48,
            };

            Check(!swing.HasHitNPC(target.whoAmI), "Target should start unhit.");

            // Single-channel arc hit (no prior Sure-Hit): FinalDamage stays 1.0f.
            NPC.HitModifiers firstArc = new() { FinalDamage = StatModifier.Default };
            swing.ModifyHitNPC(target, ref firstArc);
            Check(
                MathF.Abs(firstArc.FinalDamage.ApplyTo(1f) - 1f) < 0.0001f,
                "Arc hit without prior Sure-Hit should deal 100% damage."
            );

            // Simulate Beat 4 Sure-Hit landing first: registers SureHitTargets without blocking arc echo.
            Check(slash.SureHitTargets.Add(target.whoAmI), "First Sure-Hit should register.");
            Check(
                !slash.SureHitTargets.Add(target.whoAmI),
                "Duplicate Sure-Hit on same beat must reject."
            );
            Check(swing.HasHitNPC(target.whoAmI), "HasHitNPC must see Sure-Hit targets.");

            // Arc hit after Sure-Hit on the same slash scales by SureHitDoubleHitMult.
            NPC.HitModifiers echoArc = new() { FinalDamage = StatModifier.Default };
            swing.ModifyHitNPC(target, ref echoArc);
            float expectedEcho = WeepBalance.SureHitDoubleHitMult;
            Check(
                MathF.Abs(echoArc.FinalDamage.ApplyTo(1f) - expectedEcho) < 0.0001f,
                $"Arc double-hit echo expected {expectedEcho}, got {echoArc.FinalDamage.ApplyTo(1f)}."
            );

            Check(
                slash.ArcHitTargets.Add(target.whoAmI),
                "Blade arc echo should register independently."
            );
            Check(!slash.ArcHitTargets.Add(target.whoAmI), "Duplicate blade arc hit must reject.");
        }
        finally
        {
            Main.player[0] = previousPlayer;
            Main.netMode = previousNetMode;
        }
    }

    private static void TestE4DomainShredAndDefenseCap()
    {
        float e4UltMult = WeepBalance.E4UltimateDamageMult;
        Check(
            MathF.Abs(e4UltMult - 1.10f) < 0.0001f,
            $"E4UltimateDamageMult expected 1.10f, got {e4UltMult}."
        );
        Check(
            MathF.Abs(WeepBalance.ActiveDomainDrShredFraction(false) - 0.10f) < 0.0001f
                && MathF.Abs(WeepBalance.ActiveDomainDrShredFraction(true) - 0.15f) < 0.0001f,
            "E4 DR shred upgrade mismatch."
        );
        Check(
            MathF.Abs(WeepBalance.ActiveDomainDefenseShredFraction(false) - 0.45f) < 0.0001f
                && MathF.Abs(WeepBalance.ActiveDomainDefenseShredFraction(true) - 0.75f) < 0.0001f,
            "E4 DEF shred upgrade mismatch."
        );
        Check(
            WeepBalance.ActiveDomainShredDurationTicks(false) == 180
                && WeepBalance.ActiveDomainShredDurationTicks(true) == 540,
            "E4 linger duration upgrade mismatch."
        );

        // Verify 0%-DR DEF shred path (45% base -> 75% E4) with clean static unregister in finally.
        bool simulatedE4 = false;
        var npc = new NPC
        {
            active = true,
            life = 100,
            realLife = -1,
        };
        npc.buffType[0] = BuffID.Bleeding;
        npc.buffTime[0] = 180;

        try
        {
            ChrysosCombatModifiers.RegisterDynamicDamageReductionShredBuff(
                BuffID.Bleeding,
                () => WeepBalance.ActiveDomainDrShredFraction(simulatedE4),
                () => WeepBalance.ActiveDomainDefenseShredFraction(simulatedE4)
            );

            float baseDefMult = ChrysosCombatModifiers.GetDefenseShredMultiplier(npc);
            Check(
                MathF.Abs(baseDefMult - (1f - 0.45f)) < 0.0001f,
                $"Base 0%-DR DEF shred expected 0.55, got {baseDefMult}."
            );

            simulatedE4 = true;
            float e4DefMult = ChrysosCombatModifiers.GetDefenseShredMultiplier(npc);
            Check(
                MathF.Abs(e4DefMult - (1f - 0.75f)) < 0.0001f,
                $"E4 0%-DR DEF shred expected 0.25, got {e4DefMult}."
            );
        }
        finally
        {
            ChrysosCombatModifiers.UnregisterDamageReductionShredBuff(BuffID.Bleeding);
        }

        Check(
            MathF.Abs(ChrysosCombatModifiers.GetDefenseShredMultiplier(npc) - 1f) < 0.0001f,
            "UnregisterDamageReductionShredBuff must fully restore neutral defense multiplier."
        );
    }

    private static void TestSureHitDebugRendererHelpers()
    {
        Check(
            NaughtSureHitDebugRenderer.ResolveSureHitDebugColor(
                alreadyHit: true,
                accepted: true,
                isRailExecution: true
            ) == NaughtSureHitDebugTuning.HitTarget,
            "Already-hit debug color mismatch."
        );
        Check(
            NaughtSureHitDebugRenderer.ResolveSureHitDebugColor(
                alreadyHit: false,
                accepted: false,
                isRailExecution: false
            ) == NaughtSureHitDebugTuning.RejectedTarget,
            "Rejected debug color mismatch."
        );
        Check(
            NaughtSureHitDebugRenderer.ResolveSureHitDebugColor(
                alreadyHit: false,
                accepted: true,
                isRailExecution: true
            ) == NaughtSureHitDebugTuning.PrecisionTarget,
            "Precision rail debug color mismatch."
        );
        Check(
            NaughtSureHitDebugRenderer.ResolveSureHitDebugColor(
                alreadyHit: false,
                accepted: true,
                isRailExecution: false
            ) == NaughtSureHitDebugTuning.DomainTarget,
            "Domain debug color mismatch."
        );

        Check(
            NaughtSureHitDebugRenderer.IsSureHitDebugChecking(
                10f,
                10f + NaughtSureHitDebugTuning.CheckAgeTolerance * 0.5f
            )
                && !NaughtSureHitDebugRenderer.IsSureHitDebugChecking(
                    10f,
                    10f + NaughtSureHitDebugTuning.CheckAgeTolerance + 1f
                ),
            "IsSureHitDebugChecking tolerance mismatch."
        );

        var viewport = new Rectangle(0, 0, 800, 600);
        var nearVisible = new NPC
        {
            position = new Vector2(120f, 100f),
            width = 32,
            height = 32,
        };
        var offscreen = new NPC
        {
            position = new Vector2(900f, 100f),
            width = 32,
            height = 32,
        };
        Check(
            NaughtSureHitDebugRenderer.IsNearbyAndVisible(
                nearVisible,
                new Vector2(100f, 100f),
                maxRangeSq: 400f * 400f,
                viewport
            ),
            "Nearby visible NPC should pass visibility filter."
        );
        Check(
            !NaughtSureHitDebugRenderer.IsNearbyAndVisible(
                nearVisible,
                new Vector2(100f, 100f),
                maxRangeSq: 10f * 10f,
                viewport
            ),
            "Out-of-range NPC should fail visibility filter."
        );
        Check(
            !NaughtSureHitDebugRenderer.IsNearbyAndVisible(
                offscreen,
                new Vector2(780f, 100f),
                maxRangeSq: 400f * 400f,
                viewport
            ),
            "Offscreen NPC should fail visibility filter."
        );
    }

    private static void TestHeldSwingDedServAuthoritativePose()
    {
        Player? previousPlayer = Main.player[0];
        bool previousDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var owner = new Player
            {
                whoAmI = 0,
                active = true,
                position = new Vector2(240f, 180f),
                width = 20,
                height = 42,
                direction = 1,
                heldProj = -1,
                itemTime = 0,
                itemAnimation = 0,
                itemRotation = 0.42f,
            };
            Main.player[0] = owner;

            var projectile = new Projectile
            {
                whoAmI = 19,
                active = true,
                owner = 0,
                timeLeft = 1,
                Center = Vector2.Zero,
            };
            var swing = (NaughtHeldSwing)new NaughtHeldSwing().NewInstance(projectile);
            swing.ActiveSlashes.Add(new NaughtHeldSwingActiveSlash { Facing = -1 });

            swing.UpdateAuthoritativePose();
            AssertAuthoritativePose(Main.player[0], projectile, expectedFacing: -1);

            var presenter = new NaughtHeldSwingBladePresenter();
            presenter.UpdateClientPlayerPose(owner, 0);
            Check(
                MathF.Abs(owner.itemRotation - 0.42f) < 0.0001f,
                "NaughtHeldSwingBladePresenter.UpdateClientPlayerPose must be a no-op on dedServ."
            );
        }
        finally
        {
            Main.player[0] = previousPlayer;
            Main.dedServ = previousDedServ;
        }
    }

    private static void AssertAuthoritativePose(
        Player owner,
        Projectile projectile,
        int expectedFacing
    )
    {
        Check(
            owner.heldProj == projectile.whoAmI
                && owner.direction == expectedFacing
                && owner.itemTime == 2
                && owner.itemAnimation == 2
                && projectile.timeLeft == 10
                && Vector2.DistanceSquared(projectile.Center, owner.MountedCenter) < 0.001f,
            "NaughtHeldSwing.UpdateAuthoritativePose failed to apply authoritative entity state on dedServ."
        );
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
