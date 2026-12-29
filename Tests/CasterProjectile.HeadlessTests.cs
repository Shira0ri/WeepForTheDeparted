using System;
using System.IO;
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

    internal static void RunPacketFramingTests()
    {
        byte[] first = WeepNet.EncodeFrame(new byte[] { 1, 4, 42 });
        byte[] second = WeepNet.EncodeFrame(new byte[] { 1, 5, 9, 8 });
        using var stream = new MemoryStream(first.Concat(second).ToArray());
        using var reader = new BinaryReader(stream);
        if (
            !WeepNet.TryReadFrame(reader, out byte[] firstPayload)
            || !firstPayload.SequenceEqual(new byte[] { 1, 4, 42 })
            || !WeepNet.TryReadFrame(reader, out byte[] secondPayload)
            || !secondPayload.SequenceEqual(new byte[] { 1, 5, 9, 8 })
            || WeepNet.TryReadFrame(reader, out _)
        )
            throw new InvalidOperationException(
                "Length-prefixed packet framing lost its boundary."
            );

        using var invalid = new BinaryReader(new MemoryStream(new byte[] { 1, 0 }));
        if (WeepNet.TryReadFrame(invalid, out _))
            throw new InvalidOperationException("Invalid packet length was accepted.");

        using var directStream = new MemoryStream();
        using (var directWriter = new BinaryWriter(directStream, System.Text.Encoding.UTF8, true))
        {
            WeepNet.WriteFrame(directWriter, new byte[] { 1, 4, 42 });
            WeepNet.WriteFrame(directWriter, new byte[] { 1, 5, 9, 8 });
        }
        if (!directStream.ToArray().SequenceEqual(first.Concat(second)))
            throw new InvalidOperationException(
                "WriteFrame wire format diverged from EncodeFrame."
            );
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
            RunImmunityAndHeaderBoundsTests();
        }
        finally
        {
            Main.netMode = mode;
        }
    }

    private static void VerifyImmunityModes()
    {
        const int projType = ProjectileID.WoodenArrowFriendly;
        Projectile.perIDStaticNPCImmunity = new uint[projType + 1][];
        Projectile.perIDStaticNPCImmunity[projType] = new uint[4];
        var player = new Player { whoAmI = 0 };
        var target = new NPC { whoAmI = 1 };

        var globalProj = new Projectile { penetrate = 2, type = projType };
        RecordTargetImmunity(globalProj, player, target);
        if (!IsTargetImmune(globalProj, player, target) || target.immune[0] != 10)
            throw new InvalidOperationException("Global NPC immunity was not recorded.");

        var staticProj = new Projectile
        {
            type = projType,
            usesIDStaticNPCImmunity = true,
            idStaticNPCHitCooldown = 12,
        };
        RecordTargetImmunity(staticProj, player, target);
        if (!IsTargetImmune(staticProj, player, target))
            throw new InvalidOperationException("Static NPC immunity was not recorded.");
        Projectile.perIDStaticNPCImmunity[projType][target.whoAmI] = Main.GameUpdateCount;
        if (IsTargetImmune(staticProj, player, target))
            throw new InvalidOperationException("Static NPC immunity did not expire.");

        var localProj = new Projectile
        {
            type = projType,
            usesLocalNPCImmunity = true,
            localNPCHitCooldown = 8,
        };
        RecordTargetImmunity(localProj, player, target);
        if (!IsTargetImmune(localProj, player, target))
            throw new InvalidOperationException("Local NPC immunity was not recorded.");
    }

    private static void RunImmunityAndHeaderBoundsTests()
    {
        if (
            !AreHeaderBoundsValid(0, 0)
            || !AreHeaderBoundsValid(MaxSyncedLifetimeTicks, MaxSyncedCritChance)
            || AreHeaderBoundsValid(-1, 0)
            || AreHeaderBoundsValid(MaxSyncedLifetimeTicks + 1, 0)
            || AreHeaderBoundsValid(10, -1)
            || AreHeaderBoundsValid(10, MaxSyncedCritChance + 1)
        )
            throw new InvalidOperationException("CasterProjectile header bounds check failed.");

        uint[][] savedStatic = Projectile.perIDStaticNPCImmunity;
        try
        {
            VerifyImmunityModes();
        }
        finally
        {
            Projectile.perIDStaticNPCImmunity = savedStatic;
        }
    }
}
