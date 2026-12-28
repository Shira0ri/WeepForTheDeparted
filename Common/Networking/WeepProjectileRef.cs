using System.IO;
using System.Runtime.InteropServices;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Networking;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct WeepProjectileRef(
    byte Owner,
    int Identity,
    int Type,
    uint Generation
)
{
    internal static WeepProjectileRef Of(Projectile projectile) =>
        projectile == null
            ? new(0, -1, 0, 0)
            : new(
                (byte)projectile.owner,
                projectile.identity,
                projectile.type,
                WeepProjectileGeneration.Get(projectile)
            );

    internal static bool MatchesGeneration(uint expected, uint actual) =>
        expected != 0 && expected == actual;

    internal Projectile? ResolveActive()
    {
        if (Identity < 0 || Generation == 0)
            return null;

        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (
                projectile.owner == Owner
                && projectile.identity == Identity
                && projectile.type == Type
                && MatchesGeneration(Generation, WeepProjectileGeneration.Get(projectile))
            )
                return projectile;
        return null;
    }

    internal Projectile? ResolveMatchingIdentity()
    {
        if (Identity < 0 || Generation == 0)
            return null;

        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (
                projectile.owner != Owner
                || projectile.identity != Identity
                || projectile.type != Type
            )
                continue;

            uint casterGeneration = WeepProjectileGeneration.Get(projectile);
            if (casterGeneration == 0 || casterGeneration == Generation)
                return projectile;
        }
        return null;
    }

    internal T? Find<T>()
        where T : ModProjectile
    {
        if (Identity < 0 || Generation == 0)
            return null;

        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (
                projectile.owner == Owner
                && projectile.identity == Identity
                && projectile.type == Type
                && WeepProjectileGeneration.Get(projectile) == Generation
                && projectile.ModProjectile is T controller
            )
                return controller;
        return null;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Owner);
        writer.Write(Identity);
        writer.Write(Type);
        writer.Write(Generation);
    }

    internal static WeepProjectileRef Read(BinaryReader reader) =>
        new(reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadUInt32());
}
