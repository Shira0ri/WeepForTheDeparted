using System;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Networking;

public sealed partial class CasterProjectile
{
    // Read-only metadata inspection: no private invocation or member mutation.
    private static MethodInfo? FindDeclaredMethod(Type type, string name) =>
        type.GetTypeInfo()
            .DeclaredMethods.FirstOrDefault(method =>
                string.Equals(method.Name, name, StringComparison.Ordinal)
            );

    private static void CheckFamilyOwner<T>(
        T template,
        Func<T, Player?> readOwner,
        Projectile projectile
    )
        where T : ModProjectile
    {
        var instance = (T)template.NewInstance(projectile);
        if (readOwner(instance) != null)
            throw new InvalidOperationException($"{typeof(T).Name} substituted a missing caster.");
    }

    internal static void RunCasterContractTests()
    {
        MethodInfo? accessor = FindDeclaredMethod(
            typeof(CasterProjectile),
            nameof(InvokeTryDoingOnHitEffects)
        );
        MethodInfo? installed = FindDeclaredMethod(typeof(Projectile), "TryDoingOnHitEffects");
        if (
            accessor == null
            || installed == null
            || accessor.GetParameters()[1].ParameterType != typeof(Entity)
            || installed.GetParameters().Length != 1
            || installed.GetParameters()[0].ParameterType != typeof(Entity)
        )
            throw new InvalidOperationException(
                "Native hit accessor differs from installed Entity signature."
            );
        int mode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Terraria.ModLoader.ContentInstance.Register(new CasterProjectile());
            var projectile = new Projectile { owner = Main.maxPlayers };
            if (GetCaster(projectile) != null)
                throw new InvalidOperationException(
                    "Invalid owner was replaced by a dummy player."
                );
            CheckFamilyOwner(new NaughtClone(), static instance => instance.Owner, projectile);
            CheckFamilyOwner(new NaughtCycleSlash(), static instance => instance.Owner, projectile);
            CheckFamilyOwner(new NaughtDash(), static instance => instance.Owner, projectile);
            CheckFamilyOwner(new NaughtHeldSwing(), static instance => instance.Owner, projectile);
            CheckFamilyOwner(
                new NaughtSlashVisual(),
                static instance => instance.Owner,
                projectile
            );
            CheckFamilyOwner(
                new OctoboltCrossRift(),
                static instance => instance.Owner,
                projectile
            );
            CheckFamilyOwner(
                new SlashedDreamUltimate(),
                static instance => instance.Owner,
                projectile
            );
            CheckFamilyOwner(new MirageWeftThread(), static instance => instance.Owner, projectile);
            CheckFamilyOwner(new VoidFissure(), static instance => instance.Owner, projectile);
            projectile.owner = -1;
            if (GetCaster(projectile) != null)
                throw new InvalidOperationException("Negative owner admitted a caster.");
        }
        finally
        {
            Main.netMode = mode;
        }
    }
}
