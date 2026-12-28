using System;
using Terraria;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

internal static class FleetingStepState
{
    private static Action<Projectile>? enrollHandler;
    private static Func<Player, int>? playerSlowTimerQuery;

    internal static bool Frozen { get; set; }

    internal static void SetEnrollHandler(Action<Projectile>? handler) => enrollHandler = handler;

    internal static void RequestEnroll(Projectile projectile) => enrollHandler?.Invoke(projectile);

    internal static void SetPlayerSlowTimerQuery(Func<Player, int>? query) =>
        playerSlowTimerQuery = query;

    internal static int QueryPlayerSlowTimer(Player player) =>
        playerSlowTimerQuery?.Invoke(player) ?? 0;

    internal static void ResetSession() => Frozen = false;

    internal static void Unload()
    {
        Frozen = false;
        enrollHandler = null;
        playerSlowTimerQuery = null;
    }
}
