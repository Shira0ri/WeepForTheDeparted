using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Systems;

internal static class NihilityTimeStopState
{
    private static readonly HashSet<int> exemptProjectileTypes = new();
    private static Func<Projectile, bool>? externalProjectileControlPredicate;
    private static bool isFrozen;

    internal static bool IsFrozen => Main.netMode == NetmodeID.SinglePlayer && isFrozen;

    internal static void SetFrozen(bool frozen) => isFrozen = frozen;

    internal static void RegisterExemptProjectileType(int projectileType)
    {
        if (projectileType > 0)
            exemptProjectileTypes.Add(projectileType);
    }

    internal static bool IsProjectileExempt(Projectile? projectile) =>
        projectile is { active: true } && exemptProjectileTypes.Contains(projectile.type);

    internal static void SetExternalProjectileControl(Func<Projectile, bool>? predicate) =>
        externalProjectileControlPredicate = predicate;

    internal static bool IsExternallyControlled(Projectile projectile) =>
        externalProjectileControlPredicate?.Invoke(projectile) ?? false;

    internal static void ResetSession() => isFrozen = false;

    internal static void Unload()
    {
        isFrozen = false;
        exemptProjectileTypes.Clear();
        externalProjectileControlPredicate = null;
    }
}
