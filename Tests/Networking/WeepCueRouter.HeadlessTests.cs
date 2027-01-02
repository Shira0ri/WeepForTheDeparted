using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    internal static void RunAuthoredCueTests()
    {
        TestCueTargetDefaultsAndClear();
        int mode = Main.netMode;
        UnifiedRandom saved = Main.rand;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            CheckSound(WeepCueId.CycleSlashWhoosh, 16, null, 0.22f, 0.42f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 0, 0f, 0.05f, 0.55f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 3, 1f / 3f, 0.10333334f, 0.55f);
            CheckSound(WeepCueId.CycleSlashHit, 0, 1f, 0.15f, 0.48f);
            CheckSound(WeepCueId.CycleSlashHit, 0, 1f / 3f, 0.083333336f, 0.48f);
            if (
                BitConverter.SingleToInt32Bits(
                    WeepCueRouterAudio.GetAuthoredCombatSound(WeepCueId.DashHit, 2, null).Pitch
                ) != BitConverter.SingleToInt32Bits(0.11f)
            )
                throw new InvalidOperationException("Dash charge pitch was lost.");
            Main.rand = new UnifiedRandom(42);
            var expected = new UnifiedRandom(42);
            var thunder = WeepCueRouterAudio.GetAuthoredCombatSound(
                WeepCueId.ThunderCoreStrike,
                0,
                null
            );
            expected.NextDouble();
            if (
                thunder.Pitch < 0.05f
                || thunder.Pitch > 0.30f
                || Main.rand.Next() != expected.Next()
            )
                throw new InvalidOperationException(
                    "Thunder pitch jitter did not consume exactly one authored draw."
                );
            var wave1 = WeepCueRouterAudio.GetAuthoredCombatSound(
                WeepCueId.ThunderCoreStrike,
                1,
                null
            );
            var wave2 = WeepCueRouterAudio.GetAuthoredCombatSound(
                WeepCueId.ThunderCoreStrike,
                2,
                null
            );
            var wave3 = WeepCueRouterAudio.GetAuthoredCombatSound(
                WeepCueId.ThunderCoreStrike,
                3,
                null
            );
            if (
                wave1.Volume >= thunder.Volume
                || wave2.Pitch <= wave1.Pitch
                || wave3.Pitch <= wave2.Pitch
            )
                throw new InvalidOperationException(
                    "Thunder Core wave crackle audio must be softer than Wave 0 and rise in pitch."
                );
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckSound(WeepCueId.CycleSlashHit, 0, null, 0.02f, 0.5f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 0, null, -0.05f, 0.55f);
        }
        finally
        {
            Main.netMode = mode;
            Main.rand = saved;
        }
    }

    private static void TestCueTargetDefaultsAndClear()
    {
        WeepCueTarget defaultTarget = default;
        if (
            defaultTarget.WireNpcSlot != ushort.MaxValue
            || defaultTarget.Generation != 0u
            || defaultTarget.ImpactSize != Vector2.Zero
        )
            throw new InvalidOperationException(
                "Default WeepCueTarget must encode ushort.MaxValue with zero generation/size."
            );

        var sized = WeepCueTarget.FromImpactSize(new Vector2(64f, 48f));
        if (
            sized.WireNpcSlot != ushort.MaxValue
            || sized.Generation != 0u
            || sized.ImpactSize != new Vector2(64f, 48f)
        )
            throw new InvalidOperationException("FromImpactSize must preserve size without NPC.");

        var nullNpc = WeepCueTarget.FromNpc(null, includeSize: true);
        if (nullNpc.WireNpcSlot != ushort.MaxValue || nullNpc.ImpactSize != Vector2.Zero)
            throw new InvalidOperationException("FromNpc(null) must return empty target.");

        var zeroSlotNpc = WeepCueTarget.FromNpcValues(0, 77u, new Vector2(32f, 40f));
        if (
            zeroSlotNpc.WireNpcSlot != 0
            || zeroSlotNpc.Generation != 77u
            || zeroSlotNpc.ImpactSize != new Vector2(32f, 40f)
        )
            throw new InvalidOperationException(
                "FromNpcValues must preserve slot 0, generation, and impact size."
            );

        var fallback = new Vector2(123f, 456f);
        if (
            DomainNet.GetAudienceOrigin(-1, fallback) != fallback
            || DomainNet.GetAudienceOrigin(Main.maxPlayers, fallback) != fallback
        )
            throw new InvalidOperationException(
                "DomainNet.GetAudienceOrigin must return fallback for out-of-range slots."
            );

        VerifyClearResetsSequence();
        VerifyReceiveFailClosed();
    }

    private static void VerifyReceiveFailClosed()
    {
        bool savedDedServ = Main.dedServ;
        Clear();
        try
        {
            Main.dedServ = false;
            ReceivePacket(slot: (byte)Main.maxPlayers, session: 5u, cueEventId: 10u);
            ReceivePacket(slot: 0, session: 0u, cueEventId: 11u);
            ReceivePacket(slot: 0, session: 5u, cueEventId: 12u, trailingByte: true);
            Main.dedServ = true;
            ReceivePacket(slot: 0, session: 0u, cueEventId: 13u);

            if (ReadSequenceState().LastCue != 0u)
                throw new InvalidOperationException(
                    "Fail-closed Receive paths must not advance lastCue."
                );
        }
        finally
        {
            Main.dedServ = savedDedServ;
            Clear();
        }
    }

    private static void ReceivePacket(
        byte slot,
        uint session,
        uint cueEventId,
        bool trailingByte = false
    )
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(slot);
            writer.Write(session);
            writer.Write(0u);
            writer.Write(cueEventId);
            writer.Write(0u);
            writer.Write((byte)WeepCueId.DomainOpen);
            writer.WriteVector(Vector2.Zero);
            WriteImpactTarget(writer, ushort.MaxValue, 0u, Vector2.Zero);
            writer.Write((byte)0);
            writer.Write(0);
            if (trailingByte)
                writer.Write((byte)0xFF);
        }
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        Receive(reader);
    }

    private static void VerifyClearResetsSequence()
    {
        eventId = 19u;
        lastCue = 7u;
        Clear();
        (uint currentEventId, uint currentLastCue) = ReadSequenceState();
        if (currentEventId != 0u || currentLastCue != 0u)
            throw new InvalidOperationException("WeepCueRouter.Clear must reset cue sequence.");
    }

    private static (uint EventId, uint LastCue) ReadSequenceState() => (eventId, lastCue);

    private static void CheckSound(
        WeepCueId cue,
        byte variant,
        float? escalation,
        float pitch,
        float volume
    )
    {
        var sound = WeepCueRouterAudio.GetAuthoredCombatSound(cue, variant, escalation);
        if (
            BitConverter.SingleToInt32Bits(sound.Pitch) != BitConverter.SingleToInt32Bits(pitch)
            || BitConverter.SingleToInt32Bits(sound.Volume)
                != BitConverter.SingleToInt32Bits(volume)
        )
            throw new InvalidOperationException("Authored cue pitch or volume changed.");
    }
}
