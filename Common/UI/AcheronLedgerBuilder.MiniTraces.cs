using System;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria.Localization;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static ChrysosLedgerMiniTrace[] BuildMiniStatTraces() =>
        [
            BuildMiniTrace(
                "MiniDmg_Skeletron",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostSkeletron,
                "Skeletron"
            ),
            BuildMiniTrace(
                "MiniDmg_WoF",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostWallOfFlesh,
                "Wall of Flesh"
            ),
            BuildMiniTrace(
                "MiniDmg_AllMechs",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostAllMechs,
                "All 3 Mechanical Bosses"
            ),
            BuildMiniTrace(
                "MiniDmg_Plantera",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostPlantera,
                "Plantera"
            ),
            BuildMiniTrace(
                "MiniDmg_Cultist",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostCultist,
                "Lunatic Cultist"
            ),
            BuildMiniTrace(
                "MiniCrit_EoC",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostEoC,
                "Eye of Cthulhu"
            ),
            BuildMiniTrace(
                "MiniCrit_WoF",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostWallOfFlesh,
                "Wall of Flesh"
            ),
            BuildMiniTrace(
                "MiniCrit_Mech2",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostMech2,
                "2nd Mechanical Boss"
            ),
            BuildMiniTrace(
                "MiniCrit_Golem",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostGolem,
                "Golem"
            ),
            BuildMiniTrace(
                "MiniCrit_MoonLord",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostMoonLord,
                "Moon Lord"
            ),
        ];

    private static ChrysosLedgerMiniTrace BuildMiniTrace(
        string id,
        ChrysosLedgerMiniStatKind kind,
        ChrysosVanillaStage reqStage,
        string bossName
    )
    {
        bool isCrit = kind == ChrysosLedgerMiniStatKind.CritDamage;
        string nameKey = LedgerPrefix + (isCrit ? "MiniTraces.CritName" : "MiniTraces.DamageName");
        string bonusKey =
            LedgerPrefix + (isCrit ? "MiniTraces.CritBonus" : "MiniTraces.DamageBonus");
        string descKey =
            LedgerPrefix + (isCrit ? "MiniTraces.CritDescription" : "MiniTraces.DamageDescription");

        return new ChrysosLedgerMiniTrace
        {
            Id = id,
            StatKind = kind,
            GetName = () => Language.GetTextValue(nameKey),
            GetBonusLabel = () =>
                Language.GetTextValue(
                    bonusKey,
                    GetStageTableValue(WeepCompatibility.IsCalamityBalanceActive, reqStage, isCrit)
                ),
            GetUnlockBossName = () => bossName,
            IsUnlocked = () => IsMiniTraceUnlocked(reqStage),
            GetDescription = _ =>
            {
                bool isCal = WeepCompatibility.IsCalamityBalanceActive;
                int val = GetStageTableValue(isCal, reqStage, isCrit);
                string profile = Language.GetTextValue(GetBalanceProfileLabelKey(isCal));
                return Language.GetTextValue(descKey, bossName, val, profile);
            },
        };
    }

    internal static bool IsMiniTraceUnlocked(ChrysosVanillaStage reqVanilla)
    {
        if (ChrysosLedgerSystem.IsCalamityLoaded)
        {
            return (int)ChrysosLedgerSystem.CalamityStage
                >= NihilityProgression.MapVanillaToCalamityStageIndex(reqVanilla);
        }

        return ChrysosLedgerSystem.VanillaStage >= reqVanilla;
    }

    internal static int GetStageTableValue(
        bool isCalamity,
        ChrysosVanillaStage vanillaStage,
        bool isCrit
    )
    {
        int[] table;
        if (isCalamity)
        {
            table = isCrit
                ? WeepBalance.CalamityBonusCritTable
                : WeepBalance.CalamityBaseDamageTable;
        }
        else
        {
            table = isCrit ? WeepBalance.VanillaBonusCritTable : WeepBalance.VanillaBaseDamageTable;
        }
        int rawIndex = isCalamity
            ? NihilityProgression.MapVanillaToCalamityStageIndex(vanillaStage)
            : (int)vanillaStage;
        int clamped = Math.Clamp(rawIndex, 0, table.Length - 1);
        return table[clamped];
    }
}
