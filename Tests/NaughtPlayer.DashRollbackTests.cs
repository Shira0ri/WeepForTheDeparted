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

            VerifyRebaseAndExpiryRollback(owner, naught);
        }
        finally
        {
            Main.netMode = prevNetMode;
        }
    }

    private static void VerifyRebaseAndExpiryRollback(Player owner, NaughtPlayer naught)
    {
        var startPos = new Vector2(120f, 240f);
        var startVel = new Vector2(-3.5f, 2.25f);
        owner.position = new Vector2(260f, 240f);
        owner.velocity = new Vector2(3f, 0f);
        naught.inputSequence = 250u;
        naught.dashPreview = (
            Sequence: 250u,
            Tick: 10u,
            Start: startPos,
            End: new Vector2(320f, 240f),
            Direction: Vector2.UnitX,
            PreDashVelocity: startVel
        );
        naught.RebaseInputSequenceFromAck(inputAck: 10u);
        if (owner.position != startPos || owner.velocity != startVel || naught.dashPreview != null)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not roll back dashPreview position/velocity."
            );

        owner.position = new Vector2(280f, 240f);
        owner.velocity = new Vector2(3f, 0f);
        naught.dashPreview = (
            Sequence: 12u,
            Tick: unchecked(Networking.WeepNet.Tick - 25u),
            Start: startPos,
            End: new Vector2(320f, 240f),
            Direction: Vector2.UnitX,
            PreDashVelocity: startVel
        );
        naught.PredictDash();
        if (owner.position != startPos || owner.velocity != startVel || naught.dashPreview != null)
            throw new InvalidOperationException(
                "PredictDash expiry did not roll back dashPreview position/velocity."
            );
    }
}
