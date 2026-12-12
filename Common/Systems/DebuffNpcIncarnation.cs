using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Systems;

public sealed class DebuffNpcIncarnation : GlobalNPC
{
    private static ulong nextGeneration;
    private Dictionary<int, DebuffMutation>? activeMutations;
    private ulong nextMutation;

    internal ulong Generation { get; private set; }
    public override bool InstancePerEntity => true;

    public override void SetDefaults(NPC entity)
    {
        Generation = ++nextGeneration;
        activeMutations = null;
        nextMutation = 0;
    }

    internal DebuffMutation RecordMutation(int type, bool newLifetime, bool track)
    {
        DebuffMutation previous = default;
        bool tracked = activeMutations?.TryGetValue(type, out previous) == true;
        if (!track && !tracked)
            return default;

        ulong sequence = ++nextMutation;
        if (newLifetime || !tracked)
        {
            previous = new DebuffMutation(sequence, 0);
            (activeMutations ??= new())[type] = previous;
        }
        return new DebuffMutation(previous.Lifetime, sequence);
    }

    internal bool CanCommit(int type, DebuffMutation mutation) =>
        activeMutations?.TryGetValue(type, out var lastCommit) == true
        && lastCommit.Lifetime == mutation.Lifetime
        && lastCommit.Sequence < mutation.Sequence;

    internal void RecordCommit(int type, DebuffMutation mutation)
    {
        if (activeMutations != null && CanCommit(type, mutation))
            activeMutations[type] = mutation;
    }
}
