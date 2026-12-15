using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using RT = ChrysosLib.UI.ChrysosLedgerRichText;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static ChrysosLedgerTraceNode[] BuildTraces() =>
        [
            BuildComboTrace(),
            BuildFlashStepTrace(),
            BuildCrimsonKnotTrace(),
            BuildUltimateTrace(),
            BuildDomainTrace(),
        ];

    private static ChrysosLedgerTraceNode BuildComboTrace() =>
        new()
        {
            Id = "Combo",
            Name = "4-Beat Odachi Combo",
            Badge = "LMB",
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () => "LMB · True Melee Sequence",
            RelatedEidolons = new[] { "E3", "E6", "EX" },
            GetDescription = static p =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                int dmg = p.GetWeaponDamage(GetDisplayNaughtItem(p));
                float reachMult = NaughtPlayer.OdachiReachMultiplier;
                float minTiles = b.ComboBaseReachPx[0] * reachMult / 16f;
                float maxTiles = b.ComboBaseReachPx[3] * reachMult / 16f;
                return $"Unleash a 4-beat {RT.Keyword("True Melee")} odachi flow: Horizontal Draw Cut -> Downward Cross-Slash -> Rising Reverse Sweep -> Overhead Helm Splitter.\n\n"
                    + $"Base strike damage {RT.Num(dmg.ToString(CultureInfo.InvariantCulture))}; current blade reach spans {RT.Num($"{minTiles:0.0}-{maxTiles:0.0} tiles")}. "
                    + $"Each full combo weaves smoothly into {RT.Keyword("Flash Step")} cancels.";
            },
        };

    private static ChrysosLedgerTraceNode BuildFlashStepTrace() =>
        new()
        {
            Id = "FlashStep",
            Name = "Flash Step & Shadow Clones",
            Badge = "RMB",
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
                $"RMB · {WeepBalance.Active.DashMaxCharges} Charges · {WeepBalance.Active.DashCooldownTicks / 60f:0.0}s CD",
            RelatedEidolons = new[] { "E5", "E6" },
            GetDescription = static _ =>
            {
                NaughtBalanceProfile b = WeepBalance.Active;
                int d1 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[0]);
                int d2 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[1]);
                int d3 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[2]);
                int d4 = AcheronCharmsCatalog.ToPercent(
                    b.DashSlashDamageMults[b.DashSlashDamageMults.Length - 1]
                );
                string recastWin = AcheronCharmsCatalog.FormatSeconds(b.DashRecastWindowTicks);
                string fuseSec = AcheronCharmsCatalog.FormatSeconds(b.CloneExpiryDelayTicks);
                string cdSec = AcheronCharmsCatalog.FormatSeconds(b.DashCooldownTicks);
                int splashPct = AcheronCharmsCatalog.ToPercent(b.OctoboltRiftSplashRatio);
                int fullTotalPct = AcheronCharmsCatalog.ToPercent(4f * b.CycleSlashDamageMult);
                int e5TotalPct = AcheronCharmsCatalog.ToPercent(4f * b.E5CycleSlashDamageMult);
                return $"Blink forward ({RT.Num($"{b.DashMinDistPx / 16f:0.0}-{b.DashMaxDistPx / 16f:0.0} tiles")}) up to {RT.Num(b.DashMaxCharges.ToString(CultureInfo.InvariantCulture))} times ({RT.Num("0.25s")} recast CD, {RT.Num($"{recastWin}s")} window, {RT.Num($"{cdSec}s")} CD from last charge).\n\n"
                    + $"Each dash slices enemies along your path ({RT.Num($"{d1}%/{d2}%/{d3}%/{d4}%")} True Melee DMG) and leaves a {RT.Keyword("Shadow Clone")}. "
                    + $"{RT.Num($"{fuseSec}s")} after the final charge or recast expiry, the first clone chains through each clone ({RT.Num("30%")}) into an {RT.Keyword("Octobolt Cross-Rift")} ({RT.Num("70%")} primary, {RT.Num($"{splashPct}%")} Blast AoE; {RT.Num($"{fullTotalPct}%")} total at 3+ clones, {RT.Num($"{e5TotalPct}%")} at E5) and grants {RT.Num("+1 Slashed Dream")} & {RT.Num("+1 Crimson Knot")}.";
            },
            GetLiveStatus = static p =>
            {
                NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                int clones = AcheronChrysosRegistration.CountActiveClones(p);
                return $"Flash Step: {AcheronChrysosRegistration.FormatDashStatus(mp, verbose: false)} · Active Clones: {clones}";
            },
        };

    private static ChrysosLedgerTraceNode BuildCrimsonKnotTrace() =>
        new()
        {
            Id = "CrimsonKnot",
            Name = "Crimson Knot & Debuff Harvest",
            Badge = "PASSIVE",
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () => "Passive · Up to 9 Stacks",
            RelatedEidolons = new[] { "E1", "E2" },
            GetDescription = static _ =>
            {
                string selfGlobal = AcheronCharmsCatalog.FormatSeconds(
                    NaughtPlayer.SelfDebuffGlobalCooldownTicks
                );
                string selfCd = AcheronCharmsCatalog.FormatSeconds(
                    NaughtPlayer.SelfDebuffCooldownTicks
                );
                string allyGlobal = AcheronCharmsCatalog.FormatSeconds(
                    NaughtPlayer.AlliedDebuffGlobalCooldownTicks
                );
                string allyCd = AcheronCharmsCatalog.FormatSeconds(
                    NaughtPlayer.AlliedDebuffCooldownTicks
                );
                return $"Inflicting debuffs while {RT.Keyword("Naught")} is active (including while stowed) harvests {RT.Keyword("Slashed Dream")} and brands enemies with {RT.Keyword("Crimson Knot")} (max {RT.Num("9")} stacks).\n\n"
                    + $"Debuff ICD: {RT.Num($"{selfGlobal}s")} global / {RT.Num($"{selfCd}s")} per debuff self; {RT.Num($"{allyGlobal}s")} global / {RT.Num($"{allyCd}s")} per debuff allies. Excess Slashed Dream beyond {RT.Num("9")} stores into {RT.Keyword("Overflow Dream")} (cap {RT.Num("3")}, or {RT.Num("5")} at E5).";
            },
            GetLiveStatus = static p =>
            {
                NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                return $"Slashed Dream: {mp.SlashedDream}/{NaughtPlayer.MaxSlashedDream} · Overflow: {mp.OverflowDream}/{NaughtPlayer.CurrentMaxOverflowDream}";
            },
        };

    private static ChrysosLedgerTraceNode BuildUltimateTrace() =>
        new()
        {
            Id = "Ultimate",
            Name = "Slashed Dream Cries in Red",
            Badge = "ULT",
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
            {
                string key = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.UltKeybind,
                    "V"
                );
                return $"[{key}] · {NaughtPlayer.MaxSlashedDream} Slashed Dream";
            },
            RelatedEidolons = new[] { "E3", "E4", "E5", "E6" },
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
                return $"Requires {RT.Num("9")} {RT.Keyword("Slashed Dream")}. Press [{ultKey}] anywhere to freeze time and unleash 3 {RT.Keyword("Rainblade")} strikes followed by {RT.Keyword("Stygian Resurge")}.\n\n"
                    + $"Outside [{domKey}] {RT.Keyword("Nihility Domain")}, unfolds a circular half-screen {RT.Keyword("Partial Domain")} (grants E4 inside circle, without Domain CD or Void Echo). Cast inside or during Domain closing to extend the full Domain for the Ultimate.\n\n"
                    + $"Rainblade: {RT.Num($"{b.RainbladeBaseMult:0.00}x")} (+{RT.Num($"{b.RainbladeKnotMult:0.00}x")}/knot). "
                    + $"Stygian Resurge: {RT.Num($"{b.ResurgeBaseMult:0.00}x")} (+{RT.Num($"{b.ResurgeKnotMult:0.00}x")}/knot), detonating all Crimson Knots and refunding {RT.Keyword("Overflow Dream")}.";
            },
            GetLiveStatus = static p =>
            {
                NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                if (mp.UltimateRecastCooldown > 0)
                    return $"Recast Cooldown: {mp.UltimateRecastCooldown / 60f:0.0}s";
                if (mp.SlashedDream >= NaughtPlayer.MaxSlashedDream)
                    return AcheronChrysosRegistration.IsDomainActiveFor(p)
                        ? "Ready (Full Domain)"
                        : "Ready (Partial Domain)";
                return $"Charging: {mp.SlashedDream}/{NaughtPlayer.MaxSlashedDream}";
            },
        };

    private static ChrysosLedgerTraceNode BuildDomainTrace() =>
        new()
        {
            Id = "Domain",
            Name = "Nihility Domain",
            Badge = "SKILL",
            Kind = ChrysosLedgerTraceKind.Kit,
            GetKeybindOrCost = static () =>
            {
                string key = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.SkillKeybind,
                    "C"
                );
                return $"[{key}] · 9s Field · 18s CD";
            },
            RelatedEidolons = new[] { "E4" },
            GetDescription = static _ =>
            {
                string domKey = AcheronChrysosRegistration.ResolveKey(
                    ChrysosKeybindSystem.SkillKeybind,
                    "C"
                );
                NaughtBalanceProfile profile = WeepBalance.Active;
                int drPct = AcheronCharmsCatalog.ToPercent(profile.DomainDrShredFraction);
                int defensePct = AcheronCharmsCatalog.ToPercent(profile.DomainDefenseShredFraction);
                string duration = AcheronCharmsCatalog.FormatSeconds(
                    profile.DomainShredDurationTicks
                );
                return $"Press [{domKey}] while {RT.Keyword("Naught")} is active to unfurl {RT.Keyword("Nihility Domain")} for {RT.Num("9s")} (extended for the full duration of Ultimate; {RT.Num("18s")} CD starts once closing finishes).\n\n"
                    + $"Naught hits inside the full Domain apply {RT.Keyword("Crimson Nihility")} for {RT.Num($"{duration}s")}, refreshed on hit and allowed to linger after closing. Reduces breakable enemy DR proportionally by {RT.Num($"{drPct}%")}, or shreds {RT.Num($"{defensePct}%")} defense on targets without DR; never both. All attackers benefit, without stacking between casters.\n\n"
                    + "Counts for Slashed Dream, Crimson Knots, and other debuff effects under their normal cooldowns. Withered River can extend the initial boss application. Partial Domain uses the red blade but does not apply the shred.";
            },
            GetLiveStatus = static p =>
                AcheronChrysosRegistration.FormatDomainStatus(p, p.GetModPlayer<NaughtPlayer>()),
        };

    private static ChrysosLedgerEidolonNode[] BuildEidolons() =>
        [
            BuildEidolonNode(1, "Silenced Sky", 0, static _ =>
                $"True Melee hits against debuffed enemies gain {RT.Num($"+{(int)MathF.Round(WeepBalance.Active.E1CritBonus)}%")} Crit Chance.\n\n"
                + RT.Muted(
                    "\"Beneath the quiet canopy, the blade sings at the beginning of truth.\""
                )
            ),
            BuildEidolonNode(2, "Mute Thunder", 1, static _ =>
                $"While wielding {RT.Keyword("Naught")} in combat (including while stowed), passively generates {RT.Num("+1 Slashed Dream")} every {RT.Num($"{AcheronCharmsCatalog.FormatSeconds(WeepBalance.Active.E2PassiveDreamIntervalTicks)}s")}.\n\n"
                + RT.Muted("\"Silent thunder shakes the mountain; the sun sinks into stillness.\"")
            ),
            BuildEidolonNode(3, "Frosty Strands", 2, BuildE3Description),
            BuildEidolonNode(4, "Shrine in Flame", 3, static _ =>
                $"Enemies within {RT.Keyword("Nihility Domain")} take {RT.Num("+8%")} increased Ultimate damage.\n\n"
                + RT.Muted(
                    "\"Flames spread through the mirror, revealing shadows destined to fade.\""
                )
            ),
            BuildEidolonNode(5, "Strewn Petals", 4, BuildE5Description),
            BuildEidolonNode(6, "Apocalypse, the Emancipator", 5, BuildE6Description),
            new()
            {
                Index = 7,
                Badge = "EX",
                Crest = "EX",
                Title = "Horizon's Severance",
                UnlockBossName = "Moon Lord",
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(6),
                GetDescription = static _ =>
                    $"Odachi combo reach increased by an additional {RT.Num("+15%")}. Every combo slash launches a {RT.Num($"{AcheronCharmsCatalog.ToPercent(WeepBalance.Active.ExWaveDamageMult)}%")} crimson spatial wave that cannot double-hit enemies struck by the blade.\n\n"
                    + RT.Muted("\"Beyond the horizon's scar, every swing parts reality itself.\""),
            },
        ];

    private static ChrysosLedgerEidolonNode BuildEidolonNode(
        int index,
        string title,
        int unlockIndex,
        Func<Player, string> getDescription
    ) =>
        new()
        {
            Index = index,
            Title = title,
            UnlockBossName = NihilityProgression.GetEidolonUnlockHint(unlockIndex),
            IsUnlocked = () => NihilityProgression.IsEidolonUnlocked(unlockIndex),
            GetDescription = getDescription,
        };

    private static string BuildE3Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        return $"{RT.Keyword("Rainblade")} base damage increased to {RT.Num($"{b.E3RainbladeBaseMult:0.00}x")} (+{RT.Num($"{b.E3RainbladeKnotMult:0.00}x")} per knot). Odachi combo reach increased by {RT.Num("+15%")}.\n\n"
            + RT.Muted(
                "\"Fine rain like strands, frost sealing the edge; each slash unravels space.\""
            );
    }

    private static string BuildE5Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        return $"{RT.Keyword("Stygian Resurge")} damage increased to {RT.Num($"{b.E5ResurgeBaseMult:0.00}x")} (+{RT.Num($"{b.E5ResurgeKnotMult:0.00}x")} per knot). "
            + $"{RT.Keyword("Overflow Dream")} cap raised to {RT.Num("5")}; Clone Cycle unit scaling raised to {RT.Num($"{AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult)}%")} ({RT.Num($"{AcheronCharmsCatalog.ToPercent(4f * b.E5CycleSlashDamageMult)}%")} at 3 clones).\n\n"
            + RT.Muted("\"The spider lily withers, petals falling like rain, leaving quietude.\"");
    }

    private static string BuildE6Description(Player _)
    {
        NaughtBalanceProfile b = WeepBalance.Active;
        int scalePct = AcheronCharmsCatalog.ToPercent(b.KarmaSeverE6Scale);
        float bypassPct = b.KarmaSeverBossDrPeel * b.KarmaSeverE6Scale * 100f;
        return $"Odachi combos, Clone Cycle slashes, and EX waves inherit {RT.Keyword("Ultimate")} status (full E4 {RT.Num("+8%")}, {RT.Num($"{scalePct}%")} Severance scaling: {RT.Num($"{bypassPct:0.#}%")} DR bypass / defense pierce). Clone Cycle adds {RT.Num("+1 converging cut")} before the Cross-Rift.\n\n"
            + RT.Muted(
                "\"From the severance of thought, all is void. I sever all karma; my name is Acheron.\""
            );
    }
}
