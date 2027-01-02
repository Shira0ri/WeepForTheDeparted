using System;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class B08AbyssReworkTests
{
    private const int SyntheticWitheredRiver = 311;
    private const int SyntheticCrimsonNihility = 312;
    private const int SyntheticShadowCrucible = 313;
    private const int SyntheticMirageFizzle = 314;
    private static readonly int TestNaughtItemType = ItemID.Count + 88;
    private static readonly int TestNonNaughtItemType = ItemID.Count + 89;
    private static readonly int TestNonNaughtProjType = ProjectileID.Count + 89;

    internal static void Run()
    {
        TestProfilesConfigureConvexFiveStepCurve();
        TestComputeAbyssFinalDamageBonusScalingAndClamping();
        TestApplyNaughtHitModifiersUnlockedAndLockedScoping();
        TestApplyNaughtHitModifiersSuppressionAndTrueDamageGuards();
        TestModifyHitWithItemNaughtVsExternal();
        TestModifyHitWithProjKitCoverageVsExternal();
        TestVoidAfflictionExclusionAndWormAnchorDebuffCounting();
        TestRetiredAbyssGripDebuffAndVulnerabilityProviderRemoved();
        TestLocalizationAndLedgerFormatting();
    }

    private static void TestProfilesConfigureConvexFiveStepCurve()
    {
        float[] expected = [0.02f, 0.05f, 0.09f, 0.14f, 0.20f];
        VerifyCurve("Vanilla", WeepBalance.Vanilla.AbyssDamageBonusByDebuffCount, expected);
        VerifyCurve("Calamity", WeepBalance.Calamity.AbyssDamageBonusByDebuffCount, expected);
    }

    private static void VerifyCurve(string label, ImmutableArray<float> actual, float[] expected)
    {
        Check(
            !actual.IsDefault && actual.Length == expected.Length,
            $"{label} AbyssDamageBonusByDebuffCount must have {expected.Length} steps."
        );
        for (int i = 0; i < expected.Length; i++)
        {
            Check(
                MathF.Abs(actual[i] - expected[i]) < 1e-6f,
                $"{label} Abyss curve step {i + 1} expected {expected[i]}, got {actual[i]}."
            );
        }
    }

    private static void TestComputeAbyssFinalDamageBonusScalingAndClamping()
    {
        ImmutableArray<float> curve = WeepBalance.Vanilla.AbyssDamageBonusByDebuffCount;
        Check(
            NaughtCombatMath.ComputeAbyssFinalDamageBonus(-2, curve) == 0f
                && NaughtCombatMath.ComputeAbyssFinalDamageBonus(0, curve) == 0f,
            "0 or negative debuffs must yield 0% Abyss Final DMG bonus."
        );
        Check(
            NaughtCombatMath.ComputeAbyssFinalDamageBonus(3, default) == 0f
                && NaughtCombatMath.ComputeAbyssFinalDamageBonus(3, ImmutableArray<float>.Empty)
                    == 0f,
            "Default or empty curve must yield 0% Abyss Final DMG bonus."
        );

        float[] expectedSteps = [0.02f, 0.05f, 0.09f, 0.14f, 0.20f, 0.20f, 0.20f];
        for (int count = 1; count <= expectedSteps.Length; count++)
        {
            float bonus = NaughtCombatMath.ComputeAbyssFinalDamageBonus(count, curve);
            Check(
                MathF.Abs(bonus - expectedSteps[count - 1]) < 1e-6f,
                $"ComputeAbyssFinalDamageBonus({count}) expected {expectedSteps[count - 1]}, got {bonus}."
            );
        }
    }

    private static void TestApplyNaughtHitModifiersUnlockedAndLockedScoping()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        bool savedDownedBoss2 = NPC.downedBoss2;
        try
        {
            NPC target = CreateThreeDebuffTarget();
            NaughtPlayer modPlayer = CreateNaughtPlayer(out _);

            NPC.downedBoss2 = true;
            float unlockedMult = EvaluateAbyssFinalDamageMultiplier(
                modPlayer,
                target,
                isNaughtHit: true
            );
            Check(
                MathF.Abs(unlockedMult - 1.09f) < 1e-5f,
                $"Expected 1.09x FinalDamage for 3 debuffs on Naught hit, got {unlockedMult}."
            );

            NPC.downedBoss2 = false;
            float lockedMult = EvaluateAbyssFinalDamageMultiplier(
                modPlayer,
                target,
                isNaughtHit: true
            );
            Check(
                MathF.Abs(lockedMult - 1f) < 1e-5f,
                $"Expected 1.00x FinalDamage when A4 is locked, got {lockedMult}."
            );

            NPC.downedBoss2 = true;
            float nonNaughtMult = EvaluateAbyssFinalDamageMultiplier(
                modPlayer,
                target,
                isNaughtHit: false
            );
            Check(
                MathF.Abs(nonNaughtMult - 1f) < 1e-5f,
                $"Expected 1.00x FinalDamage on non-Naught hit, got {nonNaughtMult}."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            NPC.downedBoss2 = savedDownedBoss2;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestApplyNaughtHitModifiersSuppressionAndTrueDamageGuards()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        bool savedDownedBoss2 = NPC.downedBoss2;
        try
        {
            NPC target = CreateThreeDebuffTarget();
            NaughtPlayer modPlayer = CreateNaughtPlayer(out _);
            NPC.downedBoss2 = true;

            modPlayer.SetSuppressNaughtHitModifiersForTests(true);
            try
            {
                float suppressedMult = EvaluateAbyssFinalDamageMultiplier(
                    modPlayer,
                    target,
                    isNaughtHit: true
                );
                Check(
                    MathF.Abs(suppressedMult - 1f) < 1e-5f,
                    $"Expected 1.00x FinalDamage when SuppressNaughtHitModifiers is set, got {suppressedMult}."
                );
            }
            finally
            {
                modPlayer.SetSuppressNaughtHitModifiersForTests(false);
            }

            Check(
                NaughtCombatMath.ShouldSkipNaughtHitModifiers(
                    suppressNaughtHitModifiers: false,
                    isDealingTrueDamage: true,
                    target,
                    DamageClass.Melee
                ),
                "ApplyNaughtHitModifiers must skip hits when TrueDamageHelper.IsDealingTrueDamage is active."
            );
            Check(
                !NaughtCombatMath.ShouldSkipNaughtHitModifiers(
                    suppressNaughtHitModifiers: false,
                    isDealingTrueDamage: false,
                    target,
                    DamageClass.Melee
                ),
                "Normal active Naught melee hits must not be skipped."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            NPC.downedBoss2 = savedDownedBoss2;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestModifyHitWithItemNaughtVsExternal()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        bool savedDownedBoss2 = NPC.downedBoss2;
        int savedNaughtItemType = WeepProjectileKinds.NaughtItemType;
        try
        {
            NPC target = CreateFiveDebuffTarget();
            WeepProjectileKinds.Clear();
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;
            NPC.downedBoss2 = true;
            NaughtPlayer modPlayer = CreateNaughtPlayer(out _);

            var naughtItem = new Item { type = TestNaughtItemType, DamageType = DamageClass.Melee };
            var itemMods = new NPC.HitModifiers();
            modPlayer.ModifyHitNPCWithItem(naughtItem, target, ref itemMods);
            Check(
                MathF.Abs(itemMods.FinalDamage.Multiplicative - 1.20f) < 1e-5f,
                $"Naught item hit with 5 debuffs expected 1.20x FinalDamage, got {itemMods.FinalDamage.Multiplicative}."
            );

            var otherItem = new Item
            {
                type = TestNonNaughtItemType,
                DamageType = DamageClass.Melee,
            };
            var otherItemMods = new NPC.HitModifiers();
            modPlayer.ModifyHitNPCWithItem(otherItem, target, ref otherItemMods);
            Check(
                MathF.Abs(otherItemMods.FinalDamage.Multiplicative - 1f) < 1e-5f,
                $"Non-Naught item hit must not receive A4 bonus, got {otherItemMods.FinalDamage.Multiplicative}."
            );
        }
        finally
        {
            WeepProjectileKinds.Clear();
            WeepProjectileKinds.NaughtItemType = savedNaughtItemType;
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            NPC.downedBoss2 = savedDownedBoss2;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestModifyHitWithProjKitCoverageVsExternal()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        bool savedDownedBoss2 = NPC.downedBoss2;
        int savedNaughtItemType = WeepProjectileKinds.NaughtItemType;
        try
        {
            NPC target = CreateFiveDebuffTarget();
            WeepProjectileKinds.Clear();
            int[] kitProjTypes = RegisterKitProjectiles();
            NPC.downedBoss2 = true;
            NaughtPlayer modPlayer = CreateNaughtPlayer(out _);

            for (int i = 0; i < kitProjTypes.Length; i++)
            {
                var proj = new Projectile
                {
                    type = kitProjTypes[i],
                    DamageType = DamageClass.Melee,
                };
                var projMods = new NPC.HitModifiers();
                modPlayer.ModifyHitNPCWithProj(proj, target, ref projMods);
                Check(
                    MathF.Abs(projMods.FinalDamage.Multiplicative - 1.20f) < 1e-5f,
                    $"Kit projectile type {kitProjTypes[i]} expected 1.20x FinalDamage, got {projMods.FinalDamage.Multiplicative}."
                );
            }

            var externalProj = new Projectile
            {
                type = TestNonNaughtProjType,
                DamageType = DamageClass.Melee,
            };
            var externalProjMods = new NPC.HitModifiers();
            modPlayer.ModifyHitNPCWithProj(externalProj, target, ref externalProjMods);
            Check(
                MathF.Abs(externalProjMods.FinalDamage.Multiplicative - 1f) < 1e-5f,
                $"External projectile must not receive A4 bonus, got {externalProjMods.FinalDamage.Multiplicative}."
            );
        }
        finally
        {
            WeepProjectileKinds.Clear();
            WeepProjectileKinds.NaughtItemType = savedNaughtItemType;
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            NPC.downedBoss2 = savedDownedBoss2;
            RestoreNpcs(savedNpcs);
        }
    }

    private static float EvaluateAbyssFinalDamageMultiplier(
        NaughtPlayer modPlayer,
        NPC target,
        bool isNaughtHit
    )
    {
        var mods = new NPC.HitModifiers();
        modPlayer.ApplyNaughtHitModifiers(
            target,
            ref mods,
            DamageClass.Melee,
            sourceProj: null,
            baseCritChanceForNative: 0,
            isNaughtHit: isNaughtHit
        );
        return mods.FinalDamage.Multiplicative;
    }

    private static NPC CreateThreeDebuffTarget()
    {
        Main.debuff = CreateDebuffTable(
            BuffID.OnFire,
            BuffID.Poisoned,
            BuffID.Frostburn,
            BuffID.Electrified,
            SyntheticMirageFizzle
        );
        WeepVoidAfflictions.Clear();
        NPC target = CreateActiveEnemy(0);
        SetBuffSlot(target, 0, BuffID.OnFire, 300);
        SetBuffSlot(target, 1, BuffID.Poisoned, 300);
        SetBuffSlot(target, 2, BuffID.Frostburn, 300);
        Main.npc[0] = target;
        return target;
    }

    private static NPC CreateFiveDebuffTarget()
    {
        NPC target = CreateThreeDebuffTarget();
        SetBuffSlot(target, 3, BuffID.Electrified, 300);
        SetBuffSlot(target, 4, SyntheticMirageFizzle, 300);
        return target;
    }

    private static int[] RegisterKitProjectiles()
    {
        int basicProjType = ProjectileID.Count + 101;
        int skillProjType = ProjectileID.Count + 102;
        int ultProjType = ProjectileID.Count + 103;
        int thunderProjType = ProjectileID.Count + 104;
        int exProjType = ProjectileID.Count + 105;
        int inscriptionProjType = ProjectileID.Count + 106;

        WeepProjectileKinds.Register(basicProjType, WeepBalance.ProjectileKind.NaughtHeldSwing);
        WeepProjectileKinds.Register(skillProjType, WeepBalance.ProjectileKind.NaughtDash);
        WeepProjectileKinds.Register(
            ultProjType,
            WeepBalance.ProjectileKind.SlashedDreamUltimate
                | WeepBalance.ProjectileKind.TrueUltimateStrike
        );
        WeepProjectileKinds.Register(
            thunderProjType,
            WeepBalance.ProjectileKind.ThunderCoreBolt
                | WeepBalance.ProjectileKind.TrueUltimateStrike
        );
        WeepProjectileKinds.Register(
            exProjType,
            WeepBalance.ProjectileKind.NaughtExWave | WeepBalance.ProjectileKind.TrueUltimateStrike
        );
        WeepProjectileKinds.Register(
            inscriptionProjType,
            WeepBalance.ProjectileKind.BloodLotusShockwave
        );

        return
        [
            basicProjType,
            skillProjType,
            ultProjType,
            thunderProjType,
            exProjType,
            inscriptionProjType,
        ];
    }

    private static void TestVoidAfflictionExclusionAndWormAnchorDebuffCounting()
    {
        bool[] savedDebuff = Main.debuff;
        NPC[] savedNpcs = SnapshotAndClearNpcs();
        bool savedDownedBoss2 = NPC.downedBoss2;
        try
        {
            Main.debuff = CreateDebuffTable(
                SyntheticWitheredRiver,
                SyntheticCrimsonNihility,
                SyntheticShadowCrucible,
                SyntheticMirageFizzle,
                BuffID.Electrified,
                BuffID.OnFire,
                BuffID.Poisoned
            );
            WeepVoidAfflictions.Clear();
            WeepVoidAfflictions.Register(SyntheticWitheredRiver);
            WeepVoidAfflictions.Register(SyntheticCrimsonNihility);
            WeepVoidAfflictions.Register(SyntheticShadowCrucible);

            NPC anchor = CreateActiveEnemy(0);
            NPC segment = CreateActiveEnemy(1);
            segment.realLife = 0;
            Main.npc[0] = anchor;
            Main.npc[1] = segment;

            // Only the 3 B05 Void Afflictions active across anchor + segment => 0% A4 bonus.
            SetBuffSlot(anchor, 0, SyntheticWitheredRiver, 300);
            SetBuffSlot(anchor, 1, SyntheticCrimsonNihility, 300);
            SetBuffSlot(segment, 0, SyntheticShadowCrucible, 300);

            NPC.downedBoss2 = true;
            NaughtPlayer modPlayer = CreateNaughtPlayer(out _);

            var voidOnlyMods = new NPC.HitModifiers();
            modPlayer.ApplyNaughtHitModifiers(
                segment,
                ref voidOnlyMods,
                DamageClass.Melee,
                sourceProj: null,
                baseCritChanceForNative: 0,
                isNaughtHit: true
            );
            Check(
                MathF.Abs(voidOnlyMods.FinalDamage.Multiplicative - 1f) < 1e-5f,
                $"Enemy with only B05 Void Afflictions must receive 1.00x FinalDamage, got {voidOnlyMods.FinalDamage.Multiplicative}."
            );

            // Add Mirage Fizzle + Electrified on anchor, OnFire + duplicate Electrified on segment => 3 distinct non-Void debuffs (+9%).
            SetBuffSlot(anchor, 2, SyntheticMirageFizzle, 300);
            SetBuffSlot(anchor, 3, BuffID.Electrified, 300);
            SetBuffSlot(segment, 1, BuffID.OnFire, 300);
            SetBuffSlot(segment, 2, BuffID.Electrified, 300);

            var segmentHitMods = new NPC.HitModifiers();
            modPlayer.ApplyNaughtHitModifiers(
                segment,
                ref segmentHitMods,
                DamageClass.Melee,
                sourceProj: null,
                baseCritChanceForNative: 0,
                isNaughtHit: true
            );
            Check(
                MathF.Abs(segmentHitMods.FinalDamage.Multiplicative - 1.09f) < 1e-5f,
                $"Worm segment hit with 3 distinct non-Void debuffs across anchor+segment expected 1.09x, got {segmentHitMods.FinalDamage.Multiplicative}."
            );
        }
        finally
        {
            WeepVoidAfflictions.Clear();
            CrimsonKnotTargeting.ResetScratch();
            Main.debuff = savedDebuff;
            NPC.downedBoss2 = savedDownedBoss2;
            RestoreNpcs(savedNpcs);
        }
    }

    private static void TestRetiredAbyssGripDebuffAndVulnerabilityProviderRemoved()
    {
        Assembly modAsm = typeof(NaughtPlayer).Assembly;
        Check(
            modAsm.GetType("WeepForTheDeparted.Content.Buffs.AbyssGripDebuff") is null,
            "AbyssGripDebuff type must be completely deleted."
        );
        Check(
            typeof(CrimsonKnotGlobalNpc).GetMethod(
                "GetAbyssGripVulnerability",
                BindingFlags.Public | BindingFlags.Static
            )
                is null,
            "CrimsonKnotGlobalNpc.GetAbyssGripVulnerability must be removed."
        );
        Check(
            typeof(CrimsonKnotSystem).GetMethod(
                nameof(ModSystem.PostSetupContent),
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
            )
                is null,
            "CrimsonKnotSystem must no longer override PostSetupContent to register a Vulnerability provider."
        );

        var system = new CrimsonKnotSystem();
        system.PostSetupContent();
        NPC target = CreateActiveEnemy(0);
        float totalVuln = ChrysosCombatModifiers.GetTotalVulnerability(target);
        Check(
            totalVuln == 0f,
            $"WeepForTheDeparted must register zero Vulnerability providers (got {totalVuln})."
        );
    }

    private static void TestLocalizationAndLedgerFormatting()
    {
        string hjsonPath = Path.Combine(
            AppContext.BaseDirectory,
            "Localization",
            "en-US_Mods.WeepForTheDeparted.hjson"
        );
        Check(File.Exists(hjsonPath), $"Missing localization file at {hjsonPath}");
        string raw = File.ReadAllText(hjsonPath);
        Check(
            !raw.Contains('\r', StringComparison.Ordinal),
            "HJSON must use LF-only line endings."
        );
        Check(
            !raw.Contains("AbyssGripDebuff:", StringComparison.Ordinal),
            "Buffs.AbyssGripDebuff localization entry must be removed."
        );

        int enemyStatusIdx = raw.IndexOf("EnemyStatus:", StringComparison.Ordinal);
        Check(enemyStatusIdx >= 0, "Missing EnemyStatus localization block.");
        string enemyStatusSlice = raw.Substring(enemyStatusIdx);
        Check(
            !enemyStatusSlice.Contains("AbyssGrip:", StringComparison.Ordinal),
            "UI.EnemyStatus.AbyssGrip localization entry must be removed."
        );
        Check(
            raw.Contains(
                "Naught deals [c/F5D078:+{0}%] / [c/F5D078:+{1}%] / [c/F5D078:+{2}%] / [c/F5D078:+{3}%] / [c/F5D078:+{4}%] increased Final DMG against enemy targets afflicted with [c/F5D078:1] / [c/F5D078:2] / [c/F5D078:3] / [c/F5D078:4] / [c/F5D078:5+] distinct debuffs.",
                StringComparison.Ordinal
            ),
            "NihilityLedger.Traces.AbyssGrip.Description must match the locked B08 5-step convex wording."
        );
    }

    private static NaughtPlayer CreateNaughtPlayer(out Player player)
    {
        player = new Player { active = true, whoAmI = 0 };
        return (NaughtPlayer)new NaughtPlayer().NewInstance(player);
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
