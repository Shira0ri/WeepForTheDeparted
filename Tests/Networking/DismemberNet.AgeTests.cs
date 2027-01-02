using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DismemberNet
{
    internal static void RunCutAgeTests()
    {
        const ushort duration = 10;
        uint now = WeepNet.Tick;
        foreach (uint age in new uint[] { 0, duration - 1, duration, uint.MaxValue })
        {
            Cut cut = new(
                0,
                1,
                0,
                1,
                unchecked(now - age),
                0,
                1,
                Vector2.Zero,
                0f,
                duration,
                0,
                1f,
                1f
            );
            if (cut.Age != age || (cut.Age < cut.Duration) != (age < duration))
                throw new InvalidOperationException(
                    "Mini-cut age or expiration boundary mismatch."
                );
        }
        VerifySnapshotAge(0, duration);
        VerifySnapshotAge(duration - 1, duration);
        VerifySnapshotAge(duration, duration);
        VerifySnapshotAge(uint.MaxValue, duration);
        VerifyEndCastIsolationAndTrim();
        VerifyTriggerInputSanitization();
        VerifyUltimateSlashingBound();
        VerifyUltimateSessionOrdering();
        VerifyRailBandRoundTrip();
    }

    private static void VerifyTriggerInputSanitization()
    {
        int savedMode = Main.netMode;
        bool savedDedServ = Main.dedServ;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
            Main.dedServ = true;
            Main.player[0] = new Player { active = true, whoAmI = 0 };
            var caster = (Players.NaughtPlayer)
                new Players.NaughtPlayer().NewInstance(Main.player[0]);
            var target = new NPC { active = true, whoAmI = 1 };
            cuts.Clear();
            TriggerGroup(caster, 7, target, float.NaN, 20, 0, 2.5f);
            if (ReadCutsCount() != 0)
                throw new InvalidOperationException("TriggerGroup accepted NaN angle.");
            TriggerMiniCut(Main.player[0], target, 0f, 20, 2, 10f);
            if (ReadCutsCount() != 0)
                throw new InvalidOperationException("TriggerMiniCut queued MP cut in SP.");
            if (MathF.Abs(ClampMiniCutScale(10f) - MaxMiniCutScale) > 1e-6f)
                throw new InvalidOperationException(
                    "ClampMiniCutScale failed to cap oversized scale."
                );
            if (MathF.Abs(ClampMiniCutScale(float.NaN) - DefaultMiniCutScale) > 1e-6f)
                throw new InvalidOperationException("ClampMiniCutScale accepted NaN scale.");
        }
        finally
        {
            cuts.Clear();
            Main.netMode = savedMode;
            Main.dedServ = savedDedServ;
            Main.player[0] = savedPlayer;
        }
    }

    private static int ReadCutsCount() => cuts.Count;

    private static void VerifyUltimateSessionOrdering()
    {
        UltimateNet.Clear();
        try
        {
            var oldState = new UltimateNet.State(
                0,
                1,
                50,
                5,
                10,
                0,
                -1,
                0,
                0,
                0,
                0,
                1,
                Vector2.Zero,
                Vector2.Zero,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                Vector2.Zero,
                0f,
                0f,
                Vector2.Zero,
                0f,
                0f,
                1f,
                Vector2.Zero
            );
            WriteAndReceiveUltimate(oldState);
            var newSession = oldState with { Session = 2, Cast = 1, Revision = 1 };
            WriteAndReceiveUltimate(newSession);
            uint age = UltimateNet.EstimateAge(10, 0, fallbackAge: 99);
            if (age == 99)
                throw new InvalidOperationException("UltimateNet failed to accept newer session.");
        }
        finally
        {
            UltimateNet.Clear();
        }
    }

    private static void WriteAndReceiveUltimate(UltimateNet.State state)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(state.Slot);
        w.Write(state.Session);
        w.Write(state.Cast);
        w.Write(state.Revision);
        w.Write(state.Tick);
        w.Write(state.Owner);
        w.Write(state.Identity);
        w.Write(state.Type);
        w.Write(state.Generation);
        w.Write(state.Phase);
        w.Write(state.Stage);
        w.Write(state.Facing);
        w.WriteVector(state.FreezePosition);
        w.WriteVector(state.Origin);
        w.Write(state.Timer);
        w.Write(state.SwingTimer);
        w.Write(state.SwingDuration);
        w.Write(state.SheathTimer);
        w.Write(state.SlashingRemaining);
        w.Write(state.Hitstop);
        w.Write(state.SwingType);
        w.Write(state.Flags);
        w.WriteVector(state.StageXY);
        w.Write(state.StageZ);
        w.Write(state.StageLean);
        w.WriteVector(state.SheathXY);
        w.Write(state.SheathZ);
        w.Write(state.SheathLean);
        w.Write(state.CinematicSpeed);
        w.WriteVector(state.ResurgeAnchor);
        w.Flush();
        stream.Position = 0;
        using var r = new BinaryReader(stream);
        UltimateNet.Receive(r);
    }

    private static void VerifyEndCastIsolationAndTrim()
    {
        cuts.Clear();
        displayed.Clear();
        try
        {
            cuts.Add(new Cut(0, 1, 7, 10, WeepNet.Tick, 0, 1, Vector2.Zero, 0f, 30, 0, 1f, 1f));
            cuts.Add(new Cut(1, 2, 7, 11, WeepNet.Tick, 0, 1, Vector2.Zero, 0f, 30, 0, 1f, 1f));
            EndCast(casterSlot: 0, cast: 7);
            if (cuts.Count != 1 || cuts[0].Caster != 1)
                throw new InvalidOperationException(
                    "EndCast(casterSlot, cast) removed another caster's cuts."
                );

            VerifyUltFallbackAgeAndMiniCutTrim();
        }
        finally
        {
            cuts.Clear();
            displayed.Clear();
            UltimateNet.Clear();
        }
    }

    private static void ReceiveCut(Cut cut)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        cut.WritePayload(writer);
        writer.Flush();
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        Receive(reader);
    }

    private static void VerifyUltFallbackAgeAndMiniCutTrim()
    {
        cuts.Clear();
        UltimateNet.Clear();
        ReceiveCut(
            new Cut(
                0,
                17,
                9,
                50,
                unchecked(WeepNet.Tick - 5),
                3,
                29,
                Vector2.Zero,
                0f,
                20,
                0,
                1f,
                1f
            )
        );
        if (cuts.Count != 1 || cuts[0].Age != 5)
            throw new InvalidOperationException(
                "DismemberNet.Receive did not fall back to snapshotAge without UltimateNet state."
            );

        cuts.Clear();
        for (uint i = 1; i <= MaxMiniCutsPerTarget + 3; i++)
            ReceiveCut(
                new Cut(0, 17, 0, 100 + i, WeepNet.Tick, 2, 5, Vector2.Zero, 0f, 30, 0, 1f, 1f)
            );
        if (cuts.Count != MaxMiniCutsPerTarget)
            throw new InvalidOperationException(
                "DismemberNet.Receive did not trim excess mini-cuts per target."
            );
    }

    private static void VerifyUltimateSlashingBound()
    {
        var valid = new UltimateNet.State(
            0,
            1,
            1,
            1,
            1,
            0,
            -1,
            0,
            0,
            0,
            0,
            1,
            Vector2.Zero,
            Vector2.Zero,
            0,
            0,
            0,
            0,
            UltimateNet.MaxSlashingRemaining,
            0,
            0,
            0,
            Vector2.Zero,
            0f,
            0f,
            Vector2.Zero,
            0f,
            0f,
            1f,
            Vector2.Zero
        );
        if (
            !UltimateNet.IsValidState(valid)
            || UltimateNet.IsValidState(
                valid with
                {
                    SlashingRemaining = (ushort)(UltimateNet.MaxSlashingRemaining + 1),
                }
            )
        )
            throw new InvalidOperationException(
                "UltimateNet.IsValidState did not enforce MaxSlashingRemaining."
            );
    }

    private static void VerifySnapshotAge(uint age, ushort duration)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        Cut sent = new(
            0,
            17,
            0,
            23,
            unchecked(WeepNet.Tick - age),
            3,
            29,
            new Vector2(1.25f, -2.5f),
            0.75f,
            duration,
            2,
            1.5f,
            0.4f
        );
        sent.WritePayload(writer);
        writer.Flush();
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        cuts.Clear();
        try
        {
            Receive(reader);
            if (cuts.Count != (age < duration ? 1 : 0) || (cuts.Count > 0 && cuts[0] != sent))
                throw new InvalidOperationException("Mini-cut snapshot age was not preserved.");
        }
        finally
        {
            cuts.Clear();
        }
    }

    private static void VerifyRailBandRoundTrip()
    {
        cuts.Clear();
        try
        {
            Cut sent = new(
                0,
                19,
                0,
                88,
                unchecked(WeepNet.Tick - 3),
                4,
                31,
                new Vector2(-120f, 34f),
                0.45f,
                21,
                0,
                1f,
                1f,
                IsRailBand: true,
                InDomain: true
            );
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            sent.WriteRailBandPayload(writer);
            writer.Flush();
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            ReceiveRailBand(reader);
            if (
                ReadCutsCount() != 1
                || !cuts[0].IsRailBand
                || !cuts[0].InDomain
                || cuts[0].Target != 4
                || cuts[0].Age != 3
            )
                throw new InvalidOperationException("ReceiveRailBand failed round-trip decode.");

            // Second rail band for same target replaces the prior one cleanly.
            Cut replacement = sent with { EventId = 89, InDomain = false };
            using var stream2 = new MemoryStream();
            using var writer2 = new BinaryWriter(stream2);
            replacement.WriteRailBandPayload(writer2);
            writer2.Flush();
            stream2.Position = 0;
            using var reader2 = new BinaryReader(stream2);
            ReceiveRailBand(reader2);
            if (ReadCutsCount() != 1 || cuts[0].EventId != 89 || cuts[0].InDomain)
                throw new InvalidOperationException(
                    "ReceiveRailBand did not replace prior rail band for target."
                );
        }
        finally
        {
            cuts.Clear();
        }
    }
}
