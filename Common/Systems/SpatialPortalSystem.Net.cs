using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Systems;

public sealed partial class SpatialPortalSystem
{
    private const byte OpSpawn = 0;
    private const byte OpCrackOpen = 1;
    private const byte OpRemove = 2;
    private const byte OpClearAll = 3;
    private const byte OpFullSnapshot = 4;
    private const byte OpFlare = 5;
    private const byte OpStrikeFeedback = 6;

    [StructLayout(LayoutKind.Auto)]
    private readonly struct SnapshotEntry(
        uint id,
        Vector2 position,
        float angle,
        SpatialPortalPool.State state,
        ushort ticksLeft
    )
    {
        public readonly uint Id = id;
        public readonly Vector2 Position = position;
        public readonly float Angle = angle;
        public readonly SpatialPortalPool.State State = state;
        public readonly ushort TicksLeft = ticksLeft;
    }

    internal static void SendFullSnapshot(NaughtPlayer naught, int toWho)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        int slot = naught.Player.whoAmI;
        if ((uint)slot >= Main.maxPlayers)
            return;

        SpatialPortalPool pool = Pools[slot];
        if (pool.Count == 0)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpFullSnapshot);
        packet.Write((byte)pool.Count);
        for (int i = 0; i < pool.Count; i++)
        {
            SpatialPortalPool.Entry e = pool[i];
            packet.Write(e.Id);
            packet.WriteVector(e.Position);
            packet.Write(e.Angle);
            packet.Write((byte)e.State);
            packet.Write((ushort)Math.Clamp(e.TicksLeft, 0, ushort.MaxValue));
        }

        packet.Send(toWho);
    }

    internal static void ReceivePacket(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        NaughtPlayer? naught = WeepNet.ReadPlayer(reader, out uint session);
        byte op = reader.ReadByte();
        if (naught == null || !naught.MatchesSession(session))
            return;

        SpatialPortalPool pool = Pools[naught.Player.whoAmI];
        switch (op)
        {
            case OpSpawn:
                ReceiveSpawn(reader, naught.Player, pool);
                break;
            case OpCrackOpen:
                ReceiveCrackOpen(reader, naught.Player, pool);
                break;
            case OpRemove:
                ReceiveRemove(reader, pool);
                break;
            case OpClearAll:
                if (WeepNet.Complete(reader))
                    pool.Clear();
                break;
            case OpFullSnapshot:
                ReceiveSnapshot(reader, pool);
                break;
            case OpFlare:
                ReceiveFlare(reader, pool);
                break;
            case OpStrikeFeedback:
                ReceiveStrikeFeedback(reader, naught.Player);
                break;
        }
    }

    private static void ReceiveSpawn(BinaryReader reader, Player owner, SpatialPortalPool pool)
    {
        uint id = reader.ReadUInt32();
        Vector2 pos = reader.ReadFiniteVector();
        float angle = reader.ReadSingle();
        ushort idleTicks = reader.ReadUInt16();
        if (!WeepNet.Complete(reader) || !float.IsFinite(angle))
            return;

        pool.Spawn(id, pos, angle, idleTicks, out _);
        PlaySpawnFeedback(owner, pos);
    }

    private static void ReceiveCrackOpen(BinaryReader reader, Player owner, SpatialPortalPool pool)
    {
        uint id = reader.ReadUInt32();
        ushort openTicks = reader.ReadUInt16();
        if (!WeepNet.Complete(reader))
            return;

        if (pool.TryCrackOpen(id, openTicks, out Vector2 pos))
            PlayCrackOpenFeedback(owner, pos, Vector2.UnitX * owner.direction);
    }

    private static void ReceiveRemove(BinaryReader reader, SpatialPortalPool pool)
    {
        uint id = reader.ReadUInt32();
        if (WeepNet.Complete(reader))
            pool.RemoveById(id);
    }

    private static void ReceiveSnapshot(BinaryReader reader, SpatialPortalPool pool)
    {
        byte count = reader.ReadByte();
        if (count > WeepBalance.SpatialPortalMaxCount)
            return;

        Span<SnapshotEntry> buffer = stackalloc SnapshotEntry[count];
        for (int i = 0; i < count; i++)
        {
            uint id = reader.ReadUInt32();
            Vector2 pos = reader.ReadFiniteVector();
            float angle = reader.ReadSingle();
            byte stateByte = reader.ReadByte();
            ushort ticksLeft = reader.ReadUInt16();
            if (!float.IsFinite(angle) || stateByte > 1)
                return;

            buffer[i] = new SnapshotEntry(
                id,
                pos,
                angle,
                (SpatialPortalPool.State)stateByte,
                ticksLeft
            );
        }

        if (!WeepNet.Complete(reader))
            return;

        pool.Clear();
        for (int i = 0; i < count; i++)
        {
            SnapshotEntry item = buffer[i];
            pool.RestoreSnapshotEntry(
                item.Id,
                item.Position,
                item.Angle,
                item.State,
                item.TicksLeft
            );
        }
    }

    private static void ReceiveFlare(BinaryReader reader, SpatialPortalPool pool)
    {
        uint id = reader.ReadUInt32();
        bool allowBright = reader.ReadBoolean();
        Vector2 aimDir = reader.ReadFiniteVector();
        if (!WeepNet.Complete(reader))
            return;

        pool.TriggerFlare(id, allowBright);
        if (pool.TryGetById(id, out var entry))
            SpawnPortalFlareSparks(entry.Position, aimDir);
    }

    private static void ReceiveStrikeFeedback(BinaryReader reader, Player owner)
    {
        Vector2 targetPos = reader.ReadFiniteVector();
        Vector2 aimDir = reader.ReadFiniteVector();
        byte beat = reader.ReadByte();
        bool isEcho = reader.ReadBoolean();
        byte echoIndex = reader.ReadByte();
        if (!WeepNet.Complete(reader) || beat > 3)
            return;

        ApplyLocalStrikeFeedback(owner, targetPos, aimDir, beat, isEcho, echoIndex);
    }

    private static void BroadcastSpawn(
        NaughtPlayer naught,
        uint id,
        Vector2 pos,
        float angle,
        int idleTicks
    )
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpSpawn);
        packet.Write(id);
        packet.WriteVector(pos);
        packet.Write(angle);
        packet.Write((ushort)Math.Clamp(idleTicks, 0, ushort.MaxValue));
        packet.Send();
    }

    private static void BroadcastCrackOpen(NaughtPlayer naught, uint id, int openTicks)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpCrackOpen);
        packet.Write(id);
        packet.Write((ushort)Math.Clamp(openTicks, 0, ushort.MaxValue));
        packet.Send();
    }

    private static void BroadcastRemove(NaughtPlayer naught, uint id)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpRemove);
        packet.Write(id);
        packet.Send();
    }

    private static void BroadcastClearAll(NaughtPlayer naught)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpClearAll);
        packet.Send();
    }

    private static void BroadcastFlare(
        NaughtPlayer naught,
        uint id,
        bool allowBright,
        Vector2 aimDir
    )
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpFlare);
        packet.Write(id);
        packet.Write(allowBright);
        packet.WriteVector(aimDir);
        packet.Send();
    }

    private static void BroadcastStrikeFeedback(
        NaughtPlayer naught,
        Vector2 targetPos,
        Vector2 aimDir,
        byte beat,
        bool isEcho,
        byte echoIndex
    )
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        naught.EnsureSession();
        using ModPacket packet = WeepNet.Packet(WeepPacketType.SpatialPortalState);
        naught.WritePlayerRef(packet);
        packet.Write(OpStrikeFeedback);
        packet.WriteVector(targetPos);
        packet.WriteVector(aimDir);
        packet.Write(beat);
        packet.Write(isEcho);
        packet.Write(echoIndex);
        packet.Send();
    }
}
