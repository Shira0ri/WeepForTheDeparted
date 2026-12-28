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
            naught.Dash.BeginPreview(
                sequence: 12u,
                tick: 1u,
                start: owner.position,
                end: new Vector2(300f, 200f),
                direction: Vector2.UnitX,
                preDashVelocity: owner.velocity
            );

            // Simulate predicted dash displacement & velocity overwrite before rejection arrives.
            owner.position = new Vector2(220f, 200f);
            owner.velocity = new Vector2(3f, 0f);

            Span<ushort> timers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
            timers[(int)NaughtNetSyncState.SyncTimer.DashCooldown] = 0;
            naught.ApplyReceivedTimers(timers, inputAck: 12u, dashAck: 0u);

            if (owner.position != new Vector2(100f, 200f))
                throw new InvalidOperationException(
                    "Rejected dashPreview rollback failed to restore Start position."
                );
            if (owner.velocity != new Vector2(7.5f, -4.25f))
                throw new InvalidOperationException(
                    $"Rejected dashPreview rollback did not preserve pre-dash velocity (got {owner.velocity})."
                );
            if (naught.Dash.Preview != null)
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
        naught.Input.InputSequence = 250u;
        naught.Dash.BeginPreview(
            sequence: 250u,
            tick: 10u,
            start: startPos,
            end: new Vector2(320f, 240f),
            direction: Vector2.UnitX,
            preDashVelocity: startVel
        );
        naught.RebaseInputSequenceFromAck(inputAck: 10u);
        if (owner.position != startPos || owner.velocity != startVel || naught.Dash.Preview != null)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not roll back dashPreview position/velocity."
            );

        owner.position = new Vector2(280f, 240f);
        owner.velocity = new Vector2(3f, 0f);
        naught.Dash.BeginPreview(
            sequence: 12u,
            tick: unchecked(Networking.WeepNet.Tick - 25u),
            start: startPos,
            end: new Vector2(320f, 240f),
            direction: Vector2.UnitX,
            preDashVelocity: startVel
        );
        naught.PredictDash();
        if (owner.position != startPos || owner.velocity != startVel || naught.Dash.Preview != null)
            throw new InvalidOperationException(
                "PredictDash expiry did not roll back dashPreview position/velocity."
            );
    }
}
