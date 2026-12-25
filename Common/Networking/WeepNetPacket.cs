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
        byte[] payload = buffer.ToArray();
        byte[] frame = WeepNet.EncodeFrame(payload);
        using ModPacket packet = ModContent.GetInstance<WeepForTheDepartedMod>().GetPacket();
        packet.Write(frame);
        packet.Send(toWho, fromWho);
    }
}
