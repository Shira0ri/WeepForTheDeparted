using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Networking;

public abstract class WeepProjectile : ModProjectile
{
    private const int MalformedLogCooldownTicks = 300;
    private static uint lastMalformedLogTick;
    private static bool hasLoggedMalformed;

    internal static void ResetMalformedLog()
    {
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
    }

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Projectile.GetGlobalProjectile<CasterProjectile>().WriteHeader(Projectile, writer);
        WriteState(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        try
        {
            bool accepted = Projectile
                .GetGlobalProjectile<CasterProjectile>()
                .ReadHeader(Projectile, reader);
            ReadState(reader, accepted);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            if (
                Main.netMode != NetmodeID.SinglePlayer
                && (
                    !hasLoggedMalformed
                    || unchecked(WeepNet.Tick - lastMalformedLogTick) >= MalformedLogCooldownTicks
                )
            )
            {
                hasLoggedMalformed = true;
                lastMalformedLogTick = WeepNet.Tick;
                ModContent
                    .GetInstance<WeepForTheDepartedMod>()
                    ?.Logger.Warn("Discarded malformed WeepProjectile extra-AI payload.", ex);
            }
        }
    }

    internal virtual void WriteState(BinaryWriter writer) { }

    internal virtual void ReadState(BinaryReader reader, bool accepted) { }
}
