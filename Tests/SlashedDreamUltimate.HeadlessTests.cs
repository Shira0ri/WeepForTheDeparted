using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunCastIsolationTests()
    {
        int mode = Main.netMode;
        bool dedicated = Main.dedServ;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.dedServ = false;
            var ultimate = (SlashedDreamUltimate)
                new SlashedDreamUltimate().NewInstance(new Projectile { owner = Main.maxPlayers });
            ultimate.CastId = 11;
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 11 });
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 12 });
            NihilityDismember.Actors.Add(new SeveredActor { Slot = 1, CastId = 0 });
            ultimate.OnKill(0);
            if (
                NihilityDismember.Actors.Count != 2
                || NihilityDismember.Actors.Exists(actor => actor.CastId == 11)
                || !NihilityDismember.Actors.Exists(actor => actor.CastId == 12)
                || !NihilityDismember.Actors.Exists(actor => actor.CastId == 0)
            )
                throw new InvalidOperationException(
                    "Ultimate cleanup affected another cast or mini-cut."
                );
        }
        finally
        {
            NihilityDismember.SnapBackAll();
            Main.netMode = mode;
            Main.dedServ = dedicated;
        }
    }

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
            VerifyReadyStanceAndWaterImpulses();
        }
        finally
        {
            Main.netMode = mode;
            Main.dedServ = server;
        }
    }

    private static void VerifyReadyStanceAndWaterImpulses()
    {
        var active = new UltWaterRipple3D
        {
            Center3D = new UltCoord3D(0f, WaterPlaneU, 0f),
            MaxRadius = 120f,
            Age = 4,
            MaxAge = 24,
            Opacity = 0.8f,
        };
        if (
            !UltWaterImpulse.TryPackRipple(
                active,
                new Vector2(960f, 540f),
                1,
                new Vector2(1920f, 1080f),
                Matrix.Identity,
                out Vector4 packed
            )
            || packed.Z <= 0f
            || packed.W <= 0f
        )
            throw new InvalidOperationException("Active water ripple failed to pack.");

        var expired = active with { Age = active.MaxAge };
        if (
            UltWaterImpulse.TryPackRipple(
                expired,
                new Vector2(960f, 540f),
                1,
                new Vector2(1920f, 1080f),
                Matrix.Identity,
                out _
            )
        )
            throw new InvalidOperationException("Expired water ripple should not pack.");

        var projectile = new Projectile { active = true, owner = Main.maxPlayers };
        var ultimate = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(projectile);
        for (int i = 0; i < 30; i++)
            ultimate.UpdateIdleZanshinStance(UltCoord3D.Zero);
        if (ultimate.WaterRipples.Count != 0)
            throw new InvalidOperationException(
                "Ready stance should not spawn repeating water ripples."
            );
    }
}
