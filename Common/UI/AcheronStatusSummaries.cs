using System;
using System.Globalization;
using ChrysosLib;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronStatusSummaries
{
    internal const string LocalizationPrefix = "Mods.WeepForTheDeparted.UI.EnemyStatus.";

    private static bool _modContentLoaded;

    internal static void SetModContentLoaded(bool loaded) => _modContentLoaded = loaded;

    internal static NPC? SafeResolveAnchor(NPC? npc)
    {
        if (npc is not { active: true })
            return null;

        if (Main.npc is null)
            return npc;

        return CrimsonKnotTargeting.ResolveKnotAnchor(npc);
    }

    internal static bool SafeTryGetKnotData(NPC? npc, out CrimsonKnotGlobalNpc? knotData)
    {
        knotData = null;
        if (!_modContentLoaded)
            return false;

        NPC? anchor = SafeResolveAnchor(npc);
        if (anchor is not { active: true } || anchor.type <= NPCID.None)
            return false;

        return anchor.TryGetGlobalNPC(out knotData);
    }

    internal static int SafeCountUniqueDebuffs(NPC? npc)
    {
        if (npc is not { active: true } || Main.npc is null || Main.debuff is null)
            return 0;

        return CrimsonKnotTargeting.CountUniqueDebuffs(npc);
    }

    internal static string GetAbyssGripSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        NaughtPlayer.GetAbyssGripScaling(out float perDebuff, out int maxDebuffs);
        int debuffCount = SafeCountUniqueDebuffs(npc);
        int effectiveCount = Math.Min(debuffCount, maxDebuffs);
        float vulnPct = effectiveCount * perDebuff * 100f;
        float perPct = perDebuff * 100f;
        int capPct = (int)MathF.Round(ChrysosLibTuning.MaxVulnerabilityFraction * 100f);
        return StatusText(
            "AbyssGrip.Summary",
            "Void Affliction · {0:0.#}% Vulnerability (+{1:0.#}%/debuff, {2}/{3} debuffs; {4}% cap)",
            vulnPct,
            perPct,
            effectiveCount,
            maxDebuffs,
            capPct
        );
    }

    internal static string GetWitheredRiverSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int peelPct = WeepTextFormatting.ToPercent(WeepBalance.Active.WitheredRiverDrPeel);
        int capPct = WeepTextFormatting.ToPercent(ChrysosLibTuning.MaxDamageBypassFraction);
        return StatusText(
            "WitheredRiver.Summary",
            "Void Affliction · Incoming Naught hits gain {0}% DR Bypass ({1}% cap)",
            peelPct,
            capPct
        );
    }

    internal static string GetNihilityDomainSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        bool hasE4 = NihilityProgression.IsEidolonUnlocked(3);
        int drPct = WeepTextFormatting.ToPercent(WeepBalance.ActiveDomainDrShredFraction(hasE4));
        int defPct = WeepTextFormatting.ToPercent(
            WeepBalance.ActiveDomainDefenseShredFraction(hasE4)
        );
        return StatusText(
            "NihilityDomain.Summary",
            "Void Affliction · -{0}% DR ({1}% DEF fallback)",
            drPct,
            defPct
        );
    }

    internal static string GetMirageFizzleSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int tier = WeepLightConeTuning.CurrentTierIndex;
        float maxPct = WeepLightConeTuning.MaxFizzleFinalDamageBonus[tier] * 100f;
        int cap = WeepLightConeTuning.FizzleDebuffCap;
        int debuffs = Math.Min(SafeCountUniqueDebuffs(npc), cap);
        float currentPct = maxPct * (debuffs / (float)cap);
        return StatusText(
            "MirageFizzle.Summary",
            "Up to +{0:0.#}% Final Melee DMG (scales with close proximity; max +{1:0.#}% at {2} debuffs)",
            currentPct,
            maxPct,
            cap
        );
    }

    internal static string GetShadowCrucibleSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int overlap =
            SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? knotData) && knotData != null
                ? knotData.Crucible.OverlapCount
                : 0;
        return FormatShadowCrucibleSummary(overlap);
    }

    internal static string FormatShadowCrucibleSummary(int overlap)
    {
        float dotMult = overlap > 0 ? CrimsonKnotGlobalNpc.GetCrucibleDotMultiplier(overlap) : 1f;
        int popPct = WeepTextFormatting.ToPercent(WeepBalance.Active.CruciblePopRatio);
        return StatusText(
            "ShadowCrucible.Summary",
            "Void Affliction · {0:0.##}x DoT amp; stores {1}% for Mirage Sequence detonation",
            dotMult,
            popPct
        );
    }

    internal static string GetCrimsonKnotSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int maxStacks =
            reading.MaxStacks > 0 ? reading.MaxStacks : CrimsonKnotGlobalNpc.MaxKnotStacks;
        int stacks = Math.Clamp(reading.Stacks, 0, maxStacks);
        return StatusText(
            "CrimsonKnot.Summary",
            "{0}/{1} stacks (anchored; detonates on Ultimate)",
            stacks,
            maxStacks
        );
    }

    internal static string GetMarionetteBindSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int maxStacks = reading.MaxStacks > 0 ? reading.MaxStacks : WeepBalance.MaxMarionetteClones;
        int stacks = Math.Clamp(reading.Stacks, 0, maxStacks);
        NaughtBalanceProfile profile = WeepBalance.Active;
        int sharePct = WeepTextFormatting.ToPercent(
            Math.Min(stacks * profile.MarionetteSharePerClone, profile.MarionetteShareCap)
        );
        return StatusText(
            "MarionetteBind.Summary",
            "{0}/{1} tethers ({2}% shared DMG)",
            stacks,
            maxStacks,
            sharePct
        );
    }

    internal static string GetCrucibleBrandSummary(NPC? npc, ChrysosCustomStatusReading reading)
    {
        int maxStacks = reading.MaxStacks > 0 ? reading.MaxStacks : WeepBalance.MaxCrucibleClones;
        int overlap = Math.Clamp(reading.Stacks, 0, maxStacks);
        float chargeRatio =
            SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? knotData) && knotData != null
                ? knotData.Crucible.DisplayedChargeRatio
                : 0f;
        int chargePct = WeepTextFormatting.ToPercent(chargeRatio);
        float dotMult = overlap > 0 ? CrimsonKnotGlobalNpc.GetCrucibleDotMultiplier(overlap) : 1f;
        return StatusText(
            "CrucibleBrand.Summary",
            "{0}/{1} auras · {2}% charge ({3:0.##}x DoT)",
            overlap,
            maxStacks,
            chargePct,
            dotMult
        );
    }

    internal static string GetNihilityTimeStopSummary(
        NPC? npc,
        ChrysosCustomStatusReading reading
    ) =>
        StatusText(
            "NihilityTimeStop.Summary",
            "Frozen in Nihility stasis (AI, velocity, and DoTs suspended)"
        );

    internal static string StatusText(string key, string fallback, params object[] args)
    {
        string fullKey = LocalizationPrefix + key;
        string localized = Language.GetTextValue(fullKey, args);
        if (
            !string.IsNullOrEmpty(localized)
            && !string.Equals(localized, fullKey, StringComparison.Ordinal)
        )
            return localized;

        return args.Length > 0
            ? string.Format(CultureInfo.InvariantCulture, fallback, args)
            : fallback;
    }
}
