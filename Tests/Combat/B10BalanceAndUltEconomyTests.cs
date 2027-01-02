using System;
using System.IO;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Tests;

internal static class B10BalanceAndUltEconomyTests
{
    internal static void Run()
    {
        TestSignatureLightConeTuning();
        TestMinorTraceCompression();
        TestSlashedDreamEconomyAndModifierCompression();
        TestBaseDamageTablesMonotonicAndUltRatioPreserved();
        TestExFollowUpDoesNotResetOnUltimate();
        TestExFollowUpSplitDoesNotGrantSlashedDream();
        TestLocalizationExCopyMatchesNoDreamAndNoUltReset();
    }

    private static void TestSignatureLightConeTuning()
    {
        CheckClose(WeepLightConeTuning.PassiveMeleeDamageBonus[0], 0.06f, "LC Pre-HM DMG");
        CheckClose(WeepLightConeTuning.PassiveMeleeDamageBonus[1], 0.10f, "LC HM DMG");
        CheckClose(WeepLightConeTuning.PassiveMeleeDamageBonus[2], 0.14f, "LC Post-ML DMG");

        CheckClose(WeepLightConeTuning.PassiveCritChanceBonus[0], 2f, "LC Pre-HM CRIT");
        CheckClose(WeepLightConeTuning.PassiveCritChanceBonus[1], 3f, "LC HM CRIT");
        CheckClose(WeepLightConeTuning.PassiveCritChanceBonus[2], 4f, "LC Post-ML CRIT");

        CheckClose(WeepLightConeTuning.MaxFizzleFinalDamageBonus[0], 0.08f, "LC Pre-HM Fizzle");
        CheckClose(WeepLightConeTuning.MaxFizzleFinalDamageBonus[1], 0.09f, "LC HM Fizzle");
        CheckClose(WeepLightConeTuning.MaxFizzleFinalDamageBonus[2], 0.10f, "LC Post-ML Fizzle");

        CheckEqual(WeepLightConeTuning.FizzleDebuffCap, 4, "FizzleDebuffCap");
        CheckEqual(WeepLightConeTuning.FizzleDurationTicks, 9 * 60, "FizzleDurationTicks");
    }

    private static void TestMinorTraceCompression()
    {
        NihilityProgression.MinorTraceTotals full = NihilityProgression.GetMinorTraceTotalsForStage(
            ChrysosVanillaStage.PostMoonLord
        );
        CheckClose(full.DamageBonus, 0.15f, "Minor Traces total DMG (+15%)");
        CheckClose(full.CritDamageBonus, 0.12f, "Minor Traces total CRIT DMG (+12%)");
        CheckClose(full.DefPenBonus, 0.06f, "Minor Traces total DEF Pen (+6%)");
    }

    private static void TestSlashedDreamEconomyAndModifierCompression()
    {
        foreach (NaughtBalanceProfile p in new[] { WeepBalance.Vanilla, WeepBalance.Calamity })
        {
            Check(p.E2PassiveDreamIntervalTicks == 2160, "E2 interval must be 2160 ticks (36s).");
            Check(p.SelfDebuffGlobalCooldownTicks == 480, "Self debuff global CD must be 480t.");
            Check(p.SelfDebuffCooldownTicks == 2700, "Self debuff per-type CD must be 2700t.");
            Check(
                p.AlliedDebuffGlobalCooldownTicks == 600,
                "Allied debuff global CD must be 600t."
            );
            Check(p.AlliedDebuffCooldownTicks == 3600, "Allied debuff per-type CD must be 3600t.");
            Check(p.ExFollowUpCooldownTicks == 1800, "EX follow-up CD must be 1800t (30s).");
            Check(p.EmancipatorMaxDreamRefund == 1, "Emancipator max refund must be 1.");
            Check(p.RedOniOpenerDream == 5 && p.RedOniOpenerKnots == 5, "A2 opener must stay 5/5.");

            CheckClose(p.E1CritBonus, 3f, "E1CritBonus");
            CheckClose(p.StillWaterCritChance, 3f, "StillWaterCritChance");
            CheckClose(p.StillWaterCritDamage, 0.04f, "StillWaterCritDamage");
            CheckClose(p.EmancipatorCritBonus, 3f, "EmancipatorCritBonus");
            CheckClose(p.KarmaSeverUltDefPen, 0.15f, "KarmaSeverUltDefPen");
            CheckClose(p.KarmaSeverResurgeBonusMult, 1.12f, "KarmaSeverResurgeBonusMult");
            CheckClose(p.KarmaSeverVanillaBossMult, 1.05f, "KarmaSeverVanillaBossMult");
            CheckClose(p.WitheredRiverVanillaDamageMult, 1.04f, "WitheredRiverVanillaDamageMult");
            CheckClose(p.ThunderCorePulseMult, 0.30f, "ThunderCorePulseMult");
            CheckClose(p.ThunderCoreStackDamageBonus, 0.15f, "ThunderCoreStackDamageBonus");
            CheckClose(p.ThunderCoreNonPrimaryRatio, 0.50f, "ThunderCoreNonPrimaryRatio");
            CheckClose(p.ThunderCoreWormBonusPoolRatio, 0.60f, "ThunderCoreWormBonusPoolRatio");
            CheckClose(p.DomainDefenseShredFraction, 0.45f, "DomainDefenseShredFraction");
            CheckClose(p.DomainDrShredFraction, 0.10f, "DomainDrShredFraction");
            CheckClose(p.E4DomainDefenseShredFraction, 0.75f, "E4DomainDefenseShredFraction");
            CheckClose(p.E4DomainDrShredFraction, 0.15f, "E4DomainDrShredFraction");
            CheckClose(p.WitheredRiverDrPeel, 0.10f, "WitheredRiverDrPeel");
            CheckClose(p.KarmaSeverBossDrPeel, 0.10f, "KarmaSeverBossDrPeel");
        }

        CheckClose(WeepBalance.E4UltimateDamageMult, 1.10f, "E4UltimateDamageMult");
        CheckClose(WeepBalance.SureHitRailDefPen, 0.30f, "SureHitRailDefPen");
        CheckClose(WeepBalance.SureHitDoubleHitMult, 0.35f, "SureHitDoubleHitMult");
        CheckClose(WeepBalance.SureHitRailKnotBonusPerStack, 0.05f, "SureHitRailKnotBonusPerStack");
    }

    private static void TestBaseDamageTablesMonotonicAndUltRatioPreserved()
    {
        CheckMonotonic(WeepBalance.VanillaBaseDamageTable, "VanillaBaseDamageTable");
        CheckMonotonic(WeepBalance.CalamityBaseDamageTable, "CalamityBaseDamageTable");
        Check(
            WeepBalance.Vanilla.BaseSwordDamage == WeepBalance.VanillaBaseDamageTable[0],
            "Vanilla BaseSwordDamage must match VanillaBaseDamageTable[0]."
        );
        Check(
            WeepBalance.Calamity.BaseSwordDamage == WeepBalance.CalamityBaseDamageTable[0],
            "Calamity BaseSwordDamage must match CalamityBaseDamageTable[0]."
        );

        NaughtBalanceProfile p = WeepBalance.Vanilla;
        float baseRainblades = 3f * (p.RainbladeBaseMult + 3f * p.RainbladeKnotMult);
        float baseShare = baseRainblades / (baseRainblades + p.ResurgeBaseMult);
        Check(
            baseShare is >= 0.60f and <= 0.68f,
            $"Base Ult Rainblade share must stay near ~64%, got {baseShare:P1}."
        );

        float e3e5Rainblades = 3f * (p.E3RainbladeBaseMult + 3f * p.E3RainbladeKnotMult);
        float e3e5Share = e3e5Rainblades / (e3e5Rainblades + p.E5ResurgeBaseMult);
        Check(
            e3e5Share is >= 0.60f and <= 0.68f,
            $"E3/E5 Ult Rainblade share must stay near ~64%, got {e3e5Share:P1}."
        );
    }

    private static void TestExFollowUpDoesNotResetOnUltimate()
    {
        int savedMode = Main.netMode;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            var player = new Player { whoAmI = 0, active = true };
            Main.player[0] = player;

            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            naught.ExFollowUpCooldown = 900;

            var proj = new Projectile { active = true, owner = 0 };
            naught.ConfigureSpawnedUltimate(proj, isPartial: false);

            Check(
                naught.ExFollowUpCooldown == 900,
                $"Ultimate cast must NOT reset ExFollowUpCooldown; got {naught.ExFollowUpCooldown}."
            );
        }
        finally
        {
            Main.player[0] = savedPlayer;
            Main.netMode = savedMode;
        }
    }

    private static void TestExFollowUpSplitDoesNotGrantSlashedDream()
    {
        // Static guard: NaughtExWave source must never call AddSlashedDream.
        string sourcePath = Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "Content",
            "Projectiles",
            "Combo",
            "NaughtExWave.cs"
        );
        if (File.Exists(sourcePath))
        {
            string source = File.ReadAllText(sourcePath);
            Check(
                !source.Contains("AddSlashedDream", StringComparison.Ordinal),
                "NaughtExWave.cs must not grant Slashed Dream after B10."
            );
        }
    }

    private static void TestLocalizationExCopyMatchesNoDreamAndNoUltReset()
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            "Localization",
            "en-US_Mods.WeepForTheDeparted.hjson"
        );
        Check(File.Exists(path), "Localization file must exist in test output.");
        string raw = File.ReadAllText(path);
        Check(
            !raw.Contains('\r', StringComparison.Ordinal),
            "Localization .hjson must use LF-only line endings."
        );

        int exIdx = raw.IndexOf("Title: Horizon's Severance", StringComparison.Ordinal);
        Check(exIdx >= 0, "EX Eidolon block must exist in localization.");
        int endIdx = raw.IndexOf('}', exIdx);
        string exBlock = raw[exIdx..endIdx];
        Check(
            !exBlock.Contains("Slashed Dream", StringComparison.Ordinal),
            "EX description must not claim a Slashed Dream grant."
        );
        Check(
            !exBlock.Contains("resetting on", StringComparison.OrdinalIgnoreCase),
            "EX description must not claim an Ultimate cooldown reset."
        );
    }

    private static void CheckEqual(int actual, int expected, string label) =>
        Check(actual == expected, $"{label}: expected {expected}, got {actual}.");

    private static void CheckMonotonic(int[] table, string name)
    {
        Check(table.Length > 0, $"{name} must not be empty.");
        for (int i = 1; i < table.Length; i++)
        {
            Check(
                table[i] >= table[i - 1],
                $"{name} must be non-decreasing at index {i} ({table[i]} < {table[i - 1]})."
            );
        }
    }

    private static void CheckClose(float actual, float expected, string label) =>
        Check(
            MathF.Abs(actual - expected) < 0.0001f,
            $"{label}: expected {expected}, got {actual}."
        );

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
