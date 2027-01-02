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

internal static partial class DismemberNet
{
    private const int MaxMiniCutsPerTarget = 4;
    private const int MaxCutDurationTicks = 600;
    private static readonly int MaxServerCuts = Main.maxNPCs * 16;
    private const float DefaultMiniCutScale = 0.55f;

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
        ushort Hold,
        float Scale,
        float SeamIntensity,
        bool IsRailBand = false,
        bool InDomain = false
    )
    {
        internal uint Age => unchecked(WeepNet.Tick - Birth);

        internal void Send(int toWho)
        {
            using WeepNetPacket packet = WeepNet.Packet(
                IsRailBand ? WeepPacketType.DismemberRailBand : WeepPacketType.DismemberCut
            );
            if (IsRailBand)
                WriteRailBandPayload(packet);
            else
                WritePayload(packet);
            packet.Send(toWho);
        }

        internal void WritePayload(BinaryWriter packet)
        {
            packet.Write(Caster);
            packet.Write(Session);
            packet.Write(Cast);
            packet.Write(EventId);
            packet.Write(Birth);
            packet.Write(Age);
            packet.Write(Target);
            packet.Write(Generation);
            packet.WriteVector(Point);
            packet.Write(Angle);
            packet.Write(Duration);
            packet.Write(Hold);
            packet.Write(Scale);
            packet.Write(SeamIntensity);
        }

        internal void WriteRailBandPayload(BinaryWriter packet)
        {
            packet.Write(Caster);
            packet.Write(Session);
            packet.Write(EventId);
            packet.Write(Age);
            packet.Write(Target);
            packet.Write(Generation);
            packet.WriteVector(Point);
            packet.Write(Angle);
            packet.Write(Duration);
            packet.Write(InDomain);
        }
    }

    internal const float MaxMiniCutScale = 4f;
    private static readonly List<Cut> cuts = new();
    private static readonly HashSet<uint> displayed = new();
    private static uint nextEvent;

    private static uint NextEventId()
    {
        if (++nextEvent == 0)
            nextEvent = 1;
        return nextEvent;
    }

    internal static void Clear()
    {
        cuts.Clear();
        displayed.Clear();
        nextEvent = 0;
    }

    internal static void EndCast(int casterSlot, uint cast)
    {
        if (cast == 0)
            return;

        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (cuts[i].Caster != casterSlot || cuts[i].Cast != cast)
                continue;
            displayed.Remove(cuts[i].EventId);
            cuts.RemoveAt(i);
        }

        if (!Main.dedServ)
            NihilityDismember.RemoveCast(casterSlot, cast);
    }

    internal static void TriggerGroup(
        NaughtPlayer caster,
        uint cast,
        NPC npc,
        float angle,
        int duration,
        int hold,
        float seamIntensity = 1f
    )
    {
        if (!float.IsFinite(angle))
            return;

        float safeSeam = float.IsFinite(seamIntensity)
            ? MathHelper.Clamp(seamIntensity, 0f, 1f)
            : 1f;
        uint rootGeneration = npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            NihilityDismember.TriggerGroup(
                npc,
                npc.Center,
                angle,
                duration,
                hold,
                cast,
                caster.Player.whoAmI,
                safeSeam,
                spawnGeneration: rootGeneration
            );
            return;
        }
        if (!WeepNet.Authority || cast == 0)
            return;

        caster.EnsureSession();
        ushort clampedDuration = (ushort)Math.Clamp(duration, 1, MaxCutDurationTicks);
        ushort clampedHold = (ushort)Math.Clamp(hold, 0, clampedDuration);
        List<NPC> group = new();
        NihilityDismember.CollectGroup(npc, group);
        foreach (NPC member in group)
        {
            if (cuts.Count >= MaxServerCuts)
                break;

            uint generation = member.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
            Cut cut = new(
                (byte)caster.Player.whoAmI,
                caster.NetworkSession,
                cast,
                NextEventId(),
                WeepNet.Tick,
                (ushort)member.whoAmI,
                generation,
                member.Center,
                angle,
                clampedDuration,
                clampedHold,
                1f,
                safeSeam
            );
            cuts.Add(cut);
            cut.Send(-1);
        }
    }

    internal static float ClampMiniCutScale(float scale) =>
        float.IsFinite(scale) && scale > 0f
            ? Math.Min(scale, MaxMiniCutScale)
            : DefaultMiniCutScale;

    internal static void TriggerMiniCut(
        Player owner,
        NPC target,
        float angle,
        int durationTicks,
        int holdTicks = 2,
        float scale = DefaultMiniCutScale
    )
    {
        if (owner is not { active: true } || target is not { active: true } || durationTicks <= 0)
            return;

        if (!float.IsFinite(angle))
            return;

        float safeScale = ClampMiniCutScale(scale);
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            NihilityDismember.TriggerMiniCut(target, angle, durationTicks, holdTicks, safeScale);
            return;
        }

        if (!WeepNet.Authority)
            return;

        NaughtPlayer caster = owner.GetModPlayer<NaughtPlayer>();
        caster.EnsureSession();

        ushort clampedDuration = (ushort)Math.Clamp(durationTicks, 1, MaxCutDurationTicks);
        ushort clampedHold = (ushort)Math.Clamp(holdTicks, 0, clampedDuration);
        uint generation = target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;

        Cut cut = new(
            (byte)owner.whoAmI,
            caster.NetworkSession,
            0,
            NextEventId(),
            WeepNet.Tick,
            (ushort)target.whoAmI,
            generation,
            target.Center,
            angle,
            clampedDuration,
            clampedHold,
            safeScale,
            1f
        );
        if (cuts.Count >= MaxServerCuts)
            TrimMiniCutsForTarget(cut.Target);
        if (cuts.Count >= MaxServerCuts)
            return;
        cuts.Add(cut);
        TrimMiniCutsForTarget(cut.Target);
        cut.Send(-1);
    }

    internal static void TriggerRailBand(
        Player owner,
        NPC target,
        Vector2 originWorld,
        Vector2 aimDir,
        bool inDomain
    )
    {
        if (
            owner is not { active: true }
            || target is not { active: true }
            || !float.IsFinite(originWorld.X)
            || !float.IsFinite(originWorld.Y)
            || !float.IsFinite(aimDir.X)
            || !float.IsFinite(aimDir.Y)
        )
            return;

        float aimLenSq = aimDir.LengthSquared();
        if (!float.IsFinite(aimLenSq) || aimLenSq <= 1e-6f)
            return;

        Vector2 normAim = aimDir / MathF.Sqrt(aimLenSq);
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            NihilityDismember.TriggerRailBand(target, originWorld, normAim, inDomain);
            return;
        }

        if (!WeepNet.Authority)
            return;

        NaughtPlayer caster = owner.GetModPlayer<NaughtPlayer>();
        caster.EnsureSession();
        uint generation = target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration;
        ushort duration = (ushort)
            Math.Clamp(NihilityDismemberTuning.RailBandDurationTicks, 1, MaxCutDurationTicks);
        Cut band = new(
            (byte)owner.whoAmI,
            caster.NetworkSession,
            0,
            NextEventId(),
            WeepNet.Tick,
            (ushort)target.whoAmI,
            generation,
            originWorld - target.Center,
            normAim.ToRotation(),
            duration,
            0,
            1f,
            1f,
            IsRailBand: true,
            InDomain: inDomain
        );
        ReplaceRailBandForTarget(band);
        band.Send(-1);
    }

    private static void ReplaceRailBandForTarget(Cut band)
    {
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (!cuts[i].IsRailBand || cuts[i].Target != band.Target)
                continue;
            displayed.Remove(cuts[i].EventId);
            cuts.RemoveAt(i);
        }

        if (cuts.Count < MaxServerCuts)
            cuts.Add(band);
    }

    private static void TrimMiniCutsForTarget(ushort target)
    {
        int activeForTarget = 0;
        for (int i = cuts.Count - 1; i >= 0; i--)
        {
            if (cuts[i].Cast != 0 || cuts[i].IsRailBand || cuts[i].Target != target)
                continue;

            activeForTarget++;
            if (activeForTarget > MaxMiniCutsPerTarget)
            {
                displayed.Remove(cuts[i].EventId);
                cuts.RemoveAt(i);
            }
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
            if (cut.Cast != 0 && DomainNet.SelectedCaster != cut.Caster)
            {
                if (displayed.Remove(cut.EventId))
                    NihilityDismember.RemoveCast(cut.Caster, cut.Cast);
                continue;
            }

            if (displayed.Contains(cut.EventId))
                continue;

            if (TryTriggerCutOnClient(cut))
                displayed.Add(cut.EventId);
        }
    }

    private static bool TryTriggerCutOnClient(Cut cut)
    {
        NPC npc = Main.npc[cut.Target];
        if (
            !npc.active
            || npc.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration != cut.Generation
            || !Main.player[cut.Caster].GetModPlayer<NaughtPlayer>().MatchesSession(cut.Session)
        )
            return false;

        int age = (int)cut.Age;
        if (cut.IsRailBand)
            return NihilityDismember.TriggerRailBand(
                npc,
                npc.Center + cut.Point,
                cut.Angle.ToRotationVector2(),
                cut.InDomain,
                cut.Duration,
                age,
                cut.Generation
            );

        if (cut.Cast == 0)
        {
            if (
                !NihilityDismember.TriggerMiniCut(npc, cut.Angle, cut.Duration, cut.Hold, cut.Scale)
            )
                return false;

            NihilityDismember.BackdateLatestMiniCut(npc.whoAmI, cut.Generation, age);
            return true;
        }

        return NihilityDismember.Trigger(
            npc,
            npc.Center,
            cut.Angle,
            cut.Duration,
            cut.Hold,
            cut.Cast,
            cut.Caster,
            cut.Generation,
            age,
            cut.SeamIntensity
        );
    }

    internal static void Receive(BinaryReader reader)
    {
        byte caster = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            cast = reader.ReadUInt32(),
            id = reader.ReadUInt32(),
            birth = reader.ReadUInt32();
        uint snapshotAge = reader.ReadUInt32();
        ushort slot = reader.ReadUInt16();
        uint generation = reader.ReadUInt32();
        Vector2 point = reader.ReadFiniteVector();
        float angle = reader.ReadSingle();
        ushort duration = reader.ReadUInt16(),
            hold = reader.ReadUInt16();
        float scale = reader.ReadSingle();
        float seamIntensity = reader.ReadSingle();
        if (
            !WeepNet.Complete(reader)
            || caster >= Main.maxPlayers
            || slot >= Main.maxNPCs
            || generation == 0
            || session == 0
            || id == 0
            || !float.IsFinite(angle)
            || !float.IsFinite(seamIntensity)
            || seamIntensity is < 0f or > 1f
            || !float.IsFinite(scale)
            || scale is <= 0f or > MaxMiniCutScale
            || duration is < 1 or > MaxCutDurationTicks
            || hold > duration
            || cuts.Count >= MaxServerCuts
            || cuts.Exists(cut => cut.EventId == id)
        )
            return;

        // Tick is each process's GameUpdateCount, not a synchronized clock. Mini-cuts
        // have no matching ultimate state from which to estimate transit time; retain
        // the sender's snapshot age rather than subtract unrelated clock values.
        uint age = cast == 0 ? snapshotAge : UltimateNet.EstimateAge(birth, caster, snapshotAge);
        if (age < duration)
        {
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
                    hold,
                    scale,
                    seamIntensity
                )
            );
            if (cast == 0)
                TrimMiniCutsForTarget(slot);
        }
    }

    internal static void ReceiveRailBand(BinaryReader reader)
    {
        byte caster = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            id = reader.ReadUInt32(),
            snapshotAge = reader.ReadUInt32();
        ushort slot = reader.ReadUInt16();
        uint generation = reader.ReadUInt32();
        Vector2 originOffset = reader.ReadFiniteVector();
        float aimAngle = reader.ReadSingle();
        ushort duration = reader.ReadUInt16();
        bool inDomain = reader.ReadBoolean();
        if (
            !WeepNet.Complete(reader)
            || caster >= Main.maxPlayers
            || slot >= Main.maxNPCs
            || generation == 0
            || session == 0
            || id == 0
            || !float.IsFinite(originOffset.X)
            || !float.IsFinite(originOffset.Y)
            || !float.IsFinite(aimAngle)
            || duration is < 1 or > MaxCutDurationTicks
            || snapshotAge >= duration
            || cuts.Exists(cut => cut.EventId == id)
        )
            return;

        ReplaceRailBandForTarget(
            new Cut(
                caster,
                session,
                0,
                id,
                unchecked(WeepNet.Tick - snapshotAge),
                slot,
                generation,
                originOffset,
                aimAngle,
                duration,
                0,
                1f,
                1f,
                IsRailBand: true,
                InDomain: inDomain
            )
        );
    }
}
