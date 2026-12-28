using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Networking;

internal readonly record struct WeepCueTarget
{
    private readonly bool hasNpc;
    private readonly ushort npcSlot;

    internal uint Generation { get; }
    internal Vector2 ImpactSize { get; }
    internal ushort WireNpcSlot => hasNpc ? npcSlot : ushort.MaxValue;

    private WeepCueTarget(bool hasNpc, ushort npcSlot, uint generation, Vector2 impactSize)
    {
        this.hasNpc = hasNpc;
        this.npcSlot = npcSlot;
        Generation = generation;
        ImpactSize = impactSize;
    }

    internal static WeepCueTarget None => default;

    internal static WeepCueTarget FromNpcValues(
        ushort npcSlot,
        uint generation,
        Vector2 impactSize
    ) => new(hasNpc: true, npcSlot, generation, impactSize);

    internal static WeepCueTarget FromNpc(NPC? npc, bool includeSize = false)
    {
        if (npc == null)
            return default;

        Vector2 size = includeSize ? new Vector2(npc.width, npc.height) : Vector2.Zero;
        return FromNpcValues(
            (ushort)npc.whoAmI,
            npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration,
            size
        );
    }

    internal static WeepCueTarget FromImpactSize(Vector2 impactSize) =>
        new(hasNpc: false, ushort.MaxValue, 0u, impactSize);
}
