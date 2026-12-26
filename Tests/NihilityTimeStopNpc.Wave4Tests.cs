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

        var projGlobal = new GlobalProjectiles.NihilityTimeStopProjectile();
        var proj = new Projectile
        {
            position = new Vector2(10f, 20f),
            velocity = new Vector2(6f, -3f),
            timeLeft = 30,
        };
        projGlobal.HoldForTest(proj);
        if (!projGlobal.IsFrozen || proj.velocity != Vector2.Zero)
            throw new InvalidOperationException("Projectile HoldForTest did not freeze velocity.");
        projGlobal.Restore(proj);
        if (projGlobal.IsFrozen || proj.velocity != new Vector2(6f, -3f))
            throw new InvalidOperationException("Projectile Restore did not recover velocity.");
        projGlobal.HoldForTest(proj);
        projGlobal.SetDefaults(proj);
        if (projGlobal.IsFrozen)
            throw new InvalidOperationException("Projectile SetDefaults did not clear snapshot.");
        projGlobal.HoldForTest(proj);
        projGlobal.OnKill(proj, 0);
        if (projGlobal.IsFrozen)
            throw new InvalidOperationException("Projectile OnKill did not clear snapshot.");
    }
}
