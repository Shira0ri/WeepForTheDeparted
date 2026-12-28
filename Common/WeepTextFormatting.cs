using System;
using System.Globalization;
using ChrysosLib.UI;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common;

internal static class WeepTextFormatting
{
    internal static int ToPercent(float ratio) => (int)MathF.Round(ratio * 100f);

    internal static string FormatSeconds(int ticks)
    {
        float seconds = ticks / 60f;
        if (ticks % 60 == 0)
            return ((int)seconds).ToString(CultureInfo.InvariantCulture);
        if (ticks % 6 == 0)
            return seconds.ToString("0.#", CultureInfo.InvariantCulture);
        return seconds.ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal static string FormatUpdatesSeconds(int updates) =>
        (updates / 120f).ToString("0.##", CultureInfo.InvariantCulture);

    internal static string FormatTiles(float pixels) =>
        (pixels / 16f).ToString("0.##", CultureInfo.InvariantCulture);

    internal static string ResolveKey(ModKeybind? keybind, string fallback) =>
        keybind != null ? ChrysosUiText.ResolveKeybind(keybind, fallback) : fallback;

    internal static string? ResolveOptionalKey(ModKeybind? keybind)
    {
        if (keybind == null)
            return null;
        string resolved = ChrysosUiText.ResolveKeybind(keybind, string.Empty);
        return
            string.IsNullOrEmpty(resolved)
            || string.Equals(resolved, "None", StringComparison.OrdinalIgnoreCase)
            ? null
            : resolved;
    }
}
