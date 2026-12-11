using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

internal enum WeepPacketType : byte
{
    LoadoutRequest = 1,
    ActionInput = 2,
    PlayerState = 3,
    DomainState = 4,
    UltimateState = 5,
    TimeStopState = 6,
    FleetingStepState = 7,
    FleetingProjectileState = 8,
    DismemberCut = 9,
    PresentationCue = 10,
    PlayerVitals = 11,
    TimeStopProjectileState = 12,
    AlliedDebuff = 13,
}

internal static class WeepNet
{
    [ThreadStatic]
    internal static int FrameEnd;

    internal static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    internal static uint Tick => Main.GameUpdateCount;

    internal static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;

    internal static ModPacket Packet(WeepPacketType type)
    {
        ModPacket packet = ModContent.GetInstance<WeepForTheDepartedMod>().GetPacket();
        packet.Write((byte)1);
        packet.Write((byte)type);
        return packet;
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
            // tModLoader passes the shared MessageBuffer reader, so its Length is not this frame's length.
            long size = FrameEnd - transport.BaseStream.Position;
            if (size < 2 || size > 8192)
                return;
            byte[] bytes = transport.ReadBytes((int)size);
            if (bytes.Length != size)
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
            // Discard malformed frames before committing any state.
        }
    }

    private static void DispatchServerPacket(WeepPacketType type, BinaryReader reader, int sender)
    {
        if ((uint)sender >= Main.maxPlayers || Main.player[sender] is not { active: true } player)
            return;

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
            case WeepPacketType.PresentationCue:
                DomainNet.ReceiveCue(reader);
                break;
            case WeepPacketType.PlayerVitals:
                NaughtPlayer.ReceiveVitals(reader);
                break;
            case WeepPacketType.AlliedDebuff:
                ReceiveDebuff(reader);
                break;
        }
    }

    internal static void SendLoadout(NaughtPlayer player) => player?.SendLoadout();

    internal static void SendDebuff(NaughtPlayer receiver, NPC anchor, int debuff, int gain)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        receiver.EnsureSession();
        using ModPacket packet = Packet(WeepPacketType.AlliedDebuff);
        receiver.WritePlayerRef(packet);
        packet.Write((ushort)anchor.whoAmI);
        packet.Write(anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration);
        packet.Write((ushort)debuff);
        packet.Write((byte)gain);
        packet.Send(receiver.Player.whoAmI);
    }

    private static void ReceiveDebuff(BinaryReader reader)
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
            || gain > 1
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

public sealed class WeepNetworkSystem : ModSystem
{
    private readonly bool[] joined = new bool[Main.maxPlayers];

    public override void ClearWorld()
    {
        Array.Clear(joined);
        NaughtPlayer.ResetNetworkSessions();
        CasterProjectile.ResetGenerations();
        CrimsonKnotGlobalNpc.ResetGenerations();
        DomainNet.Clear();
        UltimateNet.Clear();
        DismemberNet.Clear();
        Content.Projectiles.Charms.VoidFissure.ClearCooldowns();
    }

    public override void OnWorldUnload() => ClearWorld();

    public override bool HijackSendData(
        int whoAmI,
        int msgType,
        int remoteClient,
        int ignoreClient,
        Terraria.Localization.NetworkText text,
        int number,
        float number2,
        float number3,
        float number4,
        int number5,
        int number6,
        int number7
    )
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return false;
        return msgType == MessageID.SyncProjectile
            && (uint)number < Main.maxProjectiles
            && Main.projectile[number].ModProjectile is Content.Projectiles.CrimsonKnotTransferBeam;
    }

    public override void PostUpdateEverything()
    {
        DomainNet.Update();
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;

        DismemberNet.Update();
        if (Main.netMode == NetmodeID.Server)
        {
            foreach (Player player in Main.ActivePlayers)
                player.GetModPlayer<NaughtPlayer>().PublishState();

            CasterProjectile.FlushSpawns();
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.ModProjectile is Content.Projectiles.SlashedDreamUltimate ultimate)
                    ultimate.Publish();

            for (int slot = 0; slot < Main.maxPlayers; slot++)
            {
                bool connected =
                    Main.player[slot].active && Netplay.Clients[slot] is { State: >= 10 };
                if (connected && !joined[slot])
                {
                    foreach (Player player in Main.ActivePlayers)
                        player.GetModPlayer<NaughtPlayer>().SyncPlayer(slot, -1, false);
                    FleetingStepSystem.SendJoinState(slot);
                    DismemberNet.SendJoinState(slot);
                }
                joined[slot] = connected;
            }
        }
    }
}
