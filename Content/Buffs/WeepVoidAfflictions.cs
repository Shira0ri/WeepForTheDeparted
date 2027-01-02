using System.Collections.Generic;

namespace WeepForTheDeparted.Content.Buffs;

internal static class WeepVoidAfflictions
{
    private static readonly HashSet<int> registeredTypes = new();

    internal static void Register(int buffType)
    {
        if (buffType > 0)
            registeredTypes.Add(buffType);
    }

    internal static bool IsVoidAffliction(int buffType) =>
        buffType > 0 && registeredTypes.Contains(buffType);

    internal static void Clear() => registeredTypes.Clear();
}
