using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Networking;

internal static class WeepNet
{
    private const int MinFrameBytes = 2;
    private const int MaxFrameBytes = 8192;
    private const int MalformedLogCooldownTicks = 300;
    private static uint lastMalformedLogTick;
    private static bool hasLoggedMalformed;

    internal static void ResetMalformedLog()
    {
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
    }

    internal static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    internal static uint Tick => Main.GameUpdateCount;

    internal static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;

    internal static WeepNetPacket Packet(WeepPacketType type) => new(type);

    internal static byte[] EncodeFrame(ReadOnlySpan<byte> payload)
    {
        if (payload.Length is < MinFrameBytes or > MaxFrameBytes)
            throw new InvalidDataException();
        byte[] frame = new byte[payload.Length + sizeof(ushort)];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(
            frame,
            (ushort)payload.Length
        );
        payload.CopyTo(frame.AsSpan(sizeof(ushort)));
        return frame;
    }

    internal static void WriteFrame(BinaryWriter transport, ReadOnlySpan<byte> payload)
    {
        if (payload.Length is < MinFrameBytes or > MaxFrameBytes)
            throw new InvalidDataException();
        transport.Write((ushort)payload.Length);
        transport.Write(payload);
    }

    internal static bool TryReadFrame(BinaryReader transport, out byte[] payload)
    {
        payload = Array.Empty<byte>();
        ushort size;
        try
        {
            size = transport.ReadUInt16();
        }
        catch (EndOfStreamException)
        {
            return false;
        }
        if (size is < MinFrameBytes or > MaxFrameBytes)
            return false;
        payload = transport.ReadBytes(size);
        return payload.Length == size;
    }

    internal static void WriteVector(this BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    internal static Vector2 ReadFiniteVector(this BinaryReader reader)
    {
        Vector2 value = new(reader.ReadSingle(), reader.ReadSingle());
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            throw new InvalidDataException();
        return value;
    }

    internal static bool Complete(BinaryReader reader) =>
        reader.BaseStream.Position == reader.BaseStream.Length;

    internal static NaughtPlayer? ReadPlayer(BinaryReader reader, out uint session)
    {
        byte slot = reader.ReadByte();
        session = reader.ReadUInt32();
        return slot < Main.maxPlayers && session != 0
            ? Main.player[slot]?.GetModPlayer<NaughtPlayer>()
            : null;
    }

    internal static void Handle(BinaryReader transport, int sender)
    {
        try
        {
            if (!TryReadFrame(transport, out byte[] bytes))
                return;
            using BinaryReader reader = new(new MemoryStream(bytes, writable: false));
            if (reader.ReadByte() != 1)
                return;

            var type = (WeepPacketType)reader.ReadByte();
            if (Main.netMode == NetmodeID.Server)
                DispatchServerPacket(type, reader, sender);
            else if (Main.netMode == NetmodeID.MultiplayerClient && sender == 256)
                DispatchClientPacket(type, reader);
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            if (
                Main.netMode != NetmodeID.SinglePlayer
                && (
                    !hasLoggedMalformed
                    || unchecked(Tick - lastMalformedLogTick) >= MalformedLogCooldownTicks
                )
            )
            {
                hasLoggedMalformed = true;
                lastMalformedLogTick = Tick;
                WeepModRuntime.Warn("Discarded malformed WeepNet packet.", error);
            }
        }
    }

    private static void DispatchServerPacket(WeepPacketType type, BinaryReader reader, int sender)
    {
        if ((uint)sender >= Main.maxPlayers || Main.player[sender] is not { active: true } player)
            return;

        if (type == WeepPacketType.PassingShoreRiteAction)
        {
            PassingShoreAnomalyAuthority.ReceiveRiteAction(reader, sender);
            return;
        }

        NaughtPlayer naught = player.GetModPlayer<NaughtPlayer>();
        if (type == WeepPacketType.LoadoutRequest)
            naught.ReceiveLoadout(reader);
        else if (type == WeepPacketType.ActionInput)
            naught.ReceiveInput(reader);
    }

    private static void DispatchClientPacket(WeepPacketType type, BinaryReader reader)
    {
        switch (type)
        {
            case WeepPacketType.PlayerState:
                NaughtPlayer.ReceivePlayerState(reader);
                break;
            case WeepPacketType.UltimateState:
                UltimateNet.Receive(reader);
                break;
            case WeepPacketType.DomainState:
                DomainNet.Receive(reader);
                break;
            case WeepPacketType.FleetingStepState:
                FleetingStepSystem.ReceiveLease(reader);
                break;
            case WeepPacketType.FleetingProjectileState:
                FleetingStepSystem.ReceiveProjectiles(reader);
                break;
            case WeepPacketType.DismemberCut:
                DismemberNet.Receive(reader);
                break;
            case WeepPacketType.DismemberRailBand:
                DismemberNet.ReceiveRailBand(reader);
                break;
            case WeepPacketType.PresentationCue:
                WeepCueRouter.Receive(reader);
                break;
            case WeepPacketType.PlayerVitals:
                NaughtPlayer.ReceiveVitals(reader);
                break;
            case WeepPacketType.AlliedDebuff:
                ReceiveDebuff(reader);
                break;
            case WeepPacketType.PassingShoreAnomalySync:
                PassingShoreAnomalyAuthority.ReceiveSync(reader);
                break;
        }
    }

    internal static void SendLoadout(NaughtPlayer player) => player?.SendLoadout();

    internal static void SendDebuff(NaughtPlayer receiver, NPC anchor, int debuff, int gain)
    {
        if (
            Main.netMode != NetmodeID.Server
            || receiver?.Player is not { active: true } player
            || (uint)player.whoAmI >= Main.maxPlayers
            || anchor is not { active: true }
            || (uint)anchor.whoAmI >= Main.maxNPCs
            || debuff <= 0
            || debuff >= Main.debuff.Length
            || gain <= 0
        )
            return;

        receiver.EnsureSession();
        using WeepNetPacket packet = Packet(WeepPacketType.AlliedDebuff);
        receiver.WritePlayerRef(packet);
        packet.Write((ushort)anchor.whoAmI);
        packet.Write(anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration);
        packet.Write((ushort)debuff);
        packet.Write((byte)Math.Min(gain, 1));
        packet.Send(player.whoAmI);
    }

    internal static void ReceiveDebuff(BinaryReader reader)
    {
        NaughtPlayer? player = ReadPlayer(reader, out uint session);
        ushort slot = reader.ReadUInt16();
        uint generation = reader.ReadUInt32();
        ushort debuff = reader.ReadUInt16();
        byte gain = reader.ReadByte();
        if (
            !Complete(reader)
            || player?.Player.whoAmI != Main.myPlayer
            || !player.MatchesSession(session)
            || slot >= Main.maxNPCs
            || debuff == 0
            || debuff >= Main.debuff.Length
            || !Main.debuff[debuff]
            || gain is 0 or > 1
        )
            return;

        NPC anchor = Main.npc[slot];
        if (
            anchor.active
            && anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == generation
        )
            anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>().PopTimer = CrimsonKnotGlobalNpc.MaxPopTimer;
    }
}
