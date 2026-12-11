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
        Projectile.GetGlobalProjectile<CasterProjectile>().WriteHeader(Projectile, writer);
        WriteState(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        bool accepted = Projectile
            .GetGlobalProjectile<CasterProjectile>()
            .ReadHeader(Projectile, reader);
        ReadState(reader, accepted);
    }

    internal virtual void WriteState(BinaryWriter writer) { }

    internal virtual void ReadState(BinaryReader reader, bool accepted) { }
}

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
                CasterProjectile.Generation(projectile)
            );

    internal Projectile? ResolveActive()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (
                projectile.owner == Owner
                && projectile.identity == Identity
                && projectile.type == Type
            )
                return projectile;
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
                && CasterProjectile.Generation(projectile) == Generation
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

[StructLayout(LayoutKind.Auto)]
internal readonly record struct WeepNpcRef(ushort Slot, uint Generation)
{
    internal static WeepNpcRef Of(int slot) =>
        (uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true } npc
            ? new((ushort)slot, npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration)
            : new(ushort.MaxValue, 0);

    internal NPC? Resolve() =>
        Slot < Main.maxNPCs
        && Main.npc[Slot] is { active: true, life: > 0 } npc
        && Generation != 0
        && npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == Generation
            ? npc
            : null;

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
    }

    internal static WeepNpcRef Read(BinaryReader reader) =>
        new(reader.ReadUInt16(), reader.ReadUInt32());
}
