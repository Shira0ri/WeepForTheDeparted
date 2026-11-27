using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalProjectiles
{
	public sealed class FleetingStepProjectile : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		internal uint Generation, Revision, SnapshotTick;
		internal byte Phase;
		internal Vector2 Position, Velocity;
		internal int Lifetime;
		internal float Rotation;
		internal short Frame;
		internal sbyte Direction;
		internal bool Controlled => Phase is 1 or 2;

		internal void Apply(Projectile projectile)
		{
			projectile.position = Position;
			projectile.rotation = Rotation;
			projectile.frame = Frame;
			projectile.spriteDirection = Direction;
			projectile.velocity = Controlled ? Vector2.Zero : Velocity;
			projectile.timeLeft = Math.Max(1, Lifetime);
			if (Phase == 3)
				projectile.active = false;
		}

		public override bool PreAI(Projectile projectile)
		{
			if (Phase == 0 && projectile.hostile && WeepNet.Authority && FleetingStepSystem.Frozen
				&& !WorldFreezeSystem.IsActive && !projectile.GetGlobalProjectile<WorldFreezeProjectile>().IsFrozen)
				FleetingStepSystem.Enroll(projectile, this);

			if (!Controlled)
				return true;

			Apply(projectile);
			if (projectile.timeLeft < int.MaxValue)
				projectile.timeLeft++;
			return false;
		}

		public override bool ShouldUpdatePosition(Projectile projectile) => !Controlled;
		public override bool CanHitPlayer(Projectile projectile, Player target) => !Controlled;
		public override bool? CanDamage(Projectile projectile) => Controlled ? false : null;

		public override bool PreDraw(Projectile projectile, ref Color lightColor)
		{
			if (Phase == 1)
				lightColor = Color.Lerp(lightColor, new Color(255, 115, 165), 0.45f);
			return true;
		}
	}

	public sealed class FleetingStepSystem : ModSystem
	{
		private readonly record struct ProjectileRef(byte Owner, int Identity, int Type, uint Generation)
		{
			internal Projectile Resolve()
			{
				foreach (Projectile projectile in Main.ActiveProjectiles)
					if (projectile.owner == Owner && projectile.identity == Identity && projectile.type == Type)
						return projectile;
				return null;
			}
		}

		private readonly record struct Snapshot(ProjectileRef Ref, byte Phase, Vector2 Position, Vector2 Velocity,
			int Lifetime, float Rotation, short Frame, sbyte Direction, uint Revision, uint Tick)
		{
			internal bool Valid => Ref.Identity >= 0 && Ref.Generation != 0 && Ref.Type > 0 && Ref.Type < ProjectileLoader.ProjectileCount
				&& Phase <= 3 && Lifetime > 0 && float.IsFinite(Rotation) && Frame >= 0 && Direction is >= -1 and <= 1;

			internal void Write(BinaryWriter writer)
			{
				writer.Write(Ref.Owner);
				writer.Write(Ref.Identity);
				writer.Write(Ref.Type);
				writer.Write(Ref.Generation);
				writer.Write(Phase);
				writer.WriteVector(Position);
				writer.WriteVector(Velocity);
				writer.Write(Lifetime);
				writer.Write(Rotation);
				writer.Write(Frame);
				writer.Write(Direction);
			}

			internal static Snapshot Read(BinaryReader r, uint revision, uint tick) => new(
				new(r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadUInt32()), r.ReadByte(),
				r.ReadFiniteVector(), r.ReadFiniteVector(), r.ReadInt32(), r.ReadSingle(), r.ReadInt16(), r.ReadSByte(), revision, tick);

			internal bool TryApply()
			{
				Projectile projectile = Ref.Resolve();
				if (projectile == null)
					return Phase is 0 or 3;

				FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
				if (state.Generation != 0 && (state.Generation != Ref.Generation ? !WeepNet.Newer(Ref.Generation, state.Generation)
					: !WeepNet.Newer(Revision, state.Revision) && (Revision != state.Revision || !WeepNet.Newer(Tick, state.SnapshotTick))))
					return true;

				state.Generation = Ref.Generation;
				state.Revision = Revision;
				state.SnapshotTick = Tick;
				state.Phase = Phase;
				state.Position = Position;
				state.Velocity = Velocity;
				state.Lifetime = Lifetime;
				state.Rotation = Rotation;
				state.Frame = Frame;
				state.Direction = Direction;
				state.Apply(projectile);
				return true;
			}
		}

		private static uint revision, lease, nextGeneration, projectileRevision;
		private static byte phase;
		private static int remaining;
		private static bool naturallyExpired;
		private static readonly List<Snapshot> outbound = new();
		private static readonly Dictionary<ProjectileRef, (Snapshot State, uint Queued)> pending = new();
		private static readonly List<ProjectileRef> finished = new();

		internal static bool Frozen => phase == 1;
		internal static void WindowExpired() => naturallyExpired = true;
		internal static void WindowStarted() => RefreshLease();

		public override void ClearWorld()
		{
			revision = lease = nextGeneration = projectileRevision = 0;
			phase = 0;
			remaining = 0;
			naturallyExpired = false;
			outbound.Clear();
			pending.Clear();
			finished.Clear();
		}

		public override void OnWorldUnload() => ClearWorld();

		private static void RefreshLease()
		{
			int maxRemaining = 0;
			foreach (Player player in Main.ActivePlayers)
			{
				var naught = player.GetModPlayer<NaughtPlayer>();
				if (!player.dead && !player.ghost && naught.IsFleetingStepSlowActive)
					maxRemaining = Math.Max(maxRemaining, naught.FleetingStepSlowTimer);
			}

			if (maxRemaining > 0)
			{
				bool started = !Frozen;
				if (started)
					lease++;
				phase = 1;
				bool extended = maxRemaining > remaining;
				remaining = maxRemaining;
				if (started || extended)
					SendLease();
				naturallyExpired = false;
				return;
			}

			if (!Frozen)
				return;

			phase = naturallyExpired ? (byte)2 : (byte)0;
			naturallyExpired = false;
			remaining = 0;
			SendLease();

			foreach (Projectile projectile in Main.ActiveProjectiles)
			{
				FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
				if (state.Phase != 1)
					continue;

				state.Phase = phase;
				if (phase == 2)
				{
					state.Lifetime = Math.Min(state.Lifetime, 60);
					state.Velocity = Vector2.Zero;
				}
				state.Apply(projectile);
				Queue(projectile, state);
			}
		}

		public override void PreUpdateProjectiles()
		{
			if (WeepNet.Authority && !WorldFreezeSystem.IsActive)
				RefreshLease();

			if (WorldFreezeSystem.IsActive)
				return;

			foreach (Projectile projectile in Main.ActiveProjectiles)
			{
				FleetingStepProjectile state = projectile.GetGlobalProjectile<FleetingStepProjectile>();
				if (state.Phase != 2)
					continue;

				state.Velocity.Y = Math.Min(12f, state.Velocity.Y + 0.35f);
				Vector2 step = Collision.TileCollision(state.Position, state.Velocity, projectile.width, projectile.height, true, true);
				state.Position += step;
				if (--state.Lifetime <= 0 || step != state.Velocity)
				{
					if (WeepNet.Authority)
					{
						state.Lifetime = 1;
						state.Phase = 3;
						Queue(projectile, state);
						state.Apply(projectile);
						continue;
					}
					state.Lifetime = 1;
				}
				state.Apply(projectile);
			}
		}

		public override void PostUpdateProjectiles()
		{
			if (Main.netMode == NetmodeID.Server)
			{
				SendBatch(outbound);
				outbound.Clear();
			}
			else if (Main.netMode == NetmodeID.MultiplayerClient)
			{
				if (remaining > 0) remaining--;
				foreach (var (reference, entry) in pending)
					if (entry.State.TryApply() || unchecked(WeepNet.Tick - entry.Queued) > 120)
						finished.Add(reference);

				foreach (ProjectileRef reference in finished)
					pending.Remove(reference);
				finished.Clear();
			}
		}

		internal static void Enroll(Projectile p, FleetingStepProjectile state)
		{
			state.Generation = ++nextGeneration;
			state.Phase = 1;
			state.Position = p.position;
			state.Velocity = p.velocity;
			state.Lifetime = Math.Max(1, p.timeLeft);
			state.Rotation = p.rotation;
			state.Frame = (short)Math.Clamp(p.frame, 0, short.MaxValue);
			state.Direction = (sbyte)Math.Clamp(p.spriteDirection, -1, 1);
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.SyncProjectile, number: p.whoAmI);
			Queue(p, state);
		}

		private static Snapshot Capture(Projectile p, FleetingStepProjectile state) => new(
			new((byte)p.owner, p.identity, p.type, state.Generation),
			state.Phase, state.Position, state.Velocity, state.Lifetime, state.Rotation, state.Frame, state.Direction, 0, 0);

		private static void Queue(Projectile p, FleetingStepProjectile state)
		{
			if (Main.netMode == NetmodeID.Server)
				outbound.Add(Capture(p, state));
		}

		private static void SendLease(int toWho = -1)
		{
			if (Main.netMode != NetmodeID.Server)
				return;

			using ModPacket packet = WeepNet.Packet(WeepPacketType.FleetingStepState);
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
				using ModPacket packet = WeepNet.Packet(WeepPacketType.FleetingProjectileState);
				packet.Write(epoch);
				packet.Write(WeepNet.Tick);
				packet.Write(lease);
				packet.Write((ushort)count);
				for (int i = first; i < first + count; i++) entries[i].Write(packet);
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
			if (!WeepNet.Complete(r) || !WeepNet.Newer(rev, revision) || newPhase > 2 || duration > 180
				|| (newPhase == 1) != (duration > 0))
				return;

			revision = rev;
			lease = newLease;
			phase = newPhase;
			remaining = duration;
		}

		internal static void ReceiveProjectiles(BinaryReader r)
		{
			uint rev = r.ReadUInt32(), tick = r.ReadUInt32(), packetLease = r.ReadUInt32();
			int count = r.ReadUInt16();
			if (count is < 1 or > 128)
				return;

			Snapshot[] entries = new Snapshot[count];
			for (int i = 0; i < count; i++)
			{
				entries[i] = Snapshot.Read(r, rev, tick);
				if (!entries[i].Valid)
					return;
			}

			if (!WeepNet.Complete(r) || WeepNet.Newer(packetLease, lease))
				return;

			foreach (Snapshot snapshot in entries)
			{
				if (snapshot.TryApply())
					pending.Remove(snapshot.Ref);
				else if (pending.Count < Main.maxProjectiles
					&& (!pending.TryGetValue(snapshot.Ref, out var prior) || WeepNet.Newer(rev, prior.State.Revision)))
					pending[snapshot.Ref] = (snapshot, WeepNet.Tick);
			}
		}
	}
}
