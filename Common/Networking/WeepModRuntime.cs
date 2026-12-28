using System;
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

    internal static void Warn(string message, Exception? error = null)
    {
        if (error != null)
            logger?.Warn(message, error);
        else
            logger?.Warn(message);
    }
}
