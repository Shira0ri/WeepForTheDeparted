using System;
using Terraria;

namespace WeepForTheDeparted.Common.Networking;

internal static class WeepNpcGeneration
{
    private static Func<NPC, uint>? resolver;

    internal static void SetResolver(Func<NPC, uint>? fn) => resolver = fn;

    internal static uint Get(NPC? npc) => npc != null ? resolver?.Invoke(npc) ?? 0u : 0u;

    internal static uint Get(int slot) =>
        (uint)slot < (uint)Main.maxNPCs
        && Main.npc is { } npcs
        && (uint)slot < (uint)npcs.Length
        && npcs[slot] is { } npc
            ? Get(npc)
            : 0u;
}
