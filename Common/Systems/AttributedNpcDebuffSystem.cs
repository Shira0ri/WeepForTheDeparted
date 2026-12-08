using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Net.Sockets;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems
{
	internal enum DebuffRewardSource
	{
		Normal,
		MirageWeft,
		ThunderCore
	}

	internal readonly record struct DebuffMutation(ulong Lifetime, ulong Sequence);

	public sealed partial class AttributedNpcDebuffSystem : ModSystem
	{
		private const ulong NativeHitWindow = 30;
		private static int balefireBindType;
		private static int nihilityDomainDebuffType;

		[ThreadStatic] private static DebuffSource activeSource;
		[ThreadStatic] private static NativeReceive activeReceive;
		[ThreadStatic] private static bool applyingProjectileReplica;

		private static readonly Dictionary<NativeHitKey, NativeHit> recentHits = new();
		private static readonly Dictionary<NativeBuffKey, Queue<NativeApplication>> pendingApplications = new();

		private readonly record struct DebuffSource(Player Player, DebuffRewardSource Kind, int BarrageId);

		internal readonly struct SourceScope : IDisposable
		{
			private readonly DebuffSource previous;

			internal SourceScope(Player inflictor, DebuffRewardSource source, int barrageId)
			{
				previous = activeSource;
				if (Main.netMode != NetmodeID.MultiplayerClient && IsLivePlayer(inflictor))
				{
					if (!ReferenceEquals(previous.Player, inflictor) || source != DebuffRewardSource.Normal)
						activeSource = new DebuffSource(inflictor, source, barrageId);
				}
				else
				{
					activeSource = default;
				}
			}

			public void Dispose() => activeSource = previous;
		}

		private readonly record struct NativePeer(Player Player, ISocket Socket)
		{
			internal bool IsCurrent => IsLivePlayer(Player)
				&& Netplay.Clients[Player.whoAmI] is { IsActive: true, State: >= 10 } client
				&& ReferenceEquals(Socket, client.Socket);
		}

		private readonly record struct NpcIncarnation(NPC Npc, ulong Generation)
		{
			internal bool IsCurrent => IsLiveTarget(Npc)
				&& Npc.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker)
				&& tracker.Generation == Generation;

			internal static NpcIncarnation Capture(NPC npc) => npc.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker)
				? new NpcIncarnation(npc, tracker.Generation)
				: default;
		}

		private readonly record struct NativeHitKey(NativePeer Peer, NpcIncarnation Root);
		private readonly record struct NativeBuffKey(NpcIncarnation Target, int Type);
		private readonly record struct NativeHit(NpcIncarnation Target, ulong Tick);

		private sealed record NativeApplication(NativeHitKey Key, int Before, int After, ulong WorldTick,
			ulong ApplicationTick, DebuffMutation Mutation)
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
			if (ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade)
				&& blade.TryFind<ModBuff>("BalefireBindDebuff", out var bind))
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
				if (!IsRecent(hit.Tick) || !key.Peer.IsCurrent || !key.Root.IsCurrent || !hit.Target.IsCurrent)
					recentHits.Remove(key);
			}
		}

		internal static bool IsBalefireBind(int debuffType) => balefireBindType > 0 && debuffType == balefireBindType;

		internal static int ReadRemaining(NPC target, int debuffType)
		{
			int index = target.FindBuffIndex(debuffType);
			return index >= 0 ? Math.Max(0, target.buffTime[index]) : 0;
		}

		internal static SourceScope EnterSource(Player inflictor, DebuffRewardSource source = DebuffRewardSource.Normal,
			int barrageId = 0) => new(inflictor, source, barrageId);

		internal static int Apply(Player inflictor, NPC target, int debuffType, int duration,
			DebuffRewardSource source = DebuffRewardSource.Normal)
		{
			if (!IsLivePlayer(inflictor) || !IsLiveTarget(target) || !IsDebuff(debuffType) || duration <= 0)
				return 0;

			if (Main.netMode == NetmodeID.MultiplayerClient && inflictor.whoAmI != Main.myPlayer)
				return ReadRemaining(target, debuffType);

			using var scope = EnterSource(inflictor, source);
			target.AddBuff(debuffType, duration, quiet: Main.netMode != NetmodeID.MultiplayerClient);
			return ReadRemaining(target, debuffType);
		}

		internal static bool NotifyEffectiveApplication(Player inflictor, NPC target, int debuffType, int before, int after)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || !IsLivePlayer(inflictor))
				return false;

			DebuffSource source = ReferenceEquals(activeSource.Player, inflictor) ? activeSource : default;
			return CrimsonKnotGlobalNPC.NotifyDebuffApplied(inflictor, target, debuffType, before, after,
				source.Kind, source.BarrageId);
		}

		private static void ObserveAddBuff(On_NPC.orig_AddBuff orig, NPC target, int debuffType, int duration, bool quiet)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || !IsLiveTarget(target) || !IsDebuff(debuffType)
				|| IsBalefireBind(debuffType) || (nihilityDomainDebuffType > 0 && debuffType == nihilityDomainDebuffType))
			{
				orig(target, debuffType, duration, quiet);
				return;
			}

			DebuffSource source = activeSource;
			NativeReceive receive = activeReceive;
			bool matchesNetworkApplication = receive is { Message: MessageID.AddNPCBuff, ObservedMutation: false }
				&& ReferenceEquals(receive.Target.Npc, target) && receive.BuffType == debuffType
				&& receive.RequestedDuration == duration;
			if (matchesNetworkApplication)
				receive.ObservedMutation = true;

			int nativeBefore = ReadRemaining(target, debuffType);
			int fallback = 0;
			if (debuffType == ModContent.BuffType<WitheredRiverDebuff>()
				&& target.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var witheredRiver))
			{
				fallback = witheredRiver.WitheredRiverFallbackTimer;
			}

			int before = Math.Max(nativeBefore, fallback);
			bool trustedSource = IsLivePlayer(source.Player);
			orig(target, debuffType, duration, quiet || trustedSource);
			int after = ReadRemaining(target, debuffType);
			if (after == nativeBefore)
				return;

			target.TryGetGlobalNPC<DebuffNpcIncarnation>(out var tracker);
			DebuffMutation mutation = tracker?.RecordMutation(debuffType, before == 0 || Math.Max(after, fallback) == 0,
				matchesNetworkApplication) ?? default;

			if (trustedSource)
			{
				after = ExtendInitialBossDebuff(source.Player, target, debuffType, before, after, elapsed: 0);
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.NPCBuffs, number: target.whoAmI);
				if (after > before && CrimsonKnotGlobalNPC.NotifyDebuffApplied(source.Player, target, debuffType,
					before, after, source.Kind, source.BarrageId))
				{
					tracker?.RecordCommit(debuffType, mutation);
				}
				return;
			}

			if (before == 0 && after > 0 && target.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knots))
				knots.ForgetDebuffOwner(debuffType);

			if (matchesNetworkApplication)
			{
				receive.Before = before;
				receive.After = after;
				receive.ApplicationTick = CrimsonKnotSystem.DebuffTick;
				receive.Mutation = mutation;
			}
		}

		private static int ExtendInitialBossDebuff(Player player, NPC target, int debuffType, int before, int after, int elapsed)
		{
			if (before > 0 || !CrimsonKnotGlobalNPC.IsBossTarget(target)
				|| !player.TryGetModPlayer<NaughtPlayer>(out var naught) || !naught.HasWitheredRiver)
				return after;

			int index = target.FindBuffIndex(debuffType);
			if (index < 0 || target.buffTime[index] <= 0)
				return after;

			int extendedDuration = (int)MathF.Round(after * WeepBalance.Active.WitheredRiverBossDurationMult);
			target.buffTime[index] = Math.Max(target.buffTime[index], extendedDuration - elapsed);
			return extendedDuration;
		}

		private static void ScopeItemUse(On_Player.orig_ItemCheck orig, Player player)
		{
			using var scope = EnterSource(player);
			orig(player);
		}

		private static void ScopePlayerStrike(On_Player.orig_ApplyDamageToNPC orig, Player player, NPC target,
			int damage, float knockback, int direction, bool crit, DamageClass damageClass, bool damageVariation)
		{
			using var scope = EnterSource(player);
			orig(player, target, damage, knockback, direction, crit, damageClass, damageVariation);
		}

		private static void ScopeProjectileDamage(On_Projectile.orig_Damage orig, Projectile projectile)
		{
			using var scope = EnterProjectileSource(projectile);
			orig(projectile);
		}

		private static void ScopeProjectileAI(On_Projectile.orig_AI orig, Projectile projectile)
		{
			using var scope = EnterProjectileSource(projectile);
			orig(projectile);
		}

		private static void ScopeProjectileKill(On_Projectile.orig_Kill orig, Projectile projectile)
		{
			using var scope = EnterProjectileSource(projectile);
			orig(projectile);
		}

		private static void ScopeWiring(On_Wiring.orig_HitWireSingle orig, int x, int y)
		{
			using var scope = EnterSource(null);
			orig(x, y);
		}

		private static SourceScope EnterProjectileSource(Projectile projectile)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || applyingProjectileReplica
				|| projectile.trap || projectile.npcProj
				|| projectile.hostile || !(projectile.friendly || projectile.minion || projectile.sentry)
				|| CasterProjectile.GetCaster(projectile) is not { } caster)
				return EnterSource(null);

			return EnterSource(caster,
				projectile.ModProjectile is MirageWeftThread ? DebuffRewardSource.MirageWeft : DebuffRewardSource.Normal);
		}
	}
}
