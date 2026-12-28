using Terraria.Localization;

namespace WeepForTheDeparted.Common.UI;

internal readonly record struct AcheronCharmDef(string Key, int Slot)
{
    internal const string InscriptionPrefix = "Mods.WeepForTheDeparted.NihilityInscriptions.";

    public string Title => Language.GetTextValue($"{InscriptionPrefix}{Key}.Title");

    public string ShortTitle => Language.GetTextValue($"{InscriptionPrefix}{Key}.ShortTitle");

    public string Subtitle => Language.GetTextValue($"{InscriptionPrefix}{Key}.CategoryTag");

    public string Lore => Language.GetTextValue($"{InscriptionPrefix}{Key}.Flavor");
}
