using System;
using System.Collections.Immutable;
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
                    p.RedOniOpenerDream,
                    p.RedOniOpenerKnots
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
                ImmutableArray<float> curve = WeepBalance.Active.AbyssDamageBonusByDebuffCount;
                static string FormatStep(ImmutableArray<float> steps, int index) =>
                    index < steps.Length
                        ? (steps[index] * 100f).ToString("0.#", CultureInfo.InvariantCulture)
                        : "0";
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.AbyssGrip.Description",
                    FormatStep(curve, 0),
                    FormatStep(curve, 1),
                    FormatStep(curve, 2),
                    FormatStep(curve, 3),
                    FormatStep(curve, 4)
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
                    AcheronCharmsCatalog.ToPercent(p.ThunderCoreStackDamageBonus),
                    WeepBalance.ThunderCorePulseCount,
                    AcheronCharmsCatalog.FormatSeconds(WeepBalance.ThunderCorePulseIntervalTicks),
                    AcheronCharmsCatalog.FormatTiles(WeepBalance.ThunderCoreBlastRadius),
                    AcheronCharmsCatalog.FormatTiles(WeepBalance.ThunderCoreChainHopRadius),
                    AcheronCharmsCatalog.ToPercent(p.ThunderCorePulseMult),
                    AcheronCharmsCatalog.ToPercent(p.ThunderCoreNonPrimaryRatio),
                    AcheronCharmsCatalog.FormatSeconds(
                        WeepBalance.ThunderCoreElectrifiedDurationTicks
                    )
                );
            },
        };

    private static ChrysosLedgerMiniTrace[] BuildMiniStatTraces()
    {
        NihilityProgression.MinorTraceDefinition[] defs = NihilityProgression.MinorTraces;
        var result = new ChrysosLedgerMiniTrace[defs.Length];
        for (int i = 0; i < defs.Length; i++)
            result[i] = BuildMiniTrace(defs[i]);
        return result;
    }

    private static ChrysosLedgerMiniTrace BuildMiniTrace(
        NihilityProgression.MinorTraceDefinition def
    )
    {
        (ChrysosLedgerMiniStatKind kind, string nameKey, string bonusKey, string descKey) =
            def.Stat switch
            {
                NihilityProgression.MinorTraceStat.CritDamage => (
                    ChrysosLedgerMiniStatKind.CritDamage,
                    "MiniTraces.CritName",
                    "MiniTraces.CritBonus",
                    "MiniTraces.CritDescription"
                ),
                NihilityProgression.MinorTraceStat.DefPen => (
                    ChrysosLedgerMiniStatKind.DefPen,
                    "MiniTraces.DefPenName",
                    "MiniTraces.DefPenBonus",
                    "MiniTraces.DefPenDescription"
                ),
                _ => (
                    ChrysosLedgerMiniStatKind.Damage,
                    "MiniTraces.DamageName",
                    "MiniTraces.DamageBonus",
                    "MiniTraces.DamageDescription"
                ),
            };
        int pct = (int)MathF.Round(def.Bonus * 100f);

        return new ChrysosLedgerMiniTrace
        {
            Id = def.Id,
            StatKind = kind,
            GetName = () => Language.GetTextValue(LedgerPrefix + nameKey),
            GetBonusLabel = () => Language.GetTextValue(LedgerPrefix + bonusKey, pct),
            GetUnlockBossName = () => def.UnlockBossName,
            IsUnlocked = () => IsMiniTraceUnlocked(def.RequiredStage),
            GetDescription = _ =>
                Language.GetTextValue(LedgerPrefix + descKey, def.UnlockBossName, pct),
        };
    }

    internal static bool IsMiniTraceUnlocked(ChrysosVanillaStage reqVanilla) =>
        NihilityProgression.IsMinorTraceUnlocked(reqVanilla);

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
