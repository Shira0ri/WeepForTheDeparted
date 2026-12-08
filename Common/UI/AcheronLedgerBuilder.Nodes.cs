using System;
using System.Collections.Generic;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using RT = ChrysosLib.UI.ChrysosLedgerRichText;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static IReadOnlyList<ChrysosLedgerTraceNode> BuildTraces()
    {
        return new ChrysosLedgerTraceNode[]
        {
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
                    float reachMult = p.GetModPlayer<NaughtPlayer>().GetOdachiReachMultiplier();
                    float minTiles = b.ComboBaseReachPx[0] * reachMult / 16f;
                    float maxTiles = b.ComboBaseReachPx[3] * reachMult / 16f;
                    return
                        $"Unleash a 4-beat {RT.Keyword("True Melee")} odachi flow: Horizontal Draw Cut -> Downward Cross-Slash -> Rising Reverse Sweep -> Overhead Helm Splitter.\n\n" +
                        $"Base strike damage {RT.Num(dmg.ToString())}; current blade reach spans {RT.Num($"{minTiles:0.0}-{maxTiles:0.0} tiles")}. " +
                        $"Each full combo weaves smoothly into {RT.Keyword("Flash Step")} cancels.";
                }
            },
            new()
            {
                Id = "FlashStep",
                Name = "Flash Step & Shadow Clones",
                Badge = "RMB",
                Kind = ChrysosLedgerTraceKind.Kit,
                GetKeybindOrCost = static () => $"RMB · {WeepBalance.Active.DashMaxCharges} Charges · {WeepBalance.Active.DashCooldownTicks / 60f:0.0}s CD",
                RelatedEidolons = new[] { "E5", "E6" },
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    int cyclePct = AcheronCharmsCatalog.ToPercent(b.CycleSlashDamageMult);
                    int e5Pct = AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult);
                    int d1 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[0]);
                    int d2 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[1]);
                    int d3 = AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[2]);
                    string recastWin = AcheronCharmsCatalog.FormatSeconds(b.DashRecastWindowTicks);
                    string fuseSec = AcheronCharmsCatalog.FormatSeconds(b.CloneExpiryDelayTicks);
                    string cdSec = AcheronCharmsCatalog.FormatSeconds(b.DashCooldownTicks);
                    int splashPct = AcheronCharmsCatalog.ToPercent(b.OctoboltRiftSplashRatio);
                    int fullTotalPct = AcheronCharmsCatalog.ToPercent(4f * b.CycleSlashDamageMult);
                    int e5TotalPct = AcheronCharmsCatalog.ToPercent(4f * b.E5CycleSlashDamageMult);
                    return
                        $"Blink forward ({RT.Num($"{b.DashMinDistPx / 16f:0.0}-{b.DashMaxDistPx / 16f:0.0} tiles")}) up to {RT.Num(b.DashMaxCharges.ToString())} times ({RT.Num("0.25s")} recast CD, {RT.Num($"{recastWin}s")} window, {RT.Num($"{cdSec}s")} CD from last charge).\n\n" +
                        $"Each dash slices enemies along your path ({RT.Num($"{d1}%/{d2}%/{d3}%")} True Melee DMG) and leaves a {RT.Keyword("Shadow Clone")}. " +
                        $"{RT.Num($"{fuseSec}s")} after the 3rd charge or recast expiry, clones chain {RT.Num("1/2/3")} converging cuts ({RT.Num("30%")}) into an {RT.Keyword("Octobolt Cross-Rift")} ({RT.Num("70%")} primary, {RT.Num($"{splashPct}%")} Blast AoE; {RT.Num($"{fullTotalPct}%")} total at 3 clones, {RT.Num($"{e5TotalPct}%")} at E5) and grant {RT.Num("+1 Slashed Dream")} & {RT.Num("+1 Crimson Knot")}.";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    int clones = AcheronChrysosRegistration.CountActiveClones(p);
                    string cd = mp.DashRecastWindow > 0 && mp.DashCharges > 0
                        ? $"Recast {mp.DashRecastWindow / 60f:0.0}s ({mp.DashCharges}/3)"
                        : (mp.DashCooldown > 0 && mp.DashCharges <= 0 ? $"CD {mp.DashCooldown / 60f:0.0}s" : "Ready (3/3)");
                    return $"Flash Step: {cd} · Active Clones: {clones}";
                }
            },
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
                    string selfCd = AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.SelfDebuffCooldownTicks);
                    string allyCd = AcheronCharmsCatalog.FormatSeconds(NaughtPlayer.AlliedDebuffCooldownTicks);
                    return
                        $"Inflicting debuffs while {RT.Keyword("Naught")} is active (including while stowed) harvests {RT.Keyword("Slashed Dream")} and brands enemies with {RT.Keyword("Crimson Knot")} (max {RT.Num("9")} stacks).\n\n" +
                        $"Per-debuff ICD: {RT.Num($"{selfCd}s")} self / {RT.Num($"{allyCd}s")} shared allies. Excess Slashed Dream beyond {RT.Num("9")} stores into {RT.Keyword("Overflow Dream")} (cap {RT.Num("3")}, or {RT.Num("5")} at E5).";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    return $"Slashed Dream: {mp.SlashedDream}/{NaughtPlayer.MaxSlashedDream} · Overflow: {mp.OverflowDream}/{mp.CurrentMaxOverflowDream}";
                }
            },
            new()
            {
                Id = "Ultimate",
                Name = "Slashed Dream Cries in Red",
                Badge = "ULT",
                Kind = ChrysosLedgerTraceKind.Kit,
                GetKeybindOrCost = static () =>
                {
                    string key = RT.ResolveKeybind(ChrysosKeybindSystem.UltKeybind, "V");
                    return $"[{key}] · {NaughtPlayer.MaxSlashedDream} Slashed Dream";
                },
                RelatedEidolons = new[] { "E3", "E4", "E5", "E6" },
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    string ultKey = RT.ResolveKeybind(ChrysosKeybindSystem.UltKeybind, "V");
                    string domKey = RT.ResolveKeybind(ChrysosKeybindSystem.SkillKeybind, "C");
                    return
                        $"Requires {RT.Num("9")} {RT.Keyword("Slashed Dream")}. Press [{ultKey}] anywhere to freeze time and unleash 3 {RT.Keyword("Rainblade")} strikes followed by {RT.Keyword("Stygian Resurge")}.\n\n" +
                        $"Outside [{domKey}] {RT.Keyword("Nihility Domain")}, unfolds a circular half-screen {RT.Keyword("Partial Domain")} (grants E4 inside circle, without Domain CD or Void Echo). Cast inside or during Domain closing to extend the full Domain for the Ultimate.\n\n" +
                        $"Rainblade: {RT.Num($"{b.RainbladeBaseMult:0.00}x")} (+{RT.Num($"{b.RainbladeKnotMult:0.00}x")}/knot). " +
                        $"Stygian Resurge: {RT.Num($"{b.ResurgeBaseMult:0.00}x")} (+{RT.Num($"{b.ResurgeKnotMult:0.00}x")}/knot), detonating all Crimson Knots and refunding {RT.Keyword("Overflow Dream")}.";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    if (mp.UltimateRecastCooldown > 0)
                        return $"Recast Cooldown: {mp.UltimateRecastCooldown / 60f:0.0}s";
                    if (mp.SlashedDream >= NaughtPlayer.MaxSlashedDream)
                        return AcheronChrysosRegistration.IsDomainActiveFor(p) ? "Ready (Full Domain)" : "Ready (Partial Domain)";
                    return $"Charging: {mp.SlashedDream}/{NaughtPlayer.MaxSlashedDream}";
                }
            },
            new()
            {
                Id = "Domain",
                Name = "Nihility Domain",
                Badge = "SKILL",
                Kind = ChrysosLedgerTraceKind.Kit,
                GetKeybindOrCost = static () =>
                {
                    string key = RT.ResolveKeybind(ChrysosKeybindSystem.SkillKeybind, "C");
                    return $"[{key}] · 9s Field · 18s CD";
                },
                RelatedEidolons = new[] { "E4" },
                GetDescription = static _ =>
                {
                    string domKey = RT.ResolveKeybind(ChrysosKeybindSystem.SkillKeybind, "C");
                    int echoPct = AcheronCharmsCatalog.ToPercent(WeepBalance.Active.DomainEchoRatio);
                    return
                        $"Press [{domKey}] while {RT.Keyword("Naught")} is active to unfurl {RT.Keyword("Nihility Domain")} for {RT.Num("9s")} (extended for the full duration of Ultimate; {RT.Num("18s")} CD starts once closing finishes).\n\n" +
                        $"Inflicts a unique Nihility debuff (excluded from Dream harvest) and records Naught damage inside the horizon, detonating {RT.Num($"{echoPct}%")} as {RT.Keyword("Void Echo")} True Damage when the Domain closes.";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    if (AcheronChrysosRegistration.IsDomainActiveFor(p))
                        return mp.DomainHoldTimer > 0 ? $"Active ({mp.DomainHoldTimer / 60f:0.0}s)" : "Closing";
                    return mp.DomainCooldown > 0 ? $"Cooldown ({mp.DomainCooldown / 60f:0.0}s)" : "Ready";
                }
            }
        };
    }

    private static IReadOnlyList<ChrysosLedgerEidolonNode> BuildEidolons()
    {
        return new ChrysosLedgerEidolonNode[]
        {
            new()
            {
                Index = 1,
                Title = "Silenced Sky",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(0),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(0),
                GetDescription = static _ =>
                    $"True Melee hits against debuffed enemies gain {RT.Num($"+{(int)MathF.Round(WeepBalance.Active.E1CritBonus)}%")} Crit Chance.\n\n" +
                    RT.Muted("\"Beneath the quiet canopy, the blade sings at the beginning of truth.\"")
            },
            new()
            {
                Index = 2,
                Title = "Mute Thunder",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(1),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(1),
                GetDescription = static _ =>
                    $"While wielding {RT.Keyword("Naught")} in combat (including while stowed), passively generates {RT.Num("+1 Slashed Dream")} every {RT.Num($"{AcheronCharmsCatalog.FormatSeconds(WeepBalance.Active.E2PassiveDreamIntervalTicks)}s")}.\n\n" +
                    RT.Muted("\"Silent thunder shakes the mountain; the sun sinks into stillness.\"")
            },
            new()
            {
                Index = 3,
                Title = "Frosty Strands",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(2),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(2),
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    return
                        $"{RT.Keyword("Rainblade")} base damage increased to {RT.Num($"{b.E3RainbladeBaseMult:0.00}x")} (+{RT.Num($"{b.E3RainbladeKnotMult:0.00}x")} per knot). Odachi combo reach increased by {RT.Num("+15%")}.\n\n" +
                        RT.Muted("\"Fine rain like strands, frost sealing the edge; each slash unravels space.\"");
                }
            },
            new()
            {
                Index = 4,
                Title = "Shrine in Flame",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(3),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(3),
                GetDescription = static _ =>
                    $"Enemies within {RT.Keyword("Nihility Domain")} take {RT.Num("+8%")} increased Ultimate damage.\n\n" +
                    RT.Muted("\"Flames spread through the mirror, revealing shadows destined to fade.\"")
            },
            new()
            {
                Index = 5,
                Title = "Strewn Petals",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(4),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(4),
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    return
                        $"{RT.Keyword("Stygian Resurge")} damage increased to {RT.Num($"{b.E5ResurgeBaseMult:0.00}x")} (+{RT.Num($"{b.E5ResurgeKnotMult:0.00}x")} per knot). " +
                        $"{RT.Keyword("Overflow Dream")} cap raised to {RT.Num("5")}; Clone Cycle unit scaling raised to {RT.Num($"{AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult)}%")} ({RT.Num($"{AcheronCharmsCatalog.ToPercent(4f * b.E5CycleSlashDamageMult)}%")} at 3 clones).\n\n" +
                        RT.Muted("\"The spider lily withers, petals falling like rain, leaving quietude.\"");
                }
            },
            new()
            {
                Index = 6,
                Title = "Apocalypse, the Emancipator",
                UnlockBossName = NihilityProgression.GetEidolonUnlockHint(5),
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(5),
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    int scalePct = AcheronCharmsCatalog.ToPercent(b.KarmaSeverE6Scale);
                    float bypassPct = b.KarmaSeverBossDrPeel * b.KarmaSeverE6Scale * 100f;
                    return
                        $"Odachi combos, Clone Cycle slashes, and EX waves inherit {RT.Keyword("Ultimate")} status (full E4 {RT.Num("+8%")}, {RT.Num($"{scalePct}%")} Severance scaling: {RT.Num($"{bypassPct:0.#}%")} DR bypass / defense pierce). Clone Cycle adds {RT.Num("+1 converging cut")} before the Cross-Rift.\n\n" +
                        RT.Muted("\"From the severance of thought, all is void. I sever all karma; my name is Acheron.\"");
                }
            },
            new()
            {
                Index = 7,
                Badge = "EX",
                Crest = "EX",
                Title = "Horizon's Severance",
                UnlockBossName = "Moon Lord",
                IsUnlocked = static () => NihilityProgression.IsEidolonUnlocked(6),
                GetDescription = static _ =>
                    $"Odachi combo reach increased by an additional {RT.Num("+15%")}. Every combo slash launches a {RT.Num($"{AcheronCharmsCatalog.ToPercent(WeepBalance.Active.ExWaveDamageMult)}%")} crimson spatial wave that cannot double-hit enemies struck by the blade.\n\n" +
                    RT.Muted("\"Beyond the horizon's scar, every swing parts reality itself.\"")
            }
        };
    }
}
