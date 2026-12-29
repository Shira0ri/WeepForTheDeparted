using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Tests;

internal static class Stage5CandidateDTests
{
    private sealed class ArbitrarilyNamedTestProjectile : WeepProjectile
    {
        internal override WeepBalance.ProjectileKind ProjectileKind =>
            WeepBalance.ProjectileKind.NaughtExWave | WeepBalance.ProjectileKind.TrueUltimateStrike;
    }

    private sealed class NonCritDamageClass : DamageClass
    {
        public override bool UseStandardCritCalcs => false;
    }

    internal static void Run()
    {
        TestProjectileClearDoesNotAdvanceWorldGen();
        TestAllProjectileSubclassesVirtualKinds();
        TestSetStaticDefaultsVirtualRegistration();
        TestMergedBladePresenterPoseAndSmear();
        TestMergedBladePresenterDedServNoOp();
        TestE1StrikeAndNativeCritPreconditions();
        TestE1NativeCritBonusRoll();
        TestClientSyncWithCharmRuntime();
        TestInkSplashPassScopeDefaultDispose();
    }

    private static void TestProjectileClearDoesNotAdvanceWorldGen()
    {
        uint genBeforeClear = WeepBalance.WorldGeneration;
        WeepProjectileKinds.Clear();
        Check(
            WeepBalance.WorldGeneration == genBeforeClear,
            "WeepProjectileKinds.Clear must not advance WeepBalance.WorldGeneration."
        );

        WeepBalance.AdvanceWorldGeneration();
        Check(
            WeepBalance.WorldGeneration == genBeforeClear + 1u,
            "WeepBalance.AdvanceWorldGeneration must increment WorldGeneration."
        );
    }

    private static void TestAllProjectileSubclassesVirtualKinds()
    {
        try
        {
            (WeepProjectile Projectile, WeepBalance.ProjectileKind Expected)[] expectedKinds =
            [
                (
                    new SlashedDreamUltimate(),
                    WeepBalance.ProjectileKind.SlashedDreamUltimate
                        | WeepBalance.ProjectileKind.TrueUltimateStrike
                ),
                (
                    new ThunderCoreBolt(),
                    WeepBalance.ProjectileKind.ThunderCoreBolt
                        | WeepBalance.ProjectileKind.TrueUltimateStrike
                ),
                (
                    new BloodBlossomNeedle(),
                    WeepBalance.ProjectileKind.BloodBlossomNeedle
                        | WeepBalance.ProjectileKind.TrueUltimateStrike
                ),
                (
                    new VoidFissure(),
                    WeepBalance.ProjectileKind.VoidFissure
                        | WeepBalance.ProjectileKind.TrueUltimateStrike
                ),
                (
                    new NaughtExWave(),
                    WeepBalance.ProjectileKind.NaughtExWave
                        | WeepBalance.ProjectileKind.TrueUltimateStrike
                ),
                (new NaughtClone(), WeepBalance.ProjectileKind.NaughtClone),
                (new NaughtDash(), WeepBalance.ProjectileKind.NaughtDash),
                (new BloodLotusShockwave(), WeepBalance.ProjectileKind.BloodLotusShockwave),
                (new MirageWeftThread(), WeepBalance.ProjectileKind.MirageWeftThread),
                (
                    new NaughtHeldSwing(),
                    WeepBalance.ProjectileKind.NaughtHeldSwing
                        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike
                ),
                (
                    new NaughtSlashVisual(),
                    WeepBalance.ProjectileKind.NaughtSlashVisual
                        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike
                ),
                (
                    new NaughtCycleSlash(),
                    WeepBalance.ProjectileKind.NaughtCycleSlash
                        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike
                ),
                (
                    new OctoboltCrossRift(),
                    WeepBalance.ProjectileKind.OctoboltCrossRift
                        | WeepBalance.ProjectileKind.E6InheritedUltimateStrike
                ),
            ];

            VerifyRegisteredProjectileKinds(expectedKinds, baseType: 900);
        }
        finally
        {
            WeepProjectileKinds.Clear();
        }
    }

    private static void VerifyRegisteredProjectileKinds(
        (WeepProjectile Projectile, WeepBalance.ProjectileKind Expected)[] expectedKinds,
        int baseType
    )
    {
        for (int i = 0; i < expectedKinds.Length; i++)
        {
            (WeepProjectile proj, WeepBalance.ProjectileKind expected) = expectedKinds[i];
            Check(
                proj.ProjectileKind == expected,
                $"{proj.GetType().Name}.ProjectileKind mismatch: got {proj.ProjectileKind}, expected {expected}."
            );
            int fakeType = baseType + i;
            WeepProjectileKinds.Register(fakeType, proj.ProjectileKind);
            Check(
                WeepProjectileKinds.HasFlag(fakeType, expected),
                $"WeepProjectileKinds.HasFlag failed for {proj.GetType().Name}."
            );
        }

        Check(
            WeepProjectileKinds.SlashedDreamUltimateType == baseType + 0
                && WeepProjectileKinds.ThunderCoreBoltType == baseType + 1
                && WeepProjectileKinds.BloodBlossomNeedleType == baseType + 2
                && WeepProjectileKinds.VoidFissureType == baseType + 3
                && WeepProjectileKinds.NaughtExWaveType == baseType + 4
                && WeepProjectileKinds.NaughtCloneType == baseType + 5
                && WeepProjectileKinds.NaughtDashType == baseType + 6
                && WeepProjectileKinds.BloodLotusShockwaveType == baseType + 7
                && WeepProjectileKinds.MirageWeftThreadType == baseType + 8
                && WeepProjectileKinds.NaughtHeldSwingType == baseType + 9,
            "WeepProjectileKinds cached type IDs did not match registered kinds."
        );
    }

    private static void TestSetStaticDefaultsVirtualRegistration()
    {
        try
        {
            var trail = new NaughtDashTrail();
            Check(
                trail.ProjectileKind == WeepBalance.ProjectileKind.None,
                "NaughtDashTrail must inherit ProjectileKind.None."
            );
            WeepProjectileKinds.Register(940, trail.ProjectileKind);
            Check(
                !WeepProjectileKinds.HasFlag(940, WeepBalance.ProjectileKind.TrueUltimateStrike)
                    && !WeepProjectileKinds.HasFlag(
                        940,
                        WeepBalance.ProjectileKind.E6InheritedUltimateStrike
                    ),
                "ProjectileKind.None must not register any flags."
            );

            var customProj = new ArbitrarilyNamedTestProjectile();
            const int CustomTypeId = 950;
            customProj.RegisterStaticDefaults(CustomTypeId);
            Check(
                WeepProjectileKinds.IsNaughtExWave(CustomTypeId)
                    && WeepProjectileKinds.HasFlag(
                        CustomTypeId,
                        WeepBalance.ProjectileKind.TrueUltimateStrike
                    ),
                "WeepProjectile.RegisterStaticDefaults must register via virtual ProjectileKind."
            );
        }
        finally
        {
            WeepProjectileKinds.Clear();
        }
    }

    private static void TestMergedBladePresenterPoseAndSmear()
    {
        bool previousDedServ = Main.dedServ;
        try
        {
            Main.dedServ = false;
            Player owner = CreateTestPlayer();
            NaughtSlashArcDef def = NaughtSlashArcGeometry.BuildBeatDef(0, 0f, 1, 140f, 0.25f);
            var input = new NaughtHeldSwingBladePresenter.SlashPoseInput(
                0f,
                0,
                false,
                0f,
                1,
                140f,
                0f,
                0f,
                false
            );
            var presenter = new NaughtHeldSwingBladePresenter();

            presenter.UpdateBladePose(owner, 0, owner.MountedCenter, in def, in input, 0f, 1f);
            Check(presenter.HasGatherSource, "Gather pose should initialize HasGatherSource.");
            Check(
                presenter.TryGetArmPose(
                    out _,
                    out Player.CompositeArmStretchAmount frontStretch,
                    out _,
                    out _
                )
                    && frontStretch == Player.CompositeArmStretchAmount.ThreeQuarters,
                "Gather pose should use ThreeQuarters front arm stretch."
            );

            float gatherRot = presenter.Rotation;
            presenter.UpdateBladePose(
                owner,
                0,
                owner.MountedCenter,
                in def,
                in input,
                def.GatherFrames + 2f,
                1f
            );
            float sweepRot = presenter.Rotation;
            Check(
                MathF.Abs(MathHelper.WrapAngle(sweepRot - gatherRot)) > 0.09f,
                "Sweep tick should advance blade rotation enough to record a smear slice."
            );
            Check(
                presenter.NeedsFarBladeDraw,
                "Recorded smear slice should keep NeedsFarBladeDraw active."
            );

            presenter.NotifyHitRecoil(owner, in def, aim: 0f, facing: 1);
            presenter.UpdateBladePose(
                owner,
                0,
                owner.MountedCenter,
                in def,
                in input,
                def.GatherFrames + 2f,
                1f
            );
            Check(
                MathF.Abs(MathHelper.WrapAngle(presenter.Rotation - sweepRot)) > 0.01f,
                "NotifyHitRecoil should shift blade rotation on the next pose update."
            );

            presenter.ClearBladePose();
            Check(!presenter.HasGatherSource, "ClearBladePose must clear HasGatherSource.");
            Check(
                !presenter.TryGetArmPose(out _, out _, out _, out _),
                "ClearBladePose must report inactive arm pose."
            );
            Check(
                presenter.NeedsFarBladeDraw,
                "Smear slices should linger for remaining smear ticks after ClearBladePose."
            );
            for (int i = 0; i < 4; i++)
                presenter.ClearBladePose();
            Check(
                !presenter.NeedsFarBladeDraw,
                "Smear slices should expire after enough idle ClearBladePose ticks."
            );
        }
        finally
        {
            Main.dedServ = previousDedServ;
        }
    }

    private static void TestMergedBladePresenterDedServNoOp()
    {
        bool previousDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            Player owner = CreateTestPlayer();
            NaughtSlashArcDef def = NaughtSlashArcGeometry.BuildBeatDef(0, 0f, 1, 140f, 0.25f);
            var input = new NaughtHeldSwingBladePresenter.SlashPoseInput(
                0f,
                0,
                false,
                0f,
                1,
                140f,
                0f,
                0f,
                false
            );
            var presenter = new NaughtHeldSwingBladePresenter();
            presenter.UpdateBladePose(owner, 0, owner.MountedCenter, in def, in input, 0f, 1f);
            Check(!presenter.HasGatherSource, "UpdateBladePose must be a no-op on dedServ.");
        }
        finally
        {
            Main.dedServ = previousDedServ;
        }
    }

    private static void TestE1StrikeAndNativeCritPreconditions()
    {
        DamageClass trueMelee = WeepCompatibility.TrueMelee;
        DamageClass ranged = DamageClass.Ranged;
        var nonCrit = new NonCritDamageClass();

        Check(
            NaughtCombatMath.CanApplyE1CritToStrike(trueMelee, null, true, true),
            "CanApplyE1CritToStrike should pass when all 5 preconditions hold."
        );
        Check(
            !NaughtCombatMath.CanApplyE1CritToStrike(trueMelee, true, true, true),
            "CanApplyE1CritToStrike must reject explicit crit."
        );
        Check(
            !NaughtCombatMath.CanApplyE1CritToStrike(trueMelee, null, false, true),
            "CanApplyE1CritToStrike must reject applyHitModifiers=false."
        );
        Check(
            !NaughtCombatMath.CanApplyE1CritToStrike(trueMelee, null, true, false),
            "CanApplyE1CritToStrike must reject hasEidolon1=false."
        );
        Check(
            !NaughtCombatMath.CanApplyE1CritToStrike(ranged, null, true, true),
            "CanApplyE1CritToStrike must reject non-TrueMelee damage classes."
        );
        Check(
            !NaughtCombatMath.CanApplyE1CritToStrike(nonCrit, null, true, true),
            "CanApplyE1CritToStrike must reject non-standard crit damage classes."
        );

        Check(
            NaughtCombatMath.CanApplyE1NativeCritBonus(trueMelee, false, true, 50),
            "CanApplyE1NativeCritBonus should pass when all 5 preconditions hold."
        );
        Check(
            !NaughtCombatMath.CanApplyE1NativeCritBonus(trueMelee, true, true, 50),
            "CanApplyE1NativeCritBonus must reject inside StrikeNPC."
        );
        Check(
            !NaughtCombatMath.CanApplyE1NativeCritBonus(trueMelee, false, true, 100),
            "CanApplyE1NativeCritBonus must reject baseCritChanceForNative >= 100."
        );
        Check(
            !NaughtCombatMath.CanApplyE1NativeCritBonus(ranged, false, true, 50),
            "CanApplyE1NativeCritBonus must reject non-TrueMelee damage classes."
        );
        Check(
            !NaughtCombatMath.CanApplyE1NativeCritBonus(nonCrit, false, true, 50),
            "CanApplyE1NativeCritBonus must reject non-standard crit damage classes."
        );
    }

    private static void TestE1NativeCritBonusRoll()
    {
        UnifiedRandom savedRand = Main.rand;
        try
        {
            Main.rand = new UnifiedRandom(123);
            var noDebuffMods = new NPC.HitModifiers();
            NaughtCombatMath.ApplyE1NativeCritBonus(0, ref noDebuffMods, WeepBalance.Active, 99);
            var noDebuffHit = noDebuffMods.ToHitInfo(100, crit: false, 0f);
            Check(!noDebuffHit.Crit, "ApplyE1NativeCritBonus must not set crit with 0 debuffs.");

            var guaranteedMods = new NPC.HitModifiers();
            NaughtCombatMath.ApplyE1NativeCritBonus(1, ref guaranteedMods, WeepBalance.Active, 99);
            var guaranteedHit = guaranteedMods.ToHitInfo(100, crit: false, 0f);
            Check(
                guaranteedHit.Crit,
                "ApplyE1NativeCritBonus should set crit when extra roll chance reaches 100%."
            );
        }
        finally
        {
            Main.rand = savedRand;
        }
    }

    private static void TestClientSyncWithCharmRuntime()
    {
        bool prevDedServ = Main.dedServ;
        int prevNetMode = Main.netMode;
        int prevMyPlayer = Main.myPlayer;
        try
        {
            Main.dedServ = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            var player = new Player { whoAmI = 0, active = true };
            var charms = new NaughtCharmRuntime
            {
                VoidPhasingTimer = 12,
                VoidPhasingCooldown = 30,
                StillWaterFocusTimer = WeepBalance.StillWaterFocusDurationTicks,
                EmancipatorCritBuffTimer = 20,
                SiphonMoveSpeedTimer = 15,
                FleetingStepSlowTimer = 16,
            };
            charms.Equipped[0] = "StillWater";
            var sync = new NaughtClientSync();
            sync.UpdateAmbientEffects(player, charms, false, false, true);
            charms.VoidPhasingCooldown = 0;
            sync.UpdateAmbientEffects(player, charms, false, false, true);
            NaughtClientSync.SyncLocalBuffMirrors(player, charms, false, true);
        }
        finally
        {
            Main.dedServ = prevDedServ;
            Main.netMode = prevNetMode;
            Main.myPlayer = prevMyPlayer;
        }
    }

    private static void TestInkSplashPassScopeDefaultDispose()
    {
        RainbladeFlowerInkSplash.PassScope scope = default;
        scope.Dispose();
        scope.Dispose();
    }

    private static Player CreateTestPlayer() =>
        new()
        {
            whoAmI = 0,
            active = true,
            position = new Vector2(300f, 200f),
            width = 20,
            height = 42,
            direction = 1,
            gravDir = 1f,
        };

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
