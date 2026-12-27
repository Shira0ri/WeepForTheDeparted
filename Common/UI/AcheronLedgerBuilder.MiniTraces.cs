using System;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria.Localization;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static ChrysosLedgerTraceNode BuildRedOniTrace() =>
        new()
        {
            Id = "RedOni",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.RedOni.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.RedOni.Badge"),
            Kind = ChrysosLedgerTraceKind.Ascension,
            GetUnlockBossName = static () => NihilityProgression.GetAscensionUnlockHint(0),
            IsUnlocked = static () => NihilityProgression.IsAscensionUnlocked(0),
            GetKeybindOrCost = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.RedOni.Cost"),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.RedOni.Brief"),
            GetDescription = static _ =>
            {
                NaughtBalanceProfile p = WeepBalance.Active;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.RedOni.Description",
                    p.RedOniOpenerFloor,
                    p.RedOniMilestoneDream,
                    75,
                    50,
                    25
                );
            },
        };

    private static ChrysosLedgerTraceNode BuildAbyssGripTrace() =>
        new()
        {
            Id = "AbyssGrip",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.AbyssGrip.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.AbyssGrip.Badge"),
            Kind = ChrysosLedgerTraceKind.Ascension,
            GetUnlockBossName = static () => NihilityProgression.GetAscensionUnlockHint(1),
            IsUnlocked = static () => NihilityProgression.IsAscensionUnlocked(1),
            GetKeybindOrCost = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.AbyssGrip.Cost"),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.AbyssGrip.Brief"),
            GetDescription = static _ =>
            {
                NaughtBalanceProfile p = WeepBalance.Active;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.AbyssGrip.Description",
                    (p.AbyssGripPerDebuff * 100f).ToString("0.#", CultureInfo.InvariantCulture),
                    (p.AbyssGripPerDebuff * p.AbyssGripMaxDebuffs * 100f).ToString(
                        "0.#",
                        CultureInfo.InvariantCulture
                    ),
                    p.AbyssGripMaxDebuffs
                );
            },
        };

    private static ChrysosLedgerTraceNode BuildThunderCoreTrace() =>
        new()
        {
            Id = "ThunderCore",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.ThunderCore.Name"),
            GetBadge = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.ThunderCore.Badge"),
            Kind = ChrysosLedgerTraceKind.Ascension,
            GetUnlockBossName = static () => NihilityProgression.GetAscensionUnlockHint(2),
            IsUnlocked = static () => NihilityProgression.IsAscensionUnlocked(2),
            GetKeybindOrCost = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.ThunderCore.Cost"),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.ThunderCore.Brief"),
            GetDescription = static _ =>
            {
                NaughtBalanceProfile p = WeepBalance.Active;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.ThunderCore.Description",
                    AcheronCharmsCatalog.ToPercent(p.ThunderCoreBuffDamage),
                    AcheronCharmsCatalog.FormatSeconds(p.ThunderCoreBuffTicks),
                    NaughtPlayer.ThunderBoltTotalCount,
                    AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.ThunderBoltIntervalTicks),
                    AcheronCharmsCatalog.FormatTiles(ThunderCoreBolt.StrikeRadius),
                    AcheronCharmsCatalog.ToPercent(p.ThunderCoreBoltMult),
                    3,
                    1
                );
            },
        };

    private static ChrysosLedgerMiniTrace[] BuildMiniStatTraces() =>
        [
            // Left A2 branch (indices 0..2)
            BuildMiniTrace(
                "MiniCrit_EoC",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostEoC,
                "Eye of Cthulhu"
            ),
            BuildMiniTrace(
                "MiniDmg_Skeletron",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostSkeletron,
                "Skeletron"
            ),
            BuildMiniTrace(
                "MiniCrit_WoF",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostWallOfFlesh,
                "Wall of Flesh"
            ),
            // Right A4 branch (indices 3..5)
            BuildMiniTrace(
                "MiniDmg_WoF",
                ChrysosLedgerMiniStatKind.Damage,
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
                "MiniDmg_AllMechs",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostAllMechs,
                "All 3 Mechanical Bosses"
            ),
            // Top A6 branch (indices 6..7)
            BuildMiniTrace(
                "MiniDmg_Plantera",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostPlantera,
                "Plantera"
            ),
            BuildMiniTrace(
                "MiniCrit_Golem",
                ChrysosLedgerMiniStatKind.CritDamage,
                ChrysosVanillaStage.PostGolem,
                "Golem"
            ),
            // Bottom Domain branch (indices 8..9)
            BuildMiniTrace(
                "MiniDmg_Cultist",
                ChrysosLedgerMiniStatKind.Damage,
                ChrysosVanillaStage.PostCultist,
                "Lunatic Cultist"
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
