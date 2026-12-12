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
