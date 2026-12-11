using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Systems;

public sealed partial class AttributedNpcDebuffSystem : ModSystem
{
    private static void ObserveNativeReceive(
        On_MessageBuffer.orig_GetData orig,
        MessageBuffer buffer,
        int start,
        int length,
        out int messageType
    )
    {
        NativeReceive? previousReceive = activeReceive;
        DebuffSource previousSource = activeSource;
        bool previousReplication = applyingProjectileReplica;
        ReadOnlySpan<byte> packet = ReadPacket(buffer, start, length);
        NativeReceive? receive = MatchNativeReceive(buffer, packet);
        activeReceive = receive;
        activeSource = default;
        applyingProjectileReplica =
            !packet.IsEmpty && packet[0] is MessageID.SyncProjectile or MessageID.KillProjectile;
        try
        {
            orig(buffer, start, length, out messageType);
        }
        finally
        {
            activeReceive = previousReceive;
            activeSource = previousSource;
            applyingProjectileReplica = previousReplication;
        }

        if (
            receive == null
            || messageType != receive.Message
            || !receive.Key.Peer.IsCurrent
            || !receive.Key.Root.IsCurrent
            || !receive.Target.IsCurrent
        )
            return;

        CommitObservedNativeReceive(receive);
    }

    private static void CommitObservedNativeReceive(NativeReceive receive)
    {
        ulong now = Main.GameUpdateCount;
        if (receive.AcceptedHit)
        {
            var hit = new NativeHit(receive.Target, now);
            recentHits[receive.Key] = hit;
            ConfirmPendingApplications(receive.Key, hit);
            DrainPendingApplications();
            return;
        }

        if (!receive.ObservedMutation || receive.After <= receive.Before)
            return;

        var key = new NativeBuffKey(receive.Target, receive.BuffType);
        var application = new NativeApplication(
            receive.Key,
            receive.Before,
            receive.After,
            now,
            receive.ApplicationTick,
            receive.Mutation
        );
        if (
            recentHits.TryGetValue(receive.Key, out var matchingHit)
            && IsRecent(matchingHit.Tick)
            && matchingHit.Target.IsCurrent
        )
            application.MatchingHit = matchingHit;

        if (!pendingApplications.TryGetValue(key, out var queue))
            pendingApplications[key] = queue = new Queue<NativeApplication>();
        queue.Enqueue(application);
        DrainPendingApplications(key, queue);
    }

    private static ReadOnlySpan<byte> ReadPacket(MessageBuffer buffer, int start, int length)
    {
        if (length <= 0 || start < 0 || start > buffer.readBuffer.Length - length)
            return default;

        return buffer.readBuffer.AsSpan(start, length);
    }

    private static NativeReceive? MatchNativeReceive(
        MessageBuffer buffer,
        ReadOnlySpan<byte> packet
    )
    {
        int slot = buffer.whoAmI;
        if (
            Main.netMode != NetmodeID.Server
            || packet.Length < 3
            || (uint)slot >= Main.maxPlayers
            || !ReferenceEquals(NetMessage.buffer[slot], buffer)
            || Netplay.Clients[slot]?.Socket is not { } socket
        )
            return null;

        int message = packet[0];
        if (message != MessageID.AddNPCBuff && message != MessageID.DamageNPC)
            return null;

        int npcSlot = BinaryPrimitives.ReadInt16LittleEndian(packet[1..]);
        if ((uint)npcSlot >= Main.maxNPCs || !IsLiveTarget(Main.npc[npcSlot]))
            return null;

        var peer = new NativePeer(Main.player[slot], socket);
        if (!peer.IsCurrent)
            return null;

        NPC target = Main.npc[npcSlot];
        var targetInstance = NpcIncarnation.Capture(target);
        var rootInstance = NpcIncarnation.Capture(
            CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target
        );
        if (!targetInstance.IsCurrent || !rootInstance.IsCurrent)
            return null;

        var receive = new NativeReceive
        {
            Key = new NativeHitKey(peer, rootInstance),
            Target = targetInstance,
            Message = message,
        };
        if (message == MessageID.AddNPCBuff)
        {
            if (packet.Length != 7)
                return null;

            receive.BuffType = BinaryPrimitives.ReadUInt16LittleEndian(packet[3..]);
            receive.RequestedDuration = BinaryPrimitives.ReadInt16LittleEndian(packet[5..]);
            if (
                !IsDebuff(receive.BuffType)
                || IsBalefireBind(receive.BuffType)
                || receive.RequestedDuration <= 0
            )
                return null;
        }

        return receive;
    }

    private static int ObserveNativeStrike(
        On_NPC.orig_StrikeNPC_HitInfo_bool_bool orig,
        NPC npc,
        NPC.HitInfo hit,
        bool fromNet,
        bool noPlayerInteraction
    )
    {
        NativeReceive? receive = activeReceive;
        bool matches =
            fromNet
            && receive is { Message: MessageID.DamageNPC }
            && ReferenceEquals(receive.Target.Npc, npc)
            && receive.Target.IsCurrent;
        int damageDone = orig(npc, hit, fromNet, noPlayerInteraction);
        if (matches && receive != null && damageDone > 0)
        {
            receive.AcceptedHit = true;
            receive
                .Key.Peer.Player.GetModPlayer<NaughtPlayer>()
                .MarkE2CombatActivity(npc, damageDone);
        }
        return damageDone;
    }

    private static void ConfirmPendingApplications(NativeHitKey key, NativeHit hit)
    {
        foreach (var queue in pendingApplications.Values)
        {
            foreach (var application in queue)
            {
                if (
                    application.Key == key
                    && application.MatchingHit == null
                    && IsRecent(application.WorldTick)
                )
                    application.MatchingHit = hit;
            }
        }
    }

    private static void DrainPendingApplications()
    {
        foreach (var (key, queue) in pendingApplications)
            DrainPendingApplications(key, queue);
    }

    private static void DrainPendingApplications(NativeBuffKey key, Queue<NativeApplication> queue)
    {
        NPC target = key.Target.Npc;
        if (
            !key.Target.IsCurrent
            || ReadRemaining(target, key.Type) <= 0
            || !target.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker)
        )
        {
            pendingApplications.Remove(key);
            return;
        }

        while (queue.TryPeek(out var application))
        {
            if (
                !IsRecent(application.WorldTick)
                || !application.Key.Peer.IsCurrent
                || !application.Key.Root.IsCurrent
                || !tracker.CanCommit(key.Type, application.Mutation)
            )
            {
                queue.Dequeue();
                continue;
            }

            if (application.MatchingHit is not { } hit)
                break;
            queue.Dequeue();
            if (hit.Target.IsCurrent && CommitNativeApplication(target, key.Type, application))
                tracker.RecordCommit(key.Type, application.Mutation);
        }

        if (queue.Count == 0)
            pendingApplications.Remove(key);
    }

    private static bool CommitNativeApplication(NPC target, int type, NativeApplication application)
    {
        Player inflictor = application.Key.Peer.Player;
        int oldTime = ReadRemaining(target, type);
        int elapsed = (int)(CrimsonKnotSystem.DebuffTick - application.ApplicationTick);
        int newDuration = ExtendInitialBossDebuff(
            inflictor,
            target,
            type,
            application.Before,
            application.After,
            elapsed
        );
        if (ReadRemaining(target, type) != oldTime)
            NetMessage.SendData(MessageID.NPCBuffs, number: target.whoAmI);

        return CrimsonKnotGlobalNpc.NotifyDebuffApplied(
            inflictor,
            target,
            type,
            application.Before,
            newDuration,
            DebuffRewardSource.Normal,
            applicationTick: application.ApplicationTick
        );
    }

    private static bool IsRecent(ulong tick) => Main.GameUpdateCount - tick <= NativeHitWindow;

    private static bool IsDebuff(int type) =>
        type > 0 && type < Main.debuff.Length && Main.debuff[type];

    private static bool IsLivePlayer(Player player) =>
        player is { active: true, dead: false, ghost: false }
        && (uint)player.whoAmI < Main.maxPlayers
        && ReferenceEquals(Main.player[player.whoAmI], player);

    private static bool IsLiveTarget(NPC npc) =>
        npc is { active: true, life: > 0 }
        && (uint)npc.whoAmI < Main.maxNPCs
        && ReferenceEquals(Main.npc[npc.whoAmI], npc)
        && (
            npc.type == NPCID.TargetDummy
            || (!npc.friendly && !npc.isLikeATownNPC && !npc.CountsAsACritter)
        );
}

public sealed class DebuffNpcIncarnation : GlobalNPC
{
    private static ulong nextGeneration;
    private Dictionary<int, DebuffMutation>? activeMutations;
    private ulong nextMutation;

    internal ulong Generation { get; private set; }
    public override bool InstancePerEntity => true;

    public override void SetDefaults(NPC entity)
    {
        Generation = ++nextGeneration;
        activeMutations = null;
        nextMutation = 0;
    }

    internal DebuffMutation RecordMutation(int type, bool newLifetime, bool track)
    {
        DebuffMutation previous = default;
        bool tracked = activeMutations?.TryGetValue(type, out previous) == true;
        if (!track && !tracked)
            return default;

        ulong sequence = ++nextMutation;
        if (newLifetime || !tracked)
        {
            previous = new DebuffMutation(sequence, 0);
            (activeMutations ??= new())[type] = previous;
        }
        return new DebuffMutation(previous.Lifetime, sequence);
    }

    internal bool CanCommit(int type, DebuffMutation mutation) =>
        activeMutations?.TryGetValue(type, out var lastCommit) == true
        && lastCommit.Lifetime == mutation.Lifetime
        && lastCommit.Sequence < mutation.Sequence;

    internal void RecordCommit(int type, DebuffMutation mutation)
    {
        if (activeMutations != null && CanCommit(type, mutation))
            activeMutations[type] = mutation;
    }
}
