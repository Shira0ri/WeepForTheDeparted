using System;
using System.IO;
using ChrysosLib;
using Terraria;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunModalInputTests()
    {
        var player = new NaughtPlayer();
        AssertAdmission(player, true, 7, 3, 60, 0, 0);
        AssertAdmission(player, false, 7, 3, 60, 0, 16);
        AssertAdmission(player, false, 2, 2, 32, 0, 0);
        AssertAdmission(player, false, 0, 0, 0, 0, 0);
        AssertAdmission(player, false, 7, 3, 60, 3, 60);
        AssertAdmission(player, true, 0, 0, 48, 0, 0);
        AssertAdmission(player, false, 2, 2, 32, 2, 32);
    }

    internal static void RunRemoteInputTransitionTests()
    {
        Func<bool> forbiddenServerUiQuery = static () =>
            throw new InvalidOperationException("Remote input queried client UI.");
        ChrysosUltInput.RegisterWorldInputBlocker(forbiddenServerUiQuery);
        try
        {
            // A dead owner prevents gameplay dispatch after the real packet decoder updates state.
            var owner = new Player { dead = true };
            var player = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            ReceiveTestInput(player, 1, 3);
            CheckRemoteInput(player, 1, 3);
            ReceiveTestInput(player, 2, 3);
            CheckRemoteInput(player, 1, 3);
            ReceiveTestInput(player, 3, 2);
            CheckRemoteInput(player, 3, 2);
            ReceiveTestInput(player, 4, 0);
            CheckRemoteInput(player, 4, 0);
            ReceiveTestInput(player, 3, 3);
            CheckRemoteInput(player, 4, 0);
            ReceiveTestInput(player, 125, 3);
            CheckRemoteInput(player, 4, 0);
            ReceiveTestInput(player, 5, 3);
            CheckRemoteInput(player, 5, 3);
            VerifyRainleafRequestPacketAndGuards(owner, player);
        }
        finally
        {
            ChrysosUltInput.UnregisterWorldInputBlocker(forbiddenServerUiQuery);
        }
    }

    private static void VerifyRainleafRequestPacketAndGuards(Player owner, NaughtPlayer player)
    {
        // Bit 64 must be accepted by ReceiveInput without polluting held remoteButtons.
        ReceiveTestInput(player, 6, 64);
        CheckRemoteInput(player, 6, 0);

        owner.active = true;
        owner.dead = true;
        owner.statLifeMax2 = 500;
        owner.statLife = 10;
        if (player.HandleRainleafTriggerRequestServer())
            throw new InvalidOperationException("Dead player passed Rainleaf server guard.");

        owner.dead = false;
        owner.statLife = 500;
        if (player.HandleRainleafTriggerRequestServer())
            throw new InvalidOperationException("Full-HP player passed Rainleaf server guard.");

        owner.statLife = 1;
        player.VoidPhasingCooldown = 60;
        if (player.HandleRainleafTriggerRequestServer())
            throw new InvalidOperationException("On-cooldown player passed Rainleaf server guard.");
        player.VoidPhasingCooldown = 0;

        player.EquippedCharms[0] = "";
        if (player.HandleRainleafTriggerRequestServer())
            throw new InvalidOperationException(
                "Player without Rainleaf passed Rainleaf server guard."
            );
    }

    private static void CheckRemoteInput(NaughtPlayer player, uint sequence, byte held)
    {
        if (player.Input.RemoteButtons != held || player.Input.AcceptedInput != sequence)
            throw new InvalidOperationException(
                "Same-tick held transition or sequence admission failed."
            );
    }

    private static void ReceiveTestInput(NaughtPlayer player, uint sequence, byte buttons)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(sequence);
        writer.Write(buttons);
        writer.Write(0f);
        writer.Write(0f);
        writer.Flush();
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        player.ReceiveInput(reader);
    }

    private static void AssertAdmission(
        NaughtPlayer player,
        bool blocked,
        byte physical,
        byte held,
        byte edges,
        byte expectedHeld,
        byte expectedEdges
    )
    {
        player.Input.AdmitLocalInput(blocked, physical, ref held, ref edges);
        if (held != expectedHeld || edges != expectedEdges)
            throw new InvalidOperationException(
                "Modal input admission retained or replayed intent."
            );
    }
}
