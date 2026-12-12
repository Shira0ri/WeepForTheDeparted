using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Networking;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct WeepNpcRef(ushort Slot, uint Generation)
{
    internal static WeepNpcRef Of(int slot) =>
        (uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true } npc
            ? new((ushort)slot, npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration)
            : new(ushort.MaxValue, 0);

    internal NPC? Resolve() =>
        Slot < Main.maxNPCs
        && Main.npc[Slot] is { active: true, life: > 0 } npc
        && Generation != 0
        && npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == Generation
            ? npc
            : null;

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
    }

    internal static WeepNpcRef Read(BinaryReader reader) =>
        new(reader.ReadUInt16(), reader.ReadUInt32());
}
