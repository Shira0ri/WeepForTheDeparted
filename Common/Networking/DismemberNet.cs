using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals.Dismember;

namespace WeepForTheDeparted.Common.Networking;

internal static class DismemberNet
{
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Cut(
        byte Caster,
        uint Session,
        uint Cast,
        uint EventId,
        uint Birth,
        ushort Target,
        uint Generation,
        Vector2 Point,
        float Angle,
        ushort Duration,
        ushort Hold
    )
    {
        internal uint Age => unchecked(WeepNet.Tick - Birth);

        internal void Send(int toWho)
        {
            using ModPacket packet = WeepNet.Packet(WeepPacketType.DismemberCut);
            packet.Write(Caster);
            packet.Write(Session);
            packet.Write(Cast);
            packet.Write(EventId);
            packet.Write(Birth);
            packet.Write(Target);
            packet.Write(Generation);
            packet.WriteVector(Point);
            packet.Write(Angle);
            packet.Write(Duration);
            packet.Write(Hold);
            packet.Send(toWho);
        }
    }

    private static readonly List<Cut> cuts = new();
    private static readonly HashSet<uint> displayed = new();
    private static uint nextEvent;

    internal static void Clear()
    {
        cuts.Clear();
        displayed.Clear();
        nextEvent = 0;
    }

    internal static void EndCast(uint cast)
    {
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (cuts[i].Cast != cast)
                continue;
            displayed.Remove(cuts[i].EventId);
            cuts.RemoveAt(i);
        }

        if (!Main.dedServ)
            NihilityDismember.RemoveCast(cast);
    }

    internal static void TriggerGroup(
        NaughtPlayer caster,
        uint cast,
        NPC npc,
        float angle,
        int duration,
        int hold
    )
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            NihilityDismember.TriggerGroup(npc, npc.Center, angle, duration, hold);
            return;
        }
        if (!WeepNet.Authority || cast == 0)
            return;

        caster.EnsureSession();
        List<NPC> group = new();
        NihilityDismember.CollectGroup(npc, group);
        foreach (NPC member in group)
        {
            uint generation = member.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
            Cut cut = new(
                (byte)caster.Player.whoAmI,
                caster.NetworkSession,
                cast,
                ++nextEvent,
                WeepNet.Tick,
                (ushort)member.whoAmI,
                generation,
                member.Center,
                angle,
                (ushort)duration,
                (ushort)hold
            );
            cuts.Add(cut);
            cut.Send(-1);
        }
    }

    internal static void SendJoinState(int toWho)
    {
        if ((uint)toWho >= Main.maxPlayers || Main.netMode != NetmodeID.Server)
            return;

        foreach (Cut cut in cuts)
            if (cut.Age < cut.Duration)
                cut.Send(toWho);
    }

    internal static void Update()
    {
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            Cut cut = cuts[i];
            NPC npc = Main.npc[cut.Target];
            uint current = npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
            if (cut.Age >= cut.Duration || (current != 0 && WeepNet.Newer(current, cut.Generation)))
            {
                displayed.Remove(cut.EventId);
                cuts.RemoveAt(i);
            }
        }

        if (Main.dedServ || Main.netMode != NetmodeID.MultiplayerClient)
            return;

        foreach (Cut cut in cuts)
        {
            if (DomainNet.SelectedCaster != cut.Caster)
            {
                if (displayed.Remove(cut.EventId))
                    NihilityDismember.RemoveCast(cut.Cast);
                continue;
            }

            if (displayed.Contains(cut.EventId))
                continue;

            NPC npc = Main.npc[cut.Target];
            if (
                npc.active
                && npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == cut.Generation
                && Main.player[cut.Caster].GetModPlayer<NaughtPlayer>().MatchesSession(cut.Session)
                && NihilityDismember.Trigger(
                    npc,
                    npc.Center,
                    cut.Angle,
                    cut.Duration,
                    cut.Hold,
                    cut.Cast,
                    cut.Caster,
                    cut.Generation,
                    (int)cut.Age
                )
            )
                displayed.Add(cut.EventId);
        }
    }

    internal static void Receive(BinaryReader reader)
    {
        byte caster = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            cast = reader.ReadUInt32(),
            id = reader.ReadUInt32(),
            birth = reader.ReadUInt32();
        ushort slot = reader.ReadUInt16();
        uint generation = reader.ReadUInt32();
        Vector2 point = reader.ReadFiniteVector();
        float angle = reader.ReadSingle();
        ushort duration = reader.ReadUInt16(),
            hold = reader.ReadUInt16();
        if (
            !WeepNet.Complete(reader)
            || caster >= Main.maxPlayers
            || slot >= Main.maxNPCs
            || generation == 0
            || session == 0
            || cast == 0
            || id == 0
            || !float.IsFinite(angle)
            || duration is < 1 or > 600
            || hold > duration
            || cuts.Count >= Main.maxNPCs * 16
            || cuts.Exists(cut => cut.EventId == id)
        )
            return;

        uint age = UltimateNet.EstimateAge(birth, caster);
        if (age < duration)
            cuts.Add(
                new(
                    caster,
                    session,
                    cast,
                    id,
                    unchecked(WeepNet.Tick - age),
                    slot,
                    generation,
                    point,
                    angle,
                    duration,
                    hold
                )
            );
    }
}
