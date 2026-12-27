using System;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria;
using Terraria.Localization;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static ChrysosLedgerTraceNode[] BuildTraces() =>
        [
            // HSR '+' Kit cross: 0=Left (LMB), 1=Right (Skill), 2=Center (ULT), 3=Top (Talent), 4=Bottom (Domain)
            BuildComboTrace(),
            BuildFlashStepTrace(),
            BuildUltimateTrace(),
            BuildCrimsonKnotTrace(),
            BuildDomainTrace(),
            // HSR Ascension traces: 0=Left (A2 Red Oni), 1=Right (A4 Abyss Grip), 2=Top (A6 Thunder Core)
            BuildRedOniTrace(),
            BuildAbyssGripTrace(),
            BuildThunderCoreTrace(),
        ];

    private static ChrysosLedgerTraceNode BuildComboTrace() =>
        new()
        {
            Id = "Combo",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.Combo.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.Combo.Badge"),
            GetCategoryLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Combo.Category"),
            GetTagLabel = static () => Language.GetTextValue(LedgerPrefix + "Traces.Combo.Tag"),
            GetMetaLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Combo.MetaLabel"),
            GetMetaValue = static _ =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                float reachMult = NaughtPlayer.OdachiReachMultiplier;
                float minTiles = SafeArrayAt(b.ComboBaseReachPx, 0, 0f) * reachMult / 16f;
                float maxTiles = SafeArrayAt(b.ComboBaseReachPx, 3, 0f) * reachMult / 16f;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Combo.MetaValue",
                    minTiles,
                    maxTiles
                );
            },
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.Combo.Brief"),
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Combo.Cost"),
            GetDescription = static p =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                int dmg = p.GetWeaponDamage(GetDisplayNaughtItem(p));
                float reachMult = NaughtPlayer.OdachiReachMultiplier;
                float minTiles = SafeArrayAt(b.ComboBaseReachPx, 0, 0f) * reachMult / 16f;
                float maxTiles = SafeArrayAt(b.ComboBaseReachPx, 3, 0f) * reachMult / 16f;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Combo.Description",
                    dmg,
                    minTiles,
                    maxTiles,
                    AcheronCharmsCatalog.ToPercent(WeepBalance.SureHitDoubleHitMult),
                    AcheronCharmsCatalog.ToPercent(WeepBalance.SureHitRailDefPen),
                    AcheronCharmsCatalog.ToPercent(WeepBalance.SureHitRailKnotBonusPerStack),
                    AcheronCharmsCatalog.ToPercent(
                        WeepBalance.SureHitRailKnotBonusPerStack
                            * CrimsonKnotGlobalNpc.MaxKnotStacks
                    ),
                    AcheronCharmsCatalog.FormatTiles(WeepBalance.SureHitRailHalfWidthPx * 2f),
                    AcheronCharmsCatalog.FormatTiles(WeepBalance.SureHitPointBlankGracePx)
                );
            },
        };

    private static ChrysosLedgerTraceNode BuildFlashStepTrace() =>
        new()
        {
            Id = "FlashStep",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.Badge"),
            GetCategoryLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.Category"),
            GetTagLabel = static () => Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.Tag"),
            GetMetaLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.MetaLabel"),
            GetMetaValue = static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.FlashStep.MetaValue",
                    WeepBalance.Active.DashMaxCharges,
                    WeepBalance.Active.DashCooldownTicks / 60f
                ),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.FlashStep.Brief"),
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.FlashStep.Cost",
                    WeepBalance.Active.DashMaxCharges,
                    WeepBalance.Active.DashCooldownTicks / 60f
                ),
            GetDescription = FormatFlashStepDescription,
            GetLiveStatus = static p =>
            {
                NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                int clones = AcheronChrysosRegistration.CountActiveClones(p);
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.FlashStep.LiveStatus",
                    AcheronChrysosRegistration.FormatDashStatus(mp),
                    clones
                );
            },
        };

    private static string FormatFlashStepDescription(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        int d1 = AcheronCharmsCatalog.ToPercent(SafeArrayAt(b.DashSlashDamageMults, 0, 0f));
        int d2 = AcheronCharmsCatalog.ToPercent(SafeArrayAt(b.DashSlashDamageMults, 1, 0f));
        int d3 = AcheronCharmsCatalog.ToPercent(SafeArrayAt(b.DashSlashDamageMults, 2, 0f));
        float lastDashMult =
            !b.DashSlashDamageMults.IsDefault && b.DashSlashDamageMults.Length > 0
                ? b.DashSlashDamageMults[^1]
                : 0f;
        int d4 = AcheronCharmsCatalog.ToPercent(lastDashMult);
        string recastWin = AcheronCharmsCatalog.FormatSeconds(b.DashRecastWindowTicks);
        string fuseSec = AcheronCharmsCatalog.FormatSeconds(b.CloneExpiryDelayTicks);
        string cdSec = AcheronCharmsCatalog.FormatSeconds(b.DashCooldownTicks);
        int splashPct = AcheronCharmsCatalog.ToPercent(b.OctoboltRiftSplashRatio);
        float tier3BaseTotal = 4f * b.CycleSlashDamageMult;
        float tier3E5Total = 4f * b.E5CycleSlashDamageMult;
        int baseCutPct = AcheronCharmsCatalog.ToPercent((0.30f * tier3BaseTotal) / 3f);
        int primaryPct = AcheronCharmsCatalog.ToPercent(
            0.70f * tier3BaseTotal * b.OctoboltRiftBurstMult
        );
        float combinedScale = 0.30f + 0.70f * b.OctoboltRiftBurstMult;
        int fullTotalPct = AcheronCharmsCatalog.ToPercent(tier3BaseTotal * combinedScale);
        int e5TotalPct = AcheronCharmsCatalog.ToPercent(tier3E5Total * combinedScale);
        return Language.GetTextValue(
            LedgerPrefix + "Traces.FlashStep.Description",
            b.DashMinDistPx / 16f,
            b.DashMaxDistPx / 16f,
            b.DashMaxCharges,
            AcheronCharmsCatalog.FormatSeconds(b.DashRecastCooldownTicks),
            recastWin,
            cdSec,
            d1,
            d2,
            d3,
            d4,
            fuseSec,
            baseCutPct,
            primaryPct,
            splashPct,
            fullTotalPct,
            e5TotalPct
        );
    }

    private static ChrysosLedgerTraceNode BuildCrimsonKnotTrace() =>
        new()
        {
            Id = "CrimsonKnot",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.Name"),
            GetBadge = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.Badge"),
            GetCategoryLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.Category"),
            GetTagLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.Tag"),
            GetMetaLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.MetaLabel"),
            GetMetaValue = static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.CrimsonKnot.MetaValue",
                    NaughtPlayer.MaxSlashedDream
                ),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.CrimsonKnot.Brief"),
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.CrimsonKnot.Cost",
                    NaughtPlayer.MaxSlashedDream
                ),
            GetDescription = static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.CrimsonKnot.Description",
                    NaughtPlayer.MaxSlashedDream,
                    AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.SelfDebuffGlobalCooldownTicks),
                    AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.SelfDebuffCooldownTicks),
                    AcheronCharmsCatalog.FormatSeconds(
                        NaughtPlayer.AlliedDebuffGlobalCooldownTicks
                    ),
                    AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.AlliedDebuffCooldownTicks),
                    NaughtPlayer.BaseMaxOverflowDream,
                    NaughtPlayer.E5MaxOverflowDream
                ),
            GetLiveStatus = static p =>
            {
                NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.CrimsonKnot.LiveStatus",
                    mp.SlashedDream,
                    NaughtPlayer.MaxSlashedDream,
                    mp.OverflowDream,
                    NaughtPlayer.CurrentMaxOverflowDream
                );
            },
        };

    private static ChrysosLedgerTraceNode BuildUltimateTrace() =>
        new()
        {
            Id = "Ultimate",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.Badge"),
            GetCategoryLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.Category"),
            GetTagLabel = static () => Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.Tag"),
            GetMetaLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.MetaLabel"),
            GetMetaValue = static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Traces.Ultimate.MetaValue",
                    NaughtPlayer.MaxSlashedDream
                ),
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.Ultimate.Brief"),
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
            {
                string key = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.UltKeybind,
                    "V"
                );
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Ultimate.Cost",
                    key,
                    NaughtPlayer.MaxSlashedDream
                );
            },
            GetDescription = static _ =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                string ultKey = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.UltKeybind,
                    "V"
                );
                string domKey = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.SkillKeybind,
                    "C"
                );
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Ultimate.Description",
                    NaughtPlayer.MaxSlashedDream,
                    ultKey,
                    domKey,
                    b.RainbladeBaseMult,
                    b.RainbladeKnotMult,
                    b.ResurgeBaseMult,
                    b.ResurgeKnotMult
                );
            },
            GetLiveStatus = FormatUltimateLiveStatus,
        };

    private static string FormatUltimateLiveStatus(Player p)
    {
        NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
        if (mp.UltimateRecastCooldown > 0)
            return Language.GetTextValue(
                LedgerPrefix + "Traces.Ultimate.StatusRecast",
                mp.UltimateRecastCooldown / 60f
            );
        if (mp.SlashedDream >= NaughtPlayer.MaxSlashedDream)
            return Language.GetTextValue(
                LedgerPrefix
                    + (
                        AcheronChrysosRegistration.IsDomainActiveFor(p)
                            ? "Traces.Ultimate.StatusReadyFull"
                            : "Traces.Ultimate.StatusReadyPartial"
                    )
            );
        return Language.GetTextValue(
            LedgerPrefix + "Traces.Ultimate.StatusCharging",
            mp.SlashedDream,
            NaughtPlayer.MaxSlashedDream
        );
    }

    private static ChrysosLedgerTraceNode BuildDomainTrace() =>
        new()
        {
            Id = "Domain",
            GetName = static () => Language.GetTextValue(LedgerPrefix + "Traces.Domain.Name"),
            GetBadge = static () => Language.GetTextValue(LedgerPrefix + "Traces.Domain.Badge"),
            GetCategoryLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Domain.Category"),
            GetTagLabel = static () => Language.GetTextValue(LedgerPrefix + "Traces.Domain.Tag"),
            GetMetaLabel = static () =>
                Language.GetTextValue(LedgerPrefix + "Traces.Domain.MetaLabel"),
            GetMetaValue = static _ =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Domain.MetaValue",
                    AcheronCharmsCatalog.FormatSeconds(b.DomainHoldDurationTicks),
                    AcheronCharmsCatalog.FormatSeconds(b.DomainCooldownTicks)
                );
            },
            GetBriefDescription = static _ =>
                Language.GetTextValue(LedgerPrefix + "Traces.Domain.Brief"),
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                string key = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.SkillKeybind,
                    "C"
                );
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Domain.Cost",
                    key,
                    AcheronCharmsCatalog.FormatSeconds(b.DomainHoldDurationTicks),
                    AcheronCharmsCatalog.FormatSeconds(b.DomainCooldownTicks)
                );
            },
            GetDescription = static _ =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                bool hasE4 = NaughtPlayer.HasEidolon4;
                string domKey = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.SkillKeybind,
                    "C"
                );
                return Language.GetTextValue(
                    LedgerPrefix + "Traces.Domain.Description",
                    domKey,
                    AcheronCharmsCatalog.FormatSeconds(b.DomainHoldDurationTicks),
                    AcheronCharmsCatalog.FormatSeconds(b.DomainCooldownTicks),
                    AcheronCharmsCatalog.FormatSeconds(
                        WeepBalance.ActiveDomainShredDurationTicks(hasE4)
                    ),
                    AcheronCharmsCatalog.ToPercent(WeepBalance.ActiveDomainDrShredFraction(hasE4)),
                    AcheronCharmsCatalog.ToPercent(
                        WeepBalance.ActiveDomainDefenseShredFraction(hasE4)
                    ),
                    AcheronCharmsCatalog.ToPercent(WeepBalance.SureHitDoubleHitMult)
                );
            },
            GetLiveStatus = static p =>
                AcheronChrysosRegistration.FormatDomainStatus(p, p.GetModPlayer<NaughtPlayer>()),
        };

    private static ChrysosLedgerEidolonNode[] BuildEidolons() =>
        [
            BuildEidolonNode(1, "E1", 0, static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Eidolons.E1.Description",
                    (int)MathF.Round(WeepBalance.Active.E1CritBonus)
                )
            ),
            BuildEidolonNode(2, "E2", 1, static _ =>
                Language.GetTextValue(
                    LedgerPrefix + "Eidolons.E2.Description",
                    AcheronCharmsCatalog.FormatSeconds(
                        WeepBalance.Active.E2PassiveDreamIntervalTicks
                    )
                )
            ),
            BuildEidolonNode(3, "E3", 2, BuildE3Description),
            BuildEidolonNode(4, "E4", 3, BuildE4Description),
            BuildEidolonNode(5, "E5", 4, BuildE5Description),
            BuildEidolonNode(6, "E6", 5, BuildE6Description),
            new()
            {
                Index = 7,
                Badge = "EX",
                Crest = "EX",
                GetTitle = static () => Language.GetTextValue(LedgerPrefix + "Eidolons.EX.Title"),
                GetUnlockBossName = static () => NihilityProgression.GetEidolonUnlockHint(6),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(6),
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    return Language.GetTextValue(
                        LedgerPrefix + "Eidolons.EX.Description",
                        (int)MathF.Round(b.ExFollowUpAoeMult * 100f),
                        b.ExFollowUpBounceCount,
                        (int)MathF.Round(b.ExFollowUpBounceMult * 100f),
                        b.ExFollowUpCooldownTicks / 60f
                    );
                },
            },
        ];

    private static ChrysosLedgerEidolonNode BuildEidolonNode(
        int index,
        string locKey,
        int unlockIndex,
        Func<Player, string> getDescription
    ) =>
        new()
        {
            Index = index,
            GetTitle = () => Language.GetTextValue($"{LedgerPrefix}Eidolons.{locKey}.Title"),
            GetUnlockBossName = () => NihilityProgression.GetEidolonUnlockHint(unlockIndex),
            IsUnlocked = () => NihilityProgression.IsEidolonUnlocked(unlockIndex),
            GetDescription = getDescription,
        };

    private static string BuildE3Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        return Language.GetTextValue(
            LedgerPrefix + "Eidolons.E3.Description",
            b.E3RainbladeBaseMult,
            b.E3RainbladeKnotMult,
            15
        );
    }

    private static string BuildE4Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        int e4UltPct = AcheronCharmsCatalog.ToPercent(WeepBalance.E4UltimateDamageMult - 1f);
        return Language.GetTextValue(
            LedgerPrefix + "Eidolons.E4.Description",
            e4UltPct,
            AcheronCharmsCatalog.ToPercent(b.DomainDrShredFraction),
            AcheronCharmsCatalog.ToPercent(b.E4DomainDrShredFraction),
            AcheronCharmsCatalog.ToPercent(b.DomainDefenseShredFraction),
            AcheronCharmsCatalog.ToPercent(b.E4DomainDefenseShredFraction),
            AcheronCharmsCatalog.FormatSeconds(b.DomainShredDurationTicks),
            AcheronCharmsCatalog.FormatSeconds(b.E4DomainShredDurationTicks)
        );
    }

    private static string BuildE5Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        return Language.GetTextValue(
            LedgerPrefix + "Eidolons.E5.Description",
            b.E5ResurgeBaseMult,
            b.E5ResurgeKnotMult,
            NaughtPlayer.E5MaxOverflowDream,
            AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult),
            AcheronCharmsCatalog.ToPercent(4f * b.E5CycleSlashDamageMult)
        );
    }

    private static string BuildE6Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        int e4UltPct = AcheronCharmsCatalog.ToPercent(WeepBalance.E4UltimateDamageMult - 1f);
        int scalePct = AcheronCharmsCatalog.ToPercent(b.KarmaSeverE6Scale);
        float bypassPct = b.KarmaSeverBossDrPeel * b.KarmaSeverE6Scale * 100f;
        return Language.GetTextValue(
            LedgerPrefix + "Eidolons.E6.Description",
            e4UltPct,
            scalePct,
            bypassPct
        );
    }
}
