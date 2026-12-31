using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class DomainAttackPayloadTests
{
    internal static void Run()
    {
        Check<NaughtHeldSwing>(WriteSwing, 1);
        Check<NaughtDash>(WriteDash, 2, 17);
        Check<NaughtDashTrail>(WriteTrail, 1);
        Check<NaughtCycleSlash>(WriteCollector, 1);
        Check<NaughtClone>(WriteClone, 1, 96);
        Check<NaughtExWave>(
            static (writer, red) =>
            {
                writer.Write((byte)(red ? 1 : 0));
                writer.Write((byte)NaughtExWave.PhaseWave);
                writer.Write(0f);
                writer.Write(0f);
                writer.Write(0f);
                writer.Write(100f);
                writer.Write(0f);
                writer.Write(0.5f);
                writer.Write(0u);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
            },
            1,
            0
        );
        Check<NaughtSlashVisual>(WriteCloneSlash, 4, 0);
        Check<OctoboltCrossRift>(WriteFinale, 2);
        CheckFinaleVisibility();
    }

    private static T Create<T>()
        where T : WeepProjectile, new() =>
        (T)new T().NewInstance(new Projectile { owner = Main.maxPlayers });

    private static byte[] Payload(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        write(writer);
        writer.Flush();
        return stream.ToArray();
    }

    private static void Read(WeepProjectile stage, byte[] bytes, bool accepted)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes, writable: false));
        stage.ReadState(reader, accepted);
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidOperationException("Visual snapshot left unread payload bytes.");
    }

    private static void Check<T>(Action<BinaryWriter, bool> write, byte mask, int offset = -1)
        where T : WeepProjectile, new()
    {
        foreach (bool red in new[] { false, true })
        {
            byte[] payload = Payload(writer => write(writer, red));
            int index = offset < 0 ? payload.Length - 1 : offset;
            T stage = Create<T>();
            Read(stage, payload, accepted: false);
            byte[] rejected = Payload(stage.WriteState);
            if ((rejected[index] & mask) != 0)
                throw new InvalidOperationException("Rejected owner header changed the palette.");
            Read(stage, payload, accepted: true);
            byte[] encoded = Payload(stage.WriteState);
            if (((encoded[index] & mask) != 0) != red)
                throw new InvalidOperationException(
                    $"{typeof(T).Name} lost its authoritative palette."
                );
            T observer = Create<T>();
            Read(observer, encoded, accepted: true);
            byte[] echoed = Payload(observer.WriteState);
            if ((echoed[index] & mask) != (encoded[index] & mask))
                throw new InvalidOperationException("Observers disagree about the attack palette.");
            payload[index] = byte.MaxValue;
            Read(stage, payload, accepted: true);
            if ((Payload(stage.WriteState)[index] & mask) != (encoded[index] & mask))
                throw new InvalidOperationException(
                    "Malformed visual flags replaced a stage snapshot."
                );
        }
    }

    private static void WriteSwing(BinaryWriter writer, bool red)
    {
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((sbyte)1);
        writer.Write(0f);
        writer.Write(1f);
        writer.Write(0f);
        writer.Write(140f);
        writer.Write((byte)(red ? 1 : 0));
    }

    private static void WriteDash(BinaryWriter writer, bool red)
    {
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(new Vector2(100f, 0f));
        writer.Write((byte)0);
        writer.Write((byte)(red ? 2 : 0));
        writer.Write((byte)1);
    }

    private static void WriteTrail(BinaryWriter writer, bool red)
    {
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(new Vector2(100f, 0f));
        writer.Write((byte)1);
        writer.Write((byte)(red ? 1 : 0));
    }

    private static void WriteCollector(BinaryWriter writer, bool red)
    {
        new WeepNpcRef(ushort.MaxValue, 0).Write(writer);
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(new Vector2(-100f, 0f));
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(new Vector2(100f, 0f));
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(NaughtCycleSlash.FlagDealsDamage);
        writer.Write((byte)14);
        writer.Write((byte)4);
        writer.Write((byte)7);
        writer.Write((byte)2);
        writer.Write(0f);
        writer.Write((byte)(red ? 1 : 0));
    }

    private static void WriteClone(BinaryWriter writer, bool red)
    {
        writer.Write(1u);
        writer.Write(1u);
        writer.Write(1);
        writer.Write((byte)0);
        writer.Write((sbyte)1);
        writer.Write((sbyte)1);
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(Vector2.Zero);
        writer.Write(0f);
        for (int i = 0; i < 8; i++)
            writer.Write(0);
        for (int i = 0; i < 4; i++)
            writer.Write((byte)0);
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(Vector2.Zero);
        writer.WriteVector(Vector2.Zero);
        writer.Write((byte)0);
        writer.Write((byte)(red ? 1 : 0));
        writer.Write((byte)0);
    }

    private static void WriteCloneSlash(BinaryWriter writer, bool red)
    {
        writer.Write((byte)(red ? 4 : 0));
        writer.Write((ushort)18);
        writer.Write((ushort)18);
        writer.Write(130f);
        writer.Write(2.8f);
        for (int i = 0; i < 12; i++)
            writer.Write(0.5f);
    }

    private static void WriteFinale(BinaryWriter writer, bool red) =>
        WriteFinaleAt(writer, red, 10);

    private static void WriteFinaleAt(BinaryWriter writer, bool red, ushort age)
    {
        new WeepNpcRef(ushort.MaxValue, 0).Write(writer);
        writer.Write((byte)1);
        writer.Write(135f);
        writer.Write(100);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(age);
        writer.Write((byte)(red ? 3 : 1));
    }

    private static void CheckFinaleVisibility()
    {
        foreach (bool red in new[] { false, true })
        {
            OctoboltCrossRift stage = Create<OctoboltCrossRift>();
            Read(stage, Payload(writer => WriteFinaleAt(writer, red, 10)), true);
            if (!stage.IsAnyVisualVisible || stage.IsPortalVisible == red)
                throw new InvalidOperationException(
                    "Domain finale leaked a portal or hid the cross-cut."
                );
            int expected = red
                ? NaughtDomainAttackTuning.FinaleVisualTicks
                : WeepOctoboltTuning.RiftLifetime;
            if (stage.VisualLifetime != expected)
                throw new InvalidOperationException(
                    "Finale visual duration changed outside its domain mode."
                );
            Read(
                stage,
                Payload(writer =>
                    WriteFinaleAt(writer, red, (ushort)NaughtDomainAttackTuning.FinaleVisualTicks)
                ),
                true
            );
            if (stage.IsAnyVisualVisible == red)
                throw new InvalidOperationException(
                    "Domain effects outlasted the brief finish or shortened normal effects."
                );
            if (red && stage.PortalBackgroundFactor > 0f)
                throw new InvalidOperationException("A red finale regained its portal background.");
        }
        OctoboltCrossRift pending = Create<OctoboltCrossRift>();
        if (pending.IsAnyVisualVisible || pending.IsPortalVisible)
            throw new InvalidOperationException("An unsynchronized finale was visible.");
    }
}
