using System;
using System.IO;
using log4net;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Networking;

internal static class WeepModRuntime
{
    private static Func<ModPacket>? packetFactory;
    private static ILog? logger;

    internal static void Bind(Func<ModPacket> getPacket, ILog? modLogger)
    {
        packetFactory = getPacket;
        logger = modLogger;
    }

    internal static void Clear()
    {
        packetFactory = null;
        logger = null;
    }

    internal static ModPacket CreatePacket()
    {
        Func<ModPacket>? factory = packetFactory;
        if (factory == null)
            throw new InvalidOperationException("WeepModRuntime packet factory is not bound.");
        return factory();
    }

    internal static void SendFramedPacket(
        WeepPacketType type,
        Action<BinaryWriter> writePayload,
        int toWho = -1,
        int fromWho = -1
    )
    {
        ArgumentNullException.ThrowIfNull(writePayload);
        using MemoryStream buffer = new();
        using (BinaryWriter writer = new(buffer, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((byte)1);
            writer.Write((byte)type);
            writePayload(writer);
            writer.Flush();
        }

        if (!buffer.TryGetBuffer(out ArraySegment<byte> segment) || segment.Count is < 2 or > 8192)
            throw new InvalidDataException();

        using ModPacket packet = CreatePacket();
        packet.Write((ushort)segment.Count);
        packet.Write(segment.AsSpan());
        packet.Send(toWho, fromWho);
    }

    internal static void Warn(string message, Exception? error = null)
    {
        if (error != null)
            logger?.Warn(message, error);
        else
            logger?.Warn(message);
    }
}
