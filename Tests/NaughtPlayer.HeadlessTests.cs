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
        ChrysosUltInputSystem.RegisterWorldInputBlocker(forbiddenServerUiQuery);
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
        }
        finally
        {
            ChrysosUltInputSystem.UnregisterWorldInputBlocker(forbiddenServerUiQuery);
        }
    }

    private static void CheckRemoteInput(NaughtPlayer player, uint sequence, byte held)
    {
        if (player.remoteButtons != held || player.acceptedInput != sequence)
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
        player.AdmitLocalInput(blocked, physical, ref held, ref edges);
        if (held != expectedHeld || edges != expectedEdges)
            throw new InvalidOperationException(
                "Modal input admission retained or replayed intent."
            );
    }
}
