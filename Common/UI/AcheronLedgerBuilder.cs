using System;
using System.Collections.Generic;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Items.Weapons;
using RT = ChrysosLib.UI.ChrysosLedgerRichText;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronLedgerBuilder
{
    private static Item _previewWeapon;

    public static void Unload() => _previewWeapon = null;

    public static ChrysosLedgerDescriptor BuildDescriptor(Func<Texture2D> getEmblemTexture)
    {
        return new ChrysosLedgerDescriptor
        {
            HeirKey = NihilityProgression.AcheronHeirKey,
            DisplayName = "Acheron",
            Epithet = "Self-Annihilator · Emanator of Nihility",
            RoleTag = "Nihility · True Melee",
            WeaponItemType = ModContent.ItemType<Naught>(),
            Palette = new ChrysosLedgerPalette(
                NihilityLedgerTheme.AcheronScarlet,
                NihilityLedgerTheme.NihilityViolet,
                NihilityLedgerTheme.DarkShadow),
            WeaponAcquisitionText = "10 Iron/Lead Bar + 5 Fallen Star + 15 Wood @ Anvil",
            GetEmblemTexture = getEmblemTexture,
            CustomStats = BuildCustomStats(),
            LightCone = null,
            Traces = BuildTraces(),
            Eidolons = BuildEidolons(),
            CustomTab = AcheronCharmsTab.CreateTab()
        };
    }

    private static Item GetDisplayNaughtItem(Player player)
    {
        int naughtType = ModContent.ItemType<Naught>();
        if (player != null && player.active)
        {
            if (player.HeldItem != null && player.HeldItem.type == naughtType)
                return player.HeldItem;

            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item item = player.inventory[i];
                if (item != null && !item.IsAir && item.type == naughtType)
                    return item;
            }
        }

        if (_previewWeapon == null || _previewWeapon.type != naughtType)
        {
            _previewWeapon = new Item();
            _previewWeapon.SetDefaults(naughtType);
        }

        return _previewWeapon;
    }

    private static IReadOnlyList<ChrysosLedgerStatLine> BuildCustomStats()
    {
        return new ChrysosLedgerStatLine[]
        {
            new()
            {
                Label = "Scaled Base Damage",
                GetValue = static _ => $"{NihilityProgression.GetScaledBaseDamage()}",
                AccentColor = NihilityLedgerTheme.LacquerGold
            },
            new()
            {
                Label = "Live Naught Damage",
                GetValue = static p => $"{p.GetWeaponDamage(GetDisplayNaughtItem(p))}",
                AccentColor = Color.White
            },
            new()
            {
                Label = "True Melee Crit Chance",
                GetValue = static p => $"{p.GetWeaponCrit(GetDisplayNaughtItem(p))}% (+{NihilityProgression.GetScaledBonusCrit()}% Stage)",
                AccentColor = new Color(124, 232, 255)
            },
            new()
            {
                Label = "Slashed Dream",
                GetValue = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    return $"{mp.SlashedDream} / {NaughtPlayer.MaxSlashedDream}";
                },
                AccentColor = NihilityLedgerTheme.AcheronScarlet
            },
            new()
            {
                Label = "Overflow Dream Cap",
                GetValue = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    return $"{mp.OverflowDream} / {mp.CurrentMaxOverflowDream}";
                },
                AccentColor = NihilityLedgerTheme.VioletGlow
            },
            new()
            {
                Label = "Balance Profile",
                GetValue = static _ => WeepCompatibility.IsCalamityBalanceActive ? "Calamity" : "Vanilla",
                AccentColor = new Color(180, 210, 255)
            },
            new()
            {
                Label = "Active Inscriptions",
                GetValue = static p => AcheronChrysosRegistration.FormatEquippedSummary(p.GetModPlayer<NaughtPlayer>()),
                AccentColor = new Color(255, 196, 150)
            }
        };
    }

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
                GetKeybindOrCost = static () => $"RMB · {WeepBalance.Active.DashCooldownTicks / 60f:0.0}s Base CD",
                RelatedEidolons = new[] { "E5", "E6" },
                GetDescription = static _ =>
                {
                    NaughtBalanceProfile b = WeepBalance.Active;
                    int cyclePct = AcheronCharmsCatalog.ToPercent(b.CycleSlashDamageMult);
                    int e5Pct = AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult);
                    return
                        $"Blink forward ({RT.Num($"{b.DashMinDistPx / 16f:0.0}-{b.DashMaxDistPx / 16f:0.0} tiles")}) with brief invulnerability, leaving a {RT.Num("9s")} decoy {RT.Keyword("Shadow Clone")} at your origin (up to {RT.Num(b.BasekitMaxClones.ToString())} active).\n\n" +
                        $"When a clone expires, it executes a {RT.Num("4")}-slash {RT.Keyword("Cycle Volley")} dealing {RT.Num($"{cyclePct}%")} True Melee DMG ({RT.Num($"{e5Pct}%")} at E5) and granting {RT.Num("+1 Slashed Dream")} & {RT.Num("+1 Crimson Knot")}.";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    int clones = AcheronChrysosRegistration.CountActiveClones(p);
                    string cd = mp.DashCooldown > 0 ? $"CD {mp.DashCooldown / 60f:0.0}s" : "Ready";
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
                        $"Requires {RT.Num("9")} {RT.Keyword("Slashed Dream")} and an active {RT.Keyword("Nihility Domain")} ([{domKey}]). Press [{ultKey}] to freeze time and unleash 3 {RT.Keyword("Rainblade")} strikes followed by {RT.Keyword("Stygian Resurge")}.\n\n" +
                        $"Rainblade: {RT.Num($"{b.RainbladeBaseMult:0.00}x")} (+{RT.Num($"{b.RainbladeKnotMult:0.00}x")}/knot). " +
                        $"Stygian Resurge: {RT.Num($"{b.ResurgeBaseMult:0.00}x")} (+{RT.Num($"{b.ResurgeKnotMult:0.00}x")}/knot), detonating all Crimson Knots and refunding {RT.Keyword("Overflow Dream")}.";
                },
                GetLiveStatus = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    if (mp.UltimateRecastCooldown > 0)
                        return $"Recast Cooldown: {mp.UltimateRecastCooldown / 60f:0.0}s";
                    if (mp.SlashedDream >= NaughtPlayer.MaxSlashedDream)
                        return AcheronChrysosRegistration.IsDomainActiveFor(p) ? "Ready to Cast" : "Primed (Activate Domain)";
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
                    return $"[{key}] · Toggle Horizon Field";
                },
                RelatedEidolons = new[] { "E4" },
                GetDescription = static _ =>
                {
                    string domKey = RT.ResolveKeybind(ChrysosKeybindSystem.SkillKeybind, "C");
                    return
                        $"Press [{domKey}] while {RT.Keyword("Naught")} is active to unfurl or collapse the {RT.Keyword("Nihility Domain")}, eclipsing the sky in crimson-black void.\n\n" +
                        $"Unlocks casting {RT.Keyword("Slashed Dream Cries in Red")} while active and empowers Ultimate strikes against enemies inside the horizon with {RT.Keyword("E4 (Shrine in Flame)")}.";
                },
                GetLiveStatus = static p => AcheronChrysosRegistration.IsDomainActiveFor(p) ? "Domain Active" : "Domain Inactive"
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
                        $"{RT.Keyword("Overflow Dream")} cap raised to {RT.Num("5")}; Clone Cycle slashes deal {RT.Num($"{AcheronCharmsCatalog.ToPercent(b.E5CycleSlashDamageMult)}%")} damage.\n\n" +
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
                        $"Odachi combos, Clone Cycle slashes, and EX waves inherit {RT.Keyword("Ultimate")} status (full E4 {RT.Num("+8%")}, {RT.Num($"{scalePct}%")} Severance scaling: {RT.Num($"{bypassPct:0.#}%")} DR bypass / defense pierce). Base Clone Cycle volley gains {RT.Num("+1 slash")}.\n\n" +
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
