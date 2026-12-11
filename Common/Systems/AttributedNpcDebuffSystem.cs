using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Net.Sockets;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems;

internal enum DebuffRewardSource
{
    Normal,
    MirageWeft,
    ThunderCore,
}

[StructLayout(LayoutKind.Auto)]
internal readonly record struct DebuffMutation(ulong Lifetime, ulong Sequence);

public sealed partial class AttributedNpcDebuffSystem : ModSystem
{
    private const ulong NativeHitWindow = 30;
    private static int balefireBindType;
    private static int nihilityDomainDebuffType;

    [ThreadStatic]
    private static DebuffSource activeSource;

    [ThreadStatic]
    private static NativeReceive? activeReceive;

    [ThreadStatic]
    private static bool applyingProjectileReplica;

    private static readonly Dictionary<NativeHitKey, NativeHit> recentHits = new();
    private static readonly Dictionary<
        NativeBuffKey,
        Queue<NativeApplication>
    > pendingApplications = new();

    internal readonly record struct DebuffSource(
        Player Player,
        DebuffRewardSource Kind,
        int BarrageId
    );

    internal readonly struct SourceScope : IDisposable
    {
        private readonly DebuffSource previous;

        internal SourceScope(DebuffSource previous) => this.previous = previous;

        public void Dispose() => activeSource = previous;
    }

    private readonly record struct NativePeer(Player Player, ISocket Socket)
    {
        internal bool IsCurrent =>
            IsLivePlayer(Player)
            && Netplay.Clients[Player.whoAmI] is { IsActive: true, State: >= 10 } client
            && ReferenceEquals(Socket, client.Socket);
    }

    private readonly record struct NpcIncarnation(NPC Npc, ulong Generation)
    {
        internal bool IsCurrent =>
            IsLiveTarget(Npc)
            && Npc.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker)
            && tracker.Generation == Generation;

        internal static NpcIncarnation Capture(NPC npc) =>
            npc.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker)
                ? new NpcIncarnation(npc, tracker.Generation)
                : default;
    }

    private readonly record struct NativeHitKey(NativePeer Peer, NpcIncarnation Root);

    private readonly record struct NativeBuffKey(NpcIncarnation Target, int Type);

    private readonly record struct NativeHit(NpcIncarnation Target, ulong Tick);

    private sealed record NativeApplication(
        NativeHitKey Key,
        int Before,
        int After,
        ulong WorldTick,
        ulong ApplicationTick,
        DebuffMutation Mutation
    )
    {
        internal NativeHit? MatchingHit;
    }

    private sealed class NativeReceive
    {
        internal NativeHitKey Key;
        internal NpcIncarnation Target;
        internal int Message;
        internal int BuffType;
        internal int RequestedDuration;
        internal bool ObservedMutation;
        internal int Before;
        internal int After;
        internal ulong ApplicationTick;
        internal DebuffMutation Mutation;
        internal bool AcceptedHit;
    }

    public override void Load()
    {
        On_NPC.AddBuff += ObserveAddBuff;
        On_Player.ItemCheck += ScopeItemUse;
        On_Player.ApplyDamageToNPC += ScopePlayerStrike;
        On_Projectile.Damage += ScopeProjectileDamage;
        On_Projectile.AI += ScopeProjectileAI;
        On_Projectile.Kill += ScopeProjectileKill;
        On_Wiring.HitWireSingle += ScopeWiring;
        On_MessageBuffer.GetData += ObserveNativeReceive;
        On_NPC.StrikeNPC_HitInfo_bool_bool += ObserveNativeStrike;
    }

    public override void PostSetupContent()
    {
        nihilityDomainDebuffType = ModContent.BuffType<NihilityDomainDebuff>();
        if (
            ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade)
            && blade.TryFind<ModBuff>("BalefireBindDebuff", out var bind)
        )
        {
            balefireBindType = bind.Type;
        }
    }

    public override void Unload()
    {
        On_NPC.AddBuff -= ObserveAddBuff;
        On_Player.ItemCheck -= ScopeItemUse;
        On_Player.ApplyDamageToNPC -= ScopePlayerStrike;
        On_Projectile.Damage -= ScopeProjectileDamage;
        On_Projectile.AI -= ScopeProjectileAI;
        On_Projectile.Kill -= ScopeProjectileKill;
        On_Wiring.HitWireSingle -= ScopeWiring;
        On_MessageBuffer.GetData -= ObserveNativeReceive;
        On_NPC.StrikeNPC_HitInfo_bool_bool -= ObserveNativeStrike;
        balefireBindType = 0;
        nihilityDomainDebuffType = 0;
        ClearWorld();
    }

    public override void ClearWorld()
    {
        activeSource = default;
        activeReceive = null;
        applyingProjectileReplica = false;
        recentHits.Clear();
        pendingApplications.Clear();
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        DrainPendingApplications();
        foreach (var (key, hit) in recentHits)
        {
            if (
                !IsRecent(hit.Tick)
                || !key.Peer.IsCurrent
                || !key.Root.IsCurrent
                || !hit.Target.IsCurrent
            )
                recentHits.Remove(key);
        }
    }

    internal static bool IsBalefireBind(int debuffType) =>
        balefireBindType > 0 && debuffType == balefireBindType;

    internal static int ReadRemaining(NPC target, int debuffType)
    {
        int index = target.FindBuffIndex(debuffType);
        return index >= 0 ? Math.Max(0, target.buffTime[index]) : 0;
    }

    internal static SourceScope EnterSource(
        Player? inflictor,
        DebuffRewardSource source = DebuffRewardSource.Normal,
        int barrageId = 0
    )
    {
        DebuffSource previous = activeSource;
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            && inflictor != null
            && IsLivePlayer(inflictor)
        )
        {
            if (!ReferenceEquals(previous.Player, inflictor) || source != DebuffRewardSource.Normal)
                activeSource = new DebuffSource(inflictor, source, barrageId);
        }
        else
        {
            activeSource = default;
        }

        return new SourceScope(previous);
    }

    internal static int Apply(
        Player inflictor,
        NPC target,
        int debuffType,
        int duration,
        DebuffRewardSource source = DebuffRewardSource.Normal
    )
    {
        if (
            !IsLivePlayer(inflictor)
            || !IsLiveTarget(target)
            || !IsDebuff(debuffType)
            || duration <= 0
        )
            return 0;

        if (Main.netMode == NetmodeID.MultiplayerClient && inflictor.whoAmI != Main.myPlayer)
            return ReadRemaining(target, debuffType);

        using var scope = EnterSource(inflictor, source);
        target.AddBuff(debuffType, duration, quiet: Main.netMode != NetmodeID.MultiplayerClient);
        return ReadRemaining(target, debuffType);
    }

    internal static bool NotifyEffectiveApplication(
        Player inflictor,
        NPC target,
        int debuffType,
        int before,
        int after
    )
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsLivePlayer(inflictor))
            return false;

        DebuffSource source = ReferenceEquals(activeSource.Player, inflictor)
            ? activeSource
            : default;
        return CrimsonKnotGlobalNpc.NotifyDebuffApplied(
            inflictor,
            target,
            debuffType,
            before,
            after,
            source.Kind,
            source.BarrageId
        );
    }
}
