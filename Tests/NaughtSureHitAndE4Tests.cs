using System;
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
        TestE4DomainShredAndDefenseCap();
        TestSureHitDebugRendererHelpers();
        TestHeldSwingDedServAuthoritativePose();
    }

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
            var slash = new NaughtHeldSwing.ActiveSlash { Beat = 3, DomainRed = false };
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
            MathF.Abs(e4UltMult - 1.18f) < 0.0001f,
            $"E4UltimateDamageMult expected 1.18f, got {e4UltMult}."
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
            swing.ActiveSlashes.Add(new NaughtHeldSwing.ActiveSlash { Facing = -1 });

            swing.UpdateAuthoritativePose();
            AssertAuthoritativePose(Main.player[0], projectile, expectedFacing: -1);

            var presenter = new NaughtHeldSwingBladePresenter();
            presenter.UpdateClientPlayerPose(owner);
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
