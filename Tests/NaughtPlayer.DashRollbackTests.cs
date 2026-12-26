using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunDashRollbackVelocityTests()
    {
        int prevNetMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            var owner = new Player
            {
                position = new Vector2(100f, 200f),
                velocity = new Vector2(7.5f, -4.25f),
            };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            naught.dashPreview = (
                Sequence: 12u,
                Tick: 1u,
                Start: owner.position,
                End: new Vector2(300f, 200f),
                Direction: Vector2.UnitX,
                PreDashVelocity: owner.velocity
            );

            // Simulate predicted dash displacement & velocity overwrite before rejection arrives.
            owner.position = new Vector2(220f, 200f);
            owner.velocity = new Vector2(3f, 0f);

            Span<ushort> timers = stackalloc ushort[(int)SyncTimer.Count];
            timers[(int)SyncTimer.DashCooldown] = 0;
            naught.ApplyReceivedTimers(timers, inputAck: 12u, dashAck: 0u);

            if (owner.position != new Vector2(100f, 200f))
                throw new InvalidOperationException(
                    "Rejected dashPreview rollback failed to restore Start position."
                );
            if (owner.velocity != new Vector2(7.5f, -4.25f))
                throw new InvalidOperationException(
                    $"Rejected dashPreview rollback did not preserve pre-dash velocity (got {owner.velocity})."
                );
            if (naught.dashPreview != null)
                throw new InvalidOperationException(
                    "Rejected dashPreview rollback did not clear pending preview."
                );
        }
        finally
        {
            Main.netMode = prevNetMode;
        }
    }
}
