using System;
using System.Globalization;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.UI;

internal readonly record struct AcheronCharmDef(
    string Key,
    int Slot,
    string Title,
    string ShortTitle,
    string Subtitle,
    string Lore
);

internal static partial class AcheronCharmsCatalog
{
    public static readonly string[] SlotNames = { "Soul", "Tide", "Ruin" };
    public static readonly string[] SlotRoman = { "I", "II", "III" };
    public static readonly string[] SlotSubtitles =
    {
        "Mobility, Tempo & Survival",
        "Debuffs, Control & Sustain",
        "Ultimate Burst & Execution",
    };

    public static readonly AcheronCharmDef[] AllCharms =
    {
        // Slot 0: Soul Inscriptions (6)
        new(
            "RedOni",
            0,
            "Mark of the Red Oni",
            "Red Oni",
            "Soul Inscription · Opening Surge & Boss Milestones",
            "\"A crimson shadow lingers by the guard; through endless kalpas, its edge dulls not.\""
        ),
        new(
            "NamelessDecoy",
            0,
            "Echo of the Nameless Decoy",
            "Nameless Decoy",
            "Soul Inscription · Clone Volley Echo",
            "\"Shadows mirror the living; when the body departs, the steel still slashes.\""
        ),
        new(
            "FleetingStep",
            0,
            "Fleeting Petal Step",
            "Fleeting Step",
            "Soul Inscription · Evasion & Projectile Stasis",
            "\"Steps like falling cherry blossoms; between blade and void, neither is touched.\""
        ),
        new(
            "MirageWeft",
            0,
            "Mirage Weft",
            "Mirage Weft",
            "Soul Inscription · Rapid Step & Cutting Threads",
            "\"A thousand threads of destiny; sever them all, and only emptiness remains.\""
        ),
        new(
            "Rainleaf",
            0,
            "Rainleaf Phasing",
            "Rainleaf",
            "Soul Inscription · Low-HP & Fatal Void Phasing",
            "\"Like rain to water, leaves tremble in the deluge; life and demise in a breath.\""
        ),
        new(
            "StillWater",
            0,
            "Still Water Basin",
            "Still Water",
            "Soul Inscription · Disciplined Duelist Focus",
            "\"Quiet water mirrors the blade; an unrippled mind perceives the void.\""
        ),
        // Slot 1: Tide Inscriptions (6)
        new(
            "AbyssGrip",
            1,
            "Grip of the Abyss",
            "Abyss Grip",
            "Tide Inscription · Debuff Vulnerability",
            "\"Gaze into the abyss; all mortal suffering rings in the broken blade.\""
        ),
        new(
            "BloodLotus",
            1,
            "Blood Lotus Transmission",
            "Blood Lotus",
            "Tide Inscription · Multi-Target Knot Bloom",
            "\"Those who perish across the river leave grudges blooming like lotuses.\""
        ),
        new(
            "ShadowMarionette",
            1,
            "Shadow Marionette Tethers",
            "Marionette",
            "Tide Inscription · Crowd Control & Tether Share",
            "\"Ethereal puppets bound by red string; one wound bleeds in three flesh.\""
        ),
        new(
            "WitheredRiver",
            1,
            "Scourge of the Withered River",
            "Withered River",
            "Tide Inscription · Debuff Attrition & DR Bypass",
            "\"The waters of Lethe dry to ash; poison seeps into the bones of gods.\""
        ),
        new(
            "ShadowCrucible",
            1,
            "Shadow Crucible",
            "Shadow Crucible",
            "Tide Inscription · DoT Furnace & Cycle Detonation",
            "\"Within the shadow crucible, all agony burns swifter into the void.\""
        ),
        new(
            "DepartedSiphon",
            1,
            "Siphon of the Departed",
            "Departed Siphon",
            "Tide Inscription · Knot Detonation Lifesteal",
            "\"Life blossoms from demise; drink of the red dew that falls upon the blade.\""
        ),
        // Slot 2: Ruin Inscriptions (6)
        new(
            "ThunderCore",
            2,
            "Thunder Core",
            "Thunder Core",
            "Ruin Inscription · Post-Ult Buff & 9 Thunderbolts",
            "\"Thunder enters the marrow, cleaving the endless night from nothingness.\""
        ),
        new(
            "KarmaSever",
            2,
            "Severance of Karma",
            "Karma Sever",
            "Ruin Inscription · Defense & Boss DR Bypass",
            "\"One slash severs all karma; on the road to the underworld, there is no return.\""
        ),
        new(
            "VoidHorizon",
            2,
            "Rift of the Void Horizon",
            "Void Horizon",
            "Ruin Inscription · Dimensional Void Portals",
            "\"Space cracks like paper; the void bleeds into the waking world.\""
        ),
        new(
            "BladesongRain",
            2,
            "Bladesong of the Endless Rain",
            "Bladesong Rain",
            "Ruin Inscription · Rapid Cleave & Blossom Needles",
            "\"Rain falls without end; each needle of blood finds its mark in the dark.\""
        ),
        new(
            "SynchronizedExecution",
            2,
            "Synchronized Execution",
            "Sync Execution",
            "Ruin Inscription · Clones Awaken in Time-Freeze",
            "\"A thousand shadows rise together, drowning the sky in a single flash.\""
        ),
        new(
            "EmancipatorWill",
            2,
            "Emancipator's Severed Will",
            "Severed Will",
            "Ruin Inscription · Knot Refund & Post-Ult Crit",
            "\"The Emancipator walks alone; from endless ruin, power surges anew.\""
        ),
    };

    public static int ToPercent(float ratio) => (int)MathF.Round(ratio * 100f);

    public static string FormatSeconds(int ticks)
    {
        float seconds = ticks / 60f;
        if (ticks % 60 == 0)
            return ((int)seconds).ToString(CultureInfo.InvariantCulture);
        if (ticks % 6 == 0)
            return seconds.ToString("0.#", CultureInfo.InvariantCulture);
        return seconds.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string FormatUpdatesSeconds(int updates) =>
        (updates / 120f).ToString("0.##", CultureInfo.InvariantCulture);

    public static string FormatTiles(float pixels) =>
        (pixels / 16f).ToString("0.##", CultureInfo.InvariantCulture);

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
}
