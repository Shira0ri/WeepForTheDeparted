using System;
using System.IO;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Networking;

internal sealed class WeepNetPacket : BinaryWriter
{
    private readonly MemoryStream buffer;

    internal WeepNetPacket(WeepPacketType type)
        : this(new MemoryStream(), type) { }

    private WeepNetPacket(MemoryStream buffer, WeepPacketType type)
        : base(buffer)
    {
        this.buffer = buffer;
        Write((byte)1);
        Write((byte)type);
    }

    internal void Send(int toWho = -1, int fromWho = -1)
    {
        Flush();
        if (!buffer.TryGetBuffer(out ArraySegment<byte> segment))
            throw new InvalidDataException();
        using ModPacket packet = WeepModRuntime.CreatePacket();
        WeepNet.WriteFrame(packet, segment.AsSpan());
        packet.Send(toWho, fromWho);
    }
}
