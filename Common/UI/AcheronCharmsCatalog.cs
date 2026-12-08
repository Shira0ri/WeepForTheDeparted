using System;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.UI;

internal readonly record struct AcheronCharmDef(
    string Key,
    int Slot,
    string Title,
    string ShortTitle,
    string Subtitle,
    string Lore);

internal static class AcheronCharmsCatalog
{
    public static readonly string[] SlotNames = { "Soul", "Tide", "Ruin" };
    public static readonly string[] SlotRoman = { "I", "II", "III" };
    public static readonly string[] SlotSubtitles =
    {
        "Mobility, Tempo & Survival",
        "Debuffs, Control & Sustain",
        "Ultimate Burst & Execution"
    };

    public static readonly AcheronCharmDef[] AllCharms =
    {
        // Slot 0: Soul Inscriptions (6)
        new("RedOni", 0, "Mark of the Red Oni", "Red Oni",
            "Soul Inscription · Opening Surge & Boss Milestones",
            "\"A crimson shadow lingers by the guard; through endless kalpas, its edge dulls not.\""),
        new("NamelessDecoy", 0, "Echo of the Nameless Decoy", "Nameless Decoy",
            "Soul Inscription · Clone Volley Echo",
            "\"Shadows mirror the living; when the body departs, the steel still slashes.\""),
        new("FleetingStep", 0, "Fleeting Petal Step", "Fleeting Step",
            "Soul Inscription · Evasion & Projectile Stasis",
            "\"Steps like falling cherry blossoms; between blade and void, neither is touched.\""),
        new("MirageWeft", 0, "Mirage Weft", "Mirage Weft",
            "Soul Inscription · Rapid Step & Cutting Threads",
            "\"A thousand threads of destiny; sever them all, and only emptiness remains.\""),
        new("Rainleaf", 0, "Rainleaf Phasing", "Rainleaf",
            "Soul Inscription · Low-HP & Fatal Void Phasing",
            "\"Like rain to water, leaves tremble in the deluge; life and demise in a breath.\""),
        new("StillWater", 0, "Still Water Basin", "Still Water",
            "Soul Inscription · Disciplined Duelist Focus",
            "\"Quiet water mirrors the blade; an unrippled mind perceives the void.\""),

        // Slot 1: Tide Inscriptions (6)
        new("AbyssGrip", 1, "Grip of the Abyss", "Abyss Grip",
            "Tide Inscription · Debuff Vulnerability",
            "\"Gaze into the abyss; all mortal suffering rings in the broken blade.\""),
        new("BloodLotus", 1, "Blood Lotus Transmission", "Blood Lotus",
            "Tide Inscription · Multi-Target Knot Bloom",
            "\"Those who perish across the river leave grudges blooming like lotuses.\""),
        new("ShadowMarionette", 1, "Shadow Marionette Tethers", "Marionette",
            "Tide Inscription · Crowd Control & Tether Share",
            "\"Ethereal puppets bound by red string; one wound bleeds in three flesh.\""),
        new("WitheredRiver", 1, "Scourge of the Withered River", "Withered River",
            "Tide Inscription · Debuff Attrition & DR Bypass",
            "\"The waters of Lethe dry to ash; poison seeps into the bones of gods.\""),
        new("ShadowCrucible", 1, "Shadow Crucible", "Shadow Crucible",
            "Tide Inscription · DoT Furnace & Cycle Detonation",
            "\"Within the shadow crucible, all agony burns swifter into the void.\""),
        new("DepartedSiphon", 1, "Siphon of the Departed", "Departed Siphon",
            "Tide Inscription · Knot Detonation Lifesteal",
            "\"Life blossoms from demise; drink of the red dew that falls upon the blade.\""),

        // Slot 2: Ruin Inscriptions (6)
        new("ThunderCore", 2, "Thunder Core", "Thunder Core",
            "Ruin Inscription · Post-Ult Buff & 9 Thunderbolts",
            "\"Thunder enters the marrow, cleaving the endless night from nothingness.\""),
        new("KarmaSever", 2, "Severance of Karma", "Karma Sever",
            "Ruin Inscription · Defense & Boss DR Bypass",
            "\"One slash severs all karma; on the road to the underworld, there is no return.\""),
        new("VoidHorizon", 2, "Rift of the Void Horizon", "Void Horizon",
            "Ruin Inscription · Dimensional Void Portals",
            "\"Space cracks like paper; the void bleeds into the waking world.\""),
        new("BladesongRain", 2, "Bladesong of the Endless Rain", "Bladesong Rain",
            "Ruin Inscription · Rapid Cleave & Blossom Needles",
            "\"Rain falls without end; each needle of blood finds its mark in the dark.\""),
        new("SynchronizedExecution", 2, "Synchronized Execution", "Sync Execution",
            "Ruin Inscription · Clones Awaken in Time-Freeze",
            "\"A thousand shadows rise together, drowning the sky in a single flash.\""),
        new("EmancipatorWill", 2, "Emancipator's Severed Will", "Severed Will",
            "Ruin Inscription · Knot Refund & Post-Ult Crit",
            "\"The Emancipator walks alone; from endless ruin, power surges anew.\"")
    };

    public static int ToPercent(float ratio) => (int)MathF.Round(ratio * 100f);

    public static string FormatSeconds(int ticks)
    {
        float seconds = ticks / 60f;
        if (ticks % 60 == 0)
            return ((int)seconds).ToString();
        if (ticks % 6 == 0)
            return seconds.ToString("0.#");
        return seconds.ToString("0.##");
    }

    public static string FormatUpdatesSeconds(int updates) => (updates / 120f).ToString("0.##");

    public static string FormatTiles(float pixels) => (pixels / 16f).ToString("0.##");

    public static bool TryFind(string key, out AcheronCharmDef def)
    {
        if (!string.IsNullOrEmpty(key))
        {
            for (int i = 0; i < AllCharms.Length; i++)
            {
                if (string.Equals(AllCharms[i].Key, key, StringComparison.Ordinal))
                {
                    def = AllCharms[i];
                    return true;
                }
            }
        }

        def = default;
        return false;
    }

    public static string GetShortTitle(string key) =>
        TryFind(key, out AcheronCharmDef def) ? def.ShortTitle : key;

    public static string GetDescription(string key)
    {
        NaughtBalanceProfile p = WeepBalance.Active;
        bool calamityActive = WeepCompatibility.IsCalamityBalanceActive;

        return GetSoulDescription(key, p)
            ?? GetTideDescription(key, p, calamityActive)
            ?? GetRuinDescription(key, p)
            ?? string.Empty;
    }

    private static string GetSoulDescription(string key, NaughtBalanceProfile p)
    {
        switch (key)
        {
            case "RedOni":
                return $"Begin each boss encounter with at least {p.RedOniOpenerFloor} Slashed Dream & {p.RedOniOpenerFloor} Crimson Knots on the strongest foe (once per encounter).\n" +
                    $"Gain +{p.RedOniMilestoneDream} Slashed Dream each time a boss crosses 75%, 50%, and 25% HP.";

            case "NamelessDecoy":
                return $"Each expiring shadow clone adds +1 extra converging cut before the Cross-Rift (up to +{p.NamelessDecoyBonusSlashCap} bonus, {ToPercent(p.CycleSlashDamageMult)}% True Melee DMG each) and grants +1 bonus Crimson Knot per cycle.";

            case "FleetingStep":
            {
                int cdReducePct = ToPercent(1f - p.FleetingStepDashCdMult);
                float cdSec = p.DashCooldownTicks * p.FleetingStepDashCdMult / 60f;
                string freezeSec = FormatSeconds(p.FleetingStepSlowTicks);
                string icdSec = FormatSeconds(p.FleetingStepCooldownTicks);
                return $"Flash Step cooldown reduced by {cdReducePct}% ({cdSec:0.##}s). Dashing through enemies restores 1 Slashed Dream and freezes hostile projectiles for {freezeSec}s ({icdSec}s cd). Frozen projectiles drop harmlessly on expiry.";
            }

            case "MirageWeft":
            {
                int cdReducePct = ToPercent(1f - p.MirageWeftDashCdMult);
                float cdSec = p.DashCooldownTicks * p.MirageWeftDashCdMult / 60f;
                int threadDmgPct = ToPercent(p.MirageWeftDamageMult);
                string hitCdSec = FormatSeconds(p.MirageWeftHitCooldownTicks);
                return $"Flash Step cooldown reduced by {cdReducePct}% ({cdSec:0.##}s). Active clones link in a chain to you via cutting threads dealing {threadDmgPct}% True Melee damage every {hitCdSec}s. Thread debuffs can grant 1 Dream and 1 Knot every {FormatSeconds(NaughtPlayer.SelfDebuffCooldownTicks)}s.";
            }

            case "Rainleaf":
            {
                string lethalClause = p.RainleafLethalHpRatio > 0f
                    ? $"surviving lethal hits at {ToPercent(p.RainleafLethalHpRatio)}% max HP"
                    : "surviving lethal hits at 1 HP";
                string invulnSec = FormatSeconds(p.RainleafInvulnTicks);
                int speedPct = ToPercent(p.RainleafSpeedMult - 1f);
                string cdSec = FormatSeconds(p.RainleafCooldownTicks);
                return $"Dropping below 25% HP or {lethalClause} triggers {invulnSec}s Void Phasing (invulnerable, +{speedPct}% speed) and grants +{p.RainleafDreamGrant} Slashed Dream ({cdSec}s cooldown).";
            }

            case "StillWater":
                return $"Keeping Naught active without taking damage for 15s grants [Still Water]:\n" +
                    $"+{(int)MathF.Round(p.StillWaterCritChance)}% True Melee Crit Chance and +{ToPercent(p.StillWaterCritDamage)}% Crit Damage.";

            default:
                return null;
        }
    }

    private static string GetTideDescription(string key, NaughtBalanceProfile p, bool calamityActive)
    {
        switch (key)
        {
            case "AbyssGrip":
            {
                int perPct = ToPercent(p.AbyssGripPerDebuff);
                int maxPct = perPct * p.AbyssGripMaxDebuffs;
                string activeLabel = calamityActive ? "Calamity" : "Vanilla";
                return $"Naught hits inflict [Grip of the Abyss]: each unique debuff increases damage received by +{perPct}% (up to +{maxPct}%, {p.AbyssGripMaxDebuffs} max, under the shared 35% Chrysos Vulnerability cap).\n" +
                    $"[Active: {activeLabel} · Counts across all active boss segments]";
            }

            case "BloodLotus":
                return $"Upon target death, Crimson Knots transfer to 2 enemies (<9 stacks preferred) and erupt in a {FormatTiles(p.BloodLotusMaxRadiusPx)}-tile Blood Lotus Shockwave ({ToPercent(p.BloodLotusBaseMult)}% + {ToPercent(p.BloodLotusKnotMult)}%/knot True Melee DMG, {FormatSeconds(p.BloodLotusGlobalHitCooldownTicks)}s global hit CD).";

            case "ShadowMarionette":
                return $"Clones last indefinitely (max 4, 15s pulse) and tether up to 3 enemies, slowing non-bosses and sharing debuffs & {ToPercent(p.MarionetteSharePerClone)}%/clone True Melee DMG (up to {ToPercent(p.MarionetteShareCap)}%; {ToPercent(p.MarionetteUltShareScale)}% on Ultimate strikes).";

            case "WitheredRiver":
            {
                int durPct = ToPercent(p.WitheredRiverBossDurationMult - 1f);
                int bypassPct = ToPercent(p.WitheredRiverDrPeel);
                return $"Newly applied allied debuffs on bosses last {durPct}% longer.\n" +
                    $"Naught hits inflict [Withered River], bypassing {bypassPct}% enemy Damage Reduction proportionally (or piercing {bypassPct}% enemy defense on 0% DR targets).";
            }

            case "ShadowCrucible":
                return $"Clones project an 18-tile aura: DoTs deal {p.CrucibleDotAmps[0]:0.##}x/{p.CrucibleDotAmps[1]:0.##}x/{p.CrucibleDotAmps[2]:0.##}x DMG (1-3 overlaps) and brand foes with [Shadow Crucible], detonating {ToPercent(p.CruciblePopRatio)}% stored DoT on cycle expiry (min {ToPercent(p.CrucibleFloorPerDebuff)}%/debuff, cap {ToPercent(p.CrucibleWeaponCapMult)}% weapon / {ToPercent(p.CrucibleBossHpCapRatio)}% boss HP).";

            case "DepartedSiphon":
            {
                float healPerKnotPct = p.SiphonHealPerKnot * 100f;
                float maxHealPct = healPerKnotPct * 9f;
                return $"Detonating Crimson Knots during Ultimate heals {healPerKnotPct:0.#}% max HP per knot (up to {maxHealPct:0.#}% per Ult) and grants +15% movement speed for 8s after Ult.";
            }

            default:
                return null;
        }
    }

    private static string GetRuinDescription(string key, NaughtBalanceProfile p)
    {
        switch (key)
        {
            case "ThunderCore":
                return $"After Ultimate ends, gain +{ToPercent(p.ThunderCoreBuffDamage)}% True Melee damage for {FormatSeconds(p.ThunderCoreBuffTicks)}s and call down 9 staggered guaranteed-crit thunderbolts every 0.3s ({ToPercent(p.ThunderCoreBoltMult)}% DMG each, max +1 Dream/Knot).";

            case "KarmaSever":
            {
                int defPenPct = ToPercent(p.KarmaSeverUltDefPen);
                int bypassPct = ToPercent(p.KarmaSeverBossDrPeel);
                int resurgePct = ToPercent(p.KarmaSeverResurgeBonusMult - 1f);
                int e6ScalePct = ToPercent(p.KarmaSeverE6Scale);
                float e6BypassPct = p.KarmaSeverBossDrPeel * p.KarmaSeverE6Scale * 100f;
                return $"All Ultimate strikes ignore {defPenPct}% enemy defense and bypass {bypassPct}% boss DR proportionally (or +{bypassPct}% defense pierce on 0% DR targets; E6 swings: {e6ScalePct}% scale / {e6BypassPct:0.#}%).\n" +
                    $"Stygian Resurge gains +{resurgePct}% bonus DMG.";
            }

            case "VoidHorizon":
            {
                string driftNote = p.VoidHorizonFallbackDriftSpeed > 0f
                    ? $" Fallback portal drifts toward bosses ({(p.VoidHorizonFallbackDriftSpeed * 60f / 16f):0.#} tiles/s)."
                    : string.Empty;
                return $"Stygian Resurge opens 9s Void Fissures ({FormatTiles(p.VoidHorizonRadiusPx)}-tile radius) on active clones (or target), pulling non-bosses and dealing {ToPercent(p.VoidHorizonDamageMult)}% True Melee DMG every 0.4s.{driftNote}";
            }

            case "BladesongRain":
                return $"Rainblades execute 35% faster. Detonated knots fan out Blood Blossom Needles ({ToPercent(p.BladesongNeedleMult)}% True Melee DMG, {FormatUpdatesSeconds(p.BladesongFlightUpdates)}s flight, max {p.BladesongMaxHitsPerNpc} hits/enemy at {FormatUpdatesSeconds(p.BladesongHitCooldownUpdates)}s CD) piercing infinitely through crowds.";

            case "SynchronizedExecution":
                return $"Clones pause expiry during Ult, mirroring Rainblades ({ToPercent(p.SyncMirrorRainbladeMult)}% DMG) and converging in a {ToPercent(p.SyncCrossSlashMult)}% crit cross-slash before fading (full DMG up to 3 clones; soft-capped at {p.SyncSoftCapClones:0.#}).";

            case "EmancipatorWill":
                return $"Refunds 1 Slashed Dream per 3 Crimson Knots detonated in Ult (up to +{p.EmancipatorMaxDreamRefund} Dream, overflows into Overflow Dream).\n" +
                    $"Grants +{(int)MathF.Round(p.EmancipatorCritBonus)}% True Melee Crit Chance for 10s after regaining control.";

            default:
                return null;
        }
    }
}
