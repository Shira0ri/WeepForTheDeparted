using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Networking;

public abstract class WeepProjectile : ModProjectile
{
    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Projectile.GetGlobalProjectile<CasterProjectile>().WriteHeader(Projectile, writer);
        WriteState(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        bool accepted = Projectile
            .GetGlobalProjectile<CasterProjectile>()
            .ReadHeader(Projectile, reader);
        ReadState(reader, accepted);
    }

    internal virtual void WriteState(BinaryWriter writer) { }

    internal virtual void ReadState(BinaryReader reader, bool accepted) { }
}
