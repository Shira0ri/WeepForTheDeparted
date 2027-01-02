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

internal enum WeepPacketType : byte
{
    LoadoutRequest = 1,
    ActionInput = 2,
    PlayerState = 3,
    DomainState = 4,
    UltimateState = 5,
    FleetingStepState = 7,
    FleetingProjectileState = 8,
    DismemberCut = 9,
    PresentationCue = 10,
    PlayerVitals = 11,
    AlliedDebuff = 13,
    DismemberRailBand = 14,
    PassingShoreAnomalySync = 15,
    PassingShoreRiteAction = 16,
}

internal static class WeepProjectileGeneration
{
    private static Func<Projectile, uint>? resolver;

    internal static void SetResolver(Func<Projectile, uint>? fn) => resolver = fn;

    internal static uint Get(Projectile? projectile) =>
        projectile != null ? resolver?.Invoke(projectile) ?? 0u : 0u;
}
