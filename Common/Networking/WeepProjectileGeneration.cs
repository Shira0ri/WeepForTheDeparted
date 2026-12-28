using System;
using Terraria;

namespace WeepForTheDeparted.Common.Networking;

internal static class WeepProjectileGeneration
{
    private static Func<Projectile, uint>? resolver;

    internal static void SetResolver(Func<Projectile, uint>? fn) => resolver = fn;

    internal static uint Get(Projectile? projectile) =>
        projectile != null ? resolver?.Invoke(projectile) ?? 0u : 0u;
}
