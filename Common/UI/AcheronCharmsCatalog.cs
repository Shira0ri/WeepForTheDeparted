using System;
using System.Globalization;
using Terraria.Localization;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsCatalog
{
    internal const string InscriptionPrefix = "Mods.WeepForTheDeparted.NihilityInscriptions.";

    public static string GetSlotName(int slot) =>
        Language.GetTextValue($"{InscriptionPrefix}Slots.{slot}.Name");

    public static string GetSlotRoman(int slot) =>
        Language.GetTextValue($"{InscriptionPrefix}Slots.{slot}.Numeral");

    public static string GetSlotSubtitle(int slot) =>
        Language.GetTextValue($"{InscriptionPrefix}Slots.{slot}.Subtitle");

    public static readonly AcheronCharmDef[] AllCharms =
    {
        // Slot 0: Soul Inscriptions (6)
        new("RedOni", 0),
        new("NamelessDecoy", 0),
        new("FleetingStep", 0),
        new("MirageWeft", 0),
        new("Rainleaf", 0),
        new("StillWater", 0),
        // Slot 1: Tide Inscriptions (6)
        new("AbyssGrip", 1),
        new("BloodLotus", 1),
        new("ShadowMarionette", 1),
        new("WitheredRiver", 1),
        new("ShadowCrucible", 1),
        new("DepartedSiphon", 1),
        // Slot 2: Ruin Inscriptions (6)
        new("ThunderCore", 2),
        new("KarmaSever", 2),
        new("VoidHorizon", 2),
        new("BladesongRain", 2),
        new("SynchronizedExecution", 2),
        new("EmancipatorWill", 2),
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
