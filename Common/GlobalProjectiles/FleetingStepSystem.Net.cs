using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

public sealed partial class FleetingStepSystem
{
    private static void SendLease(int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.FleetingStepState);
        packet.Write(++revision);
        packet.Write(WeepNet.Tick);
        packet.Write(lease);
        packet.Write(phase);
        packet.Write((ushort)remaining);
        packet.Send(toWho);
    }

    private static void SendBatch(List<Snapshot> entries, int toWho = -1)
    {
        if (entries.Count == 0)
            return;

        uint epoch = ++projectileRevision;
        for (int first = 0; first < entries.Count; first += 128)
        {
            int count = Math.Min(128, entries.Count - first);
            using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.FleetingProjectileState);
            packet.Write(epoch);
            packet.Write(WeepNet.Tick);
            packet.Write(lease);
            packet.Write((ushort)count);
            for (int i = first; i < first + count; i++)
                entries[i].Write(packet);
            packet.Send(toWho);
        }
    }

    internal static void SendJoinState(int toWho)
    {
        if ((uint)toWho >= Main.maxPlayers || Main.netMode != NetmodeID.Server)
            return;

        SendLease(toWho);
        List<Snapshot> snapshots = new();
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            var state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
            if (!state.Controlled)
                continue;

            NetMessage.SendData(MessageID.SyncProjectile, toWho, number: projectile.whoAmI);
            snapshots.Add(Capture(projectile, state));
        }
        SendBatch(snapshots, toWho);
    }

    internal static void ReceiveLease(BinaryReader r)
    {
        uint rev = r.ReadUInt32();
        _ = r.ReadUInt32();
        uint newLease = r.ReadUInt32();
        byte newPhase = r.ReadByte();
        ushort duration = r.ReadUInt16();
        if (
            !WeepNet.Complete(r)
            || !WeepNet.Newer(rev, revision)
            || newPhase > 2
            || duration > MaxLeaseDurationTicks
            || (newPhase == 1) != (duration > 0)
        )
            return;

        revision = rev;
        lease = newLease;
        SetPhase(newPhase);
        remaining = duration;
    }

    internal static void ReceiveProjectiles(BinaryReader r)
    {
        uint rev = r.ReadUInt32(),
            tick = r.ReadUInt32(),
            packetLease = r.ReadUInt32();
        int count = r.ReadUInt16();
        if (count is < 1 or > 128)
            return;

        var entries = new Snapshot[count];
        for (int i = 0; i < count; i++)
        {
            entries[i] = Snapshot.Read(r, rev, tick, packetLease);
            if (!entries[i].Valid)
                return;
        }

        if (!WeepNet.Complete(r) || packetLease == 0 || WeepNet.Newer(lease, packetLease))
            return;

        bool futureLease = WeepNet.Newer(packetLease, lease);
        foreach (Snapshot snapshot in entries)
        {
            if (!futureLease && snapshot.TryApply())
                pending.Remove(snapshot.Ref);
            else if (
                pending.Count < Main.maxProjectiles
                && (
                    !pending.TryGetValue(snapshot.Ref, out var prior)
                    || WeepNet.Newer(rev, prior.State.Revision)
                )
            )
                pending[snapshot.Ref] = (snapshot, WeepNet.Tick);
        }
    }
}
