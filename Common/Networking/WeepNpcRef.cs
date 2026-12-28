using System.IO;
using System.Runtime.InteropServices;
using Terraria;

namespace WeepForTheDeparted.Common.Networking;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct WeepNpcRef(ushort Slot, uint Generation)
{
    internal static WeepNpcRef Of(int slot) =>
        (uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true } npc
            ? new((ushort)slot, WeepNpcGeneration.Get(npc))
            : new(ushort.MaxValue, 0);

    internal NPC? Resolve() =>
        Slot < Main.maxNPCs
        && Main.npc[Slot] is { active: true, life: > 0 } npc
        && Generation != 0
        && WeepNpcGeneration.Get(npc) == Generation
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
