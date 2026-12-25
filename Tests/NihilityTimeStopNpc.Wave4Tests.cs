using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public sealed partial class NihilityTimeStopNpc
{
    internal static void RunWave4ResetTests()
    {
        var global = new NihilityTimeStopNpc();
        var npc = new NPC { position = new Vector2(123f, 456f), velocity = new Vector2(5f, 0f) };
        global.Hold(npc, compensateUpdateTick: false);
        if (!global.IsSuspended)
            throw new InvalidOperationException("Hold did not activate snapshot.");
        global.SetDefaults(npc);
        if (global.IsSuspended)
            throw new InvalidOperationException("SetDefaults did not clear snapshot.");
        global.Hold(npc, compensateUpdateTick: false);
        global.OnKill(npc);
        if (global.IsSuspended)
            throw new InvalidOperationException("OnKill did not clear snapshot.");
    }
}
