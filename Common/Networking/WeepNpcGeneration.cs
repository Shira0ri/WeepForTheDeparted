using System;
using Terraria;

namespace WeepForTheDeparted.Common.Networking;

internal static class WeepNpcGeneration
{
    private static readonly uint[] generations = new uint[Main.maxNPCs];

    internal static uint Get(int slot) =>
        (uint)slot < (uint)generations.Length ? generations[slot] : 0u;

    internal static uint Get(NPC? npc) => npc != null ? Get(npc.whoAmI) : 0u;

    internal static void Set(int slot, uint generation)
    {
        if ((uint)slot < (uint)generations.Length)
            generations[slot] = generation;
    }

    internal static void ClearSlot(int slot)
    {
        if ((uint)slot < (uint)generations.Length)
            generations[slot] = 0u;
    }

    internal static void ResetAll() => Array.Clear(generations);
}
