using System;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Tests;

internal static class B05VoidAfflictionsAndWitheredRiverTests
{
    private const int SyntheticWitheredRiver = 301;
    private const int SyntheticCrimsonNihility = 302;
    private const int SyntheticShadowCrucible = 303;
    private const int SyntheticAbyssGrip = 304;
    private const int SyntheticMirageFizzle = 305;

    internal static void Run()
    {
        TestVoidAfflictionsRegistryAndClear();
        TestDebuffRewardExcludesVoidAfflictions();
        TestCountUniqueDebuffsExcludesVoidAfflictions();
        TestMarionettePropagationRejectsVoidAfflictions();
        TestWitheredRiverBossExtensionIncludesVoidAfflictions();
        TestNaughtProjectileAndItemOwnershipChecks();
        TestWitheredRiverPresenceAndIncomingHitIsolation();
        TestWitheredRiverDrBypassNaughtOnly();
        TestWitheredRiverKarmaSeverPriorPeelStacking();
    }

    private static void RegisterSyntheticVoidAfflictions()
    {
        WeepVoidAfflictions.Clear();
        WeepVoidAfflictions.Register(SyntheticWitheredRiver);
        WeepVoidAfflictions.Register(SyntheticCrimsonNihility);
        WeepVoidAfflictions.Register(SyntheticShadowCrucible);
        WeepVoidAfflictions.Register(SyntheticAbyssGrip);
    }

    private static void TestVoidAfflictionsRegistryAndClear()
    {
        try
        {
            RegisterSyntheticVoidAfflictions();

            Check(
                WeepVoidAfflictions.IsVoidAffliction(SyntheticWitheredRiver)
                    && WeepVoidAfflictions.IsVoidAffliction(SyntheticCrimsonNihility)
                    && WeepVoidAfflictions.IsVoidAffliction(SyntheticShadowCrucible)
                    && WeepVoidAfflictions.IsVoidAffliction(SyntheticAbyssGrip),
                "All 4 registered Void Afflictions must return true."
            );
            Check(
                !WeepVoidAfflictions.IsVoidAffliction(SyntheticMirageFizzle)
                    && !WeepVoidAfflictions.IsVoidAffliction(BuffID.Electrified)
                    && !WeepVoidAfflictions.IsVoidAffliction(BuffID.OnFire)
                    && !WeepVoidAfflictions.IsVoidAffliction(0)
                    && !WeepVoidAfflictions.IsVoidAffliction(-1),
                "Mirage Fizzle, Electrified, vanilla debuffs, and non-positive IDs must not be Void Afflictions."
            );

            WeepVoidAfflictions.Clear();
            Check(
                !WeepVoidAfflictions.IsVoidAffliction(SyntheticWitheredRiver)
                    && !WeepVoidAfflictions.IsVoidAffliction(SyntheticCrimsonNihility)
                    && !WeepVoidAfflictions.IsVoidAffliction(SyntheticShadowCrucible)
                    && !WeepVoidAfflictions.IsVoidAffliction(SyntheticAbyssGrip),
                "WeepVoidAfflictions.Clear must remove all registered buff types."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
        }
    }

    private static void TestDebuffRewardExcludesVoidAfflictions()
    {
        bool[] savedDebuff = Main.debuff;
        Player savedPlayer = Main.player[0];
        NPC savedNpc = Main.npc[0];
        try
        {
            Main.debuff = CreateDebuffTable(
                SyntheticWitheredRiver,
                SyntheticCrimsonNihility,
                SyntheticShadowCrucible,
                SyntheticAbyssGrip,
                SyntheticMirageFizzle,
                BuffID.Electrified,
                BuffID.OnFire
            );
            RegisterSyntheticVoidAfflictions();

            var player = new Player { active = true, whoAmI = 0 };
            Main.player[0] = player;
            var npc = CreateActiveEnemy(0);
            Main.npc[0] = npc;

            int[] voidIds =
            [
                SyntheticWitheredRiver,
                SyntheticCrimsonNihility,
                SyntheticShadowCrucible,
                SyntheticAbyssGrip,
            ];
            for (int i = 0; i < voidIds.Length; i++)
            {
                Check(
                    !CrimsonKnotDebuffCoordinator.CanProcessDebuffReward(
                        player,
                        npc,
                        voidIds[i],
                        before: 0,
                        after: 180,
                        isClient: false
                    ),
                    $"CanProcessDebuffReward must reject Void Affliction {voidIds[i]}."
                );
            }

            int[] normalIds = [SyntheticMirageFizzle, BuffID.Electrified, BuffID.OnFire];
            for (int i = 0; i < normalIds.Length; i++)
            {
                Check(
                    CrimsonKnotDebuffCoordinator.CanProcessDebuffReward(
                        player,
                        npc,
                        normalIds[i],
                        before: 0,
                        after: 180,
                        isClient: false
                    ),
                    $"CanProcessDebuffReward must accept normal debuff {normalIds[i]}."
                );
            }
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            Main.debuff = savedDebuff;
            Main.player[0] = savedPlayer;
            Main.npc[0] = savedNpc;
        }
    }

    private static void TestCountUniqueDebuffsExcludesVoidAfflictions()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            Main.debuff = CreateDebuffTable(
                SyntheticWitheredRiver,
                SyntheticCrimsonNihility,
                SyntheticShadowCrucible,
                SyntheticAbyssGrip,
                SyntheticMirageFizzle,
                BuffID.Electrified,
                BuffID.OnFire
            );
            RegisterSyntheticVoidAfflictions();

            NPC anchor = CreateActiveEnemy(0);
            NPC segment = CreateActiveEnemy(1);
            segment.realLife = 0;
            Main.npc[0] = anchor;
            Main.npc[1] = segment;

            SetBuffSlot(anchor, 0, SyntheticWitheredRiver, 180);
            SetBuffSlot(anchor, 1, SyntheticCrimsonNihility, 180);
            SetBuffSlot(anchor, 2, SyntheticShadowCrucible, 180);
            SetBuffSlot(segment, 0, SyntheticAbyssGrip, 180);

            Check(
                CrimsonKnotTargeting.CountUniqueDebuffs(anchor) == 0,
                "An enemy afflicted only with Void Afflictions must report 0 unique debuffs."
            );

            SetBuffSlot(anchor, 3, SyntheticMirageFizzle, 180);
            SetBuffSlot(anchor, 4, BuffID.Electrified, 180);
            SetBuffSlot(segment, 1, BuffID.OnFire, 180);

            Check(
                CrimsonKnotTargeting.CountUniqueDebuffs(anchor) == 3,
                $"Expected 3 non-Void debuffs across anchor+segment, got {CrimsonKnotTargeting.CountUniqueDebuffs(anchor)}."
            );
            Check(
                CrimsonKnotTargeting.CountUniqueDebuffs(anchor, excludeBuffType: BuffID.OnFire)
                    == 2,
                "CountUniqueDebuffs must still honor excludeBuffType alongside Void Affliction exclusion."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestMarionettePropagationRejectsVoidAfflictions()
    {
        try
        {
            RegisterSyntheticVoidAfflictions();

            int[] voidIds =
            [
                SyntheticWitheredRiver,
                SyntheticCrimsonNihility,
                SyntheticShadowCrucible,
                SyntheticAbyssGrip,
            ];
            for (int i = 0; i < voidIds.Length; i++)
            {
                Check(
                    !CrimsonKnotSystem.ShouldPropagateDebuff(
                        voidIds[i],
                        duration: 180,
                        isDebuff: true,
                        isInternal: false,
                        alreadyShared: false
                    ),
                    $"Marionette ShouldPropagateDebuff must reject Void Affliction {voidIds[i]}."
                );
            }

            Check(
                CrimsonKnotSystem.ShouldPropagateDebuff(
                    SyntheticMirageFizzle,
                    duration: 180,
                    isDebuff: true,
                    isInternal: false,
                    alreadyShared: false
                )
                    && CrimsonKnotSystem.ShouldPropagateDebuff(
                        BuffID.Electrified,
                        duration: 180,
                        isDebuff: true,
                        isInternal: false,
                        alreadyShared: false
                    )
                    && CrimsonKnotSystem.ShouldPropagateDebuff(
                        BuffID.OnFire,
                        duration: 180,
                        isDebuff: true,
                        isInternal: false,
                        alreadyShared: false
                    ),
                "Marionette ShouldPropagateDebuff must allow Mirage Fizzle, Electrified, and vanilla debuffs."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
        }
    }

    private static void TestWitheredRiverBossExtensionIncludesVoidAfflictions()
    {
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        int savedNetMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            RegisterSyntheticVoidAfflictions();

            NPC boss = CreateActiveEnemy(0);
            boss.boss = true;
            SetBuffSlot(boss, 0, SyntheticCrimsonNihility, 180);
            Main.npc[0] = boss;

            int expectedExtended = (int)
                Math.Round(180d * WeepBalance.Active.WitheredRiverBossDurationMult);
            int extended = NaughtDebuffApplier.ExtendInitialBossDebuff(
                boss,
                SyntheticCrimsonNihility,
                before: 0,
                after: 180,
                elapsed: 0,
                hasWitheredRiver: true
            );
            Check(
                extended == expectedExtended && boss.buffTime[0] == expectedExtended,
                $"Withered River must still extend initial boss duration of Void Afflictions: expected {expectedExtended}, got extended={extended}, buffTime={boss.buffTime[0]}."
            );

            // Buff-immune boss fallback timer in NaughtDebuffApplier must also still get the boss multiplier.
            var player = new Player { active = true, whoAmI = 0 };
            int fallbackTimer = 0;
            bool notifiedFallback = false;
            var hooks = new NaughtDebuffApplier.DebuffHooks(
                Apply: static (_, _, _, _) => 0,
                ReadRemaining: static (_, _) => 0,
                NotifyEffectiveApplication: (_, _, _, _, _) => notifiedFallback = true
            );
            bool applied = NaughtDebuffApplier.TryApplyWitheredRiver(
                player,
                boss,
                boss,
                ref fallbackTimer,
                baseDuration: 360,
                in hooks,
                out bool isFirstApply
            );
            int expectedFallback = (int)
                MathF.Round(360 * WeepBalance.Active.WitheredRiverBossDurationMult);
            Check(
                applied && isFirstApply && notifiedFallback && fallbackTimer == expectedFallback,
                $"Withered River fallback timer on buff-immune boss must still extend: expected {expectedFallback}, got {fallbackTimer}."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            Main.netMode = savedNetMode;
            Main.dedServ = savedDedServ;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestNaughtProjectileAndItemOwnershipChecks()
    {
        try
        {
            WeepProjectileKinds.Clear();
            WeepProjectileKinds.NaughtItemType = 5001;
            Check(
                WeepProjectileKinds.IsNaughtItemType(5001)
                    && !WeepProjectileKinds.IsNaughtItemType(5002),
                "WeepProjectileKinds.IsNaughtItemType must match only Naught's item type."
            );

            WeepProjectile[] combatProjectiles =
            [
                new SlashedDreamUltimate(),
                new ThunderCoreBolt(),
                new BloodBlossomNeedle(),
                new VoidFissure(),
                new NaughtExWave(),
                new NaughtClone(),
                new NaughtDash(),
                new BloodLotusShockwave(),
                new MirageWeftThread(),
                new NaughtHeldSwing(),
                new NaughtSlashVisual(),
                new NaughtCycleSlash(),
                new OctoboltCrossRift(),
            ];
            for (int i = 0; i < combatProjectiles.Length; i++)
            {
                int fakeType = 6000 + i;
                WeepProjectileKinds.Register(fakeType, combatProjectiles[i].ProjectileKind);
                Check(
                    WeepProjectileKinds.IsNaughtProjectileType(fakeType),
                    $"Registered combat projectile {combatProjectiles[i].GetType().Name} must pass IsNaughtProjectileType."
                );

                var proj = new Projectile();
                var instance = (WeepProjectile)combatProjectiles[i].NewInstance(proj);
                instance.SetDefaults();
                Check(
                    WeepCompatibility.IsNaughtDamageClass(proj.DamageType),
                    $"Combat projectile {combatProjectiles[i].GetType().Name} must use a Naught DamageClass so ModifyHitNPCWithProj applies Withered River DR bypass."
                );
            }

            WeepProjectileKinds.Register(6900, new NaughtDashTrail().ProjectileKind);
            Check(
                !WeepProjectileKinds.IsNaughtProjectileType(6900)
                    && !WeepProjectileKinds.IsNaughtProjectileType(9999)
                    && !WeepProjectileKinds.IsNaughtProjectileType(0),
                "Non-combat trails and external projectiles must fail IsNaughtProjectileType."
            );
        }
        finally
        {
            WeepProjectileKinds.Clear();
        }
    }

    private static void TestWitheredRiverPresenceAndIncomingHitIsolation()
    {
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            NPC bossAnchor = CreateActiveEnemy(0);
            bossAnchor.boss = true;
            NPC bossSegment = CreateActiveEnemy(1);
            bossSegment.realLife = 0;
            Main.npc[0] = bossAnchor;
            Main.npc[1] = bossSegment;

            Check(
                !CrimsonKnotDebuffCoordinator.HasWitheredRiverDebuff(
                    bossSegment,
                    SyntheticWitheredRiver,
                    static _ => false
                ),
                "HasWitheredRiverDebuff must be false when neither buff nor fallback timer is active."
            );
            Check(
                CrimsonKnotDebuffCoordinator.HasWitheredRiverDebuff(
                    bossSegment,
                    SyntheticWitheredRiver,
                    n => n.whoAmI == bossAnchor.whoAmI
                ),
                "HasWitheredRiverDebuff must honor WitheredRiverFallbackTimer on the anchor."
            );
            SetBuffSlot(bossAnchor, 0, SyntheticWitheredRiver, 180);
            Check(
                CrimsonKnotDebuffCoordinator.HasWitheredRiverDebuff(
                    bossSegment,
                    SyntheticWitheredRiver,
                    static _ => false
                ),
                "HasWitheredRiverDebuff must detect native WitheredRiverDebuff on the anchor."
            );

            NPC nonBossAfflicted = CreateActiveEnemy(2);
            SetBuffSlot(nonBossAfflicted, 0, SyntheticWitheredRiver, 180);
            Main.npc[2] = nonBossAfflicted;
            var incomingMods = new NPC.HitModifiers();
            var globalNpc = new CrimsonKnotGlobalNpc();
            globalNpc.ModifyIncomingHit(nonBossAfflicted, ref incomingMods);
            Check(
                MathF.Abs(incomingMods.ScalingArmorPenetration.Value) < 1e-5f
                    && MathF.Abs(incomingMods.FinalDamage.Multiplicative - 1f) < 1e-5f,
                "CrimsonKnotGlobalNpc.ModifyIncomingHit must not apply Withered River DR bypass to arbitrary hits."
            );

            object callResult = new WeepForTheDepartedMod().Call("GetIncomingPeelV2", bossAnchor);
            Check(
                callResult is float peelCall && peelCall == 0f,
                $"GetIncomingPeelV2 must return 0f, got {callResult}."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestWitheredRiverDrBypassNaughtOnly()
    {
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            NPC bossAnchor = CreateActiveEnemy(0);
            bossAnchor.boss = true;
            Main.npc[0] = bossAnchor;

            var player = new Player { active = true, whoAmI = 0 };
            NaughtBalanceProfile profile = WeepBalance.Active;

            var nonNaughtMods = new NPC.HitModifiers();
            float nonNaughtPeel = NaughtCombatMath.ApplyWitheredRiverDrBypass(
                player,
                bossAnchor,
                ref nonNaughtMods,
                profile,
                isNaughtHit: false,
                hasWitheredRiver: true
            );
            Check(
                MathF.Abs(nonNaughtPeel) < 1e-5f
                    && MathF.Abs(nonNaughtMods.ScalingArmorPenetration.Value) < 1e-5f
                    && MathF.Abs(nonNaughtMods.FinalDamage.Multiplicative - 1f) < 1e-5f,
                "Non-Naught hits must receive zero Withered River DR bypass."
            );

            var naughtOnlyMods = new NPC.HitModifiers();
            float appliedWitheredPeel = NaughtCombatMath.ApplyWitheredRiverDrBypass(
                player,
                bossAnchor,
                ref naughtOnlyMods,
                profile,
                isNaughtHit: true,
                hasWitheredRiver: true
            );
            Check(
                MathF.Abs(appliedWitheredPeel - profile.WitheredRiverDrPeel) < 1e-5f
                    && MathF.Abs(
                        naughtOnlyMods.ScalingArmorPenetration.Value - profile.WitheredRiverDrPeel
                    ) < 1e-5f,
                $"Naught hits must receive Withered River DR bypass ({profile.WitheredRiverDrPeel}), got {naughtOnlyMods.ScalingArmorPenetration.Value}."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestWitheredRiverKarmaSeverPriorPeelStacking()
    {
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        try
        {
            NPC bossAnchor = CreateActiveEnemy(0);
            bossAnchor.boss = true;
            Main.npc[0] = bossAnchor;

            var player = new Player { active = true, whoAmI = 0 };
            NaughtBalanceProfile profile = WeepBalance.Active;

            var stackedMods = new NPC.HitModifiers();
            var stackedRequest = new NaughtCombatMath.DrBypassRequest(
                profile,
                IsNaughtHit: true,
                HasWitheredRiver: true,
                HasKarmaSever: true,
                IsTrueUlt: false,
                IsBossTarget: true,
                KarmaEffectiveness: 1f,
                ExternalPeel: 0f
            );
            NaughtCombatMath.ApplyDrBypassModifiers(
                player,
                bossAnchor,
                ref stackedMods,
                in stackedRequest
            );
            float expectedStackedCap = MathF.Min(
                ChrysosLibTuning.MaxDamageBypassFraction,
                profile.WitheredRiverDrPeel + profile.KarmaSeverBossDrPeel
            );
            Check(
                MathF.Abs(stackedMods.ScalingArmorPenetration.Value - expectedStackedCap) < 1e-5f,
                $"Withered River + Karma Sever must cap cleanly at {expectedStackedCap} with zero double-counting, got {stackedMods.ScalingArmorPenetration.Value}."
            );

            const float externalPeel = 0.05f;
            var externalStackedMods = new NPC.HitModifiers();
            var externalRequest = stackedRequest with { ExternalPeel = externalPeel };
            NaughtCombatMath.ApplyDrBypassModifiers(
                player,
                bossAnchor,
                ref externalStackedMods,
                in externalRequest
            );
            float expectedExternalDelta =
                MathF.Min(
                    ChrysosLibTuning.MaxDamageBypassFraction,
                    externalPeel + profile.WitheredRiverDrPeel + profile.KarmaSeverBossDrPeel
                ) - externalPeel;
            Check(
                MathF.Abs(externalStackedMods.ScalingArmorPenetration.Value - expectedExternalDelta)
                    < 1e-5f,
                $"Withered River + Karma Sever with external prior peel must add {expectedExternalDelta}, got {externalStackedMods.ScalingArmorPenetration.Value}."
            );
        }
        finally
        {
            RestoreNpcs(savedNpcs);
        }
    }

    private static bool[] CreateDebuffTable(params int[] debuffIds)
    {
        int maxId = 400;
        for (int i = 0; i < debuffIds.Length; i++)
            maxId = Math.Max(maxId, debuffIds[i] + 1);
        var table = new bool[maxId];
        for (int i = 0; i < debuffIds.Length; i++)
            table[debuffIds[i]] = true;
        return table;
    }

    private static NPC CreateActiveEnemy(int whoAmI) =>
        new()
        {
            whoAmI = whoAmI,
            active = true,
            life = 1000,
            lifeMax = 1000,
            type = NPCID.Zombie,
            friendly = false,
            townNPC = false,
            immortal = false,
            dontTakeDamage = false,
        };

    private static void SetBuffSlot(NPC npc, int slot, int buffType, int buffTime)
    {
        npc.buffType[slot] = buffType;
        npc.buffTime[slot] = buffTime;
    }

    private static NPC[] SnapshotAndClearNpcs()
    {
        var saved = new NPC[Main.maxNPCs];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            saved[i] = Main.npc[i];
            Main.npc[i] = new NPC { whoAmI = i };
        }
        return saved;
    }

    private static void RestoreNpcs(NPC[] saved)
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
