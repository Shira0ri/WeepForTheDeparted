using Terraria.Localization;

namespace WeepForTheDeparted.Common.UI;

internal readonly record struct AcheronCharmDef(string Key, int Slot)
{
    public string Title =>
        Language.GetTextValue($"{AcheronCharmsCatalog.InscriptionPrefix}{Key}.Title");

    public string ShortTitle =>
        Language.GetTextValue($"{AcheronCharmsCatalog.InscriptionPrefix}{Key}.ShortTitle");

    public string Subtitle =>
        Language.GetTextValue($"{AcheronCharmsCatalog.InscriptionPrefix}{Key}.CategoryTag");

    public string Lore =>
        Language.GetTextValue($"{AcheronCharmsCatalog.InscriptionPrefix}{Key}.Flavor");
}
