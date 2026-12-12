using System;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private static void VerifyMissingOwnerSwingRetirement(Projectile projectile)
    {
        var swing = (NaughtHeldSwing)new NaughtHeldSwing().NewInstance(projectile);
        foreach (bool dedicated in new[] { true, false })
        {
            Main.dedServ = dedicated;
            swing.ActiveSlashes.Add(new NaughtHeldSwing.ActiveSlash());
            swing.OnKill(0);
            if (swing.ActiveSlashes.Count != 0)
                throw new InvalidOperationException(
                    "Missing-caster held swing retained active slashes."
                );
        }
    }

    internal static void RunMissingOwnerRetirementTests()
    {
        int mode = Main.netMode;
        bool server = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = true;
            var projectile = new Projectile { owner = Main.maxPlayers };
            var ultimate = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(projectile);
            if (ultimate.Owner != null)
                throw new InvalidOperationException("Retirement admitted a dummy caster.");
            ultimate.hasPendingPreemptiveStrike = true;
            ultimate.hasPendingStrike = true;
            ultimate.preemptiveHitDone = true;
            ultimate.Afterimages.Add(default);
            ultimate.BladeGhosts.Add(default);
            ultimate.WaterRipples.Add(default);
            ultimate.OnKill(0);
            if (
                ultimate.hasPendingPreemptiveStrike
                || ultimate.hasPendingStrike
                || ultimate.preemptiveHitDone
                || ultimate.Afterimages.Count != 0
                || ultimate.BladeGhosts.Count != 0
                || ultimate.WaterRipples.Count != 0
            )
                throw new InvalidOperationException(
                    "Missing-caster retirement skipped owned cleanup."
                );
            ultimate.OnKill(0);
            VerifyMissingOwnerSwingRetirement(projectile);
        }
        finally
        {
            Main.netMode = mode;
            Main.dedServ = server;
        }
    }
}
